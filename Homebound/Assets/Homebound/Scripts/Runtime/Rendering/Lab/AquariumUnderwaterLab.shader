// 【畫面實驗室（render-lab 分支專用）】水族館水槽的實驗版（Homebound/Lab/Aquarium Underwater）：
// 和 Homebound/Aquarium Underwater（Scripts/Runtime/Locations/Aquarium/AquariumUnderwater.shader）一模一樣，另外多兩個 pass：
// - DepthNormals：反射（ScreenSpaceReflection）的光線才找得到水槽（沒有時深度貼圖裡沒有水槽，地板映不出它）。SSAO 也會算到水槽。
// - Meta：Surface Cache GI 把水槽當發光體（_EmissionColor，材質的 globalIlluminationFlags 要是 RealtimeEmissive）。
// 只有反射或間接光打開時，LabLocationAdjust 才把水槽的材質換成這個；關掉時換回去。原本的著色器改了這裡也要跟著改（照上一輪 aquart 的做法）。
// 大水槽裡面的沙地、岩石、後壁、側壁（Homebound/Aquarium Underwater）：不透明，顏色用頂點色。
// 光照是自己算的（水裡從上面來的光、越深越暗、朝上的面有會動的水波光影），再依視線在水裡走的距離混進水的顏色：
// 遠處的後壁幾乎就是水的顏色，看起來就是「有深度的藍色漸層」。不用即時燈、不投影子；支援 VR 的單通道實例化。
// MotionVectors pass（render-lab，2026-12-10）：水槽裡的東西不會動，但這個著色器沒有 DepthNormals pass——PC 的 SSAO 讓深度貼圖由 DepthNormals
// 預先算的那一次畫，水槽裡面不在深度貼圖裡，URP 用深度算「鏡頭移動造成的移動向量」時把這裡當成無限遠：鏡頭平移（走路）時，時間累積的方法會把整個水槽裡面糊掉。
// 補 DepthNormals 會讓 SSAO 也算到水槽裡（平常的畫面會變），所以改成補 MotionVectors pass：用這一幀、上一幀的矩陣算自己的位置，寫正確的移動向量。
// 只有打開時間累積的方法時 URP 才畫它（材質的這個 pass 是打開的，每幀都畫），平常（MSAA）完全不受影響。
Shader "Homebound/Lab/Aquarium Underwater"
{
    Properties
    {
        _BaseColor ("顏色", Color) = (1, 1, 1, 1)
        _CausticStrength ("水波光", Float) = 1.2
        _CausticScale ("水波光的密度（每公尺幾張）", Float) = 0.45
        [NoScaleOffset] _CausticTex ("水波光影（灰階）", 2D) = "black" {}
        _LightDir ("水裡的光的方向（往光源）", Vector) = (0.2, 1, -0.25, 0)
        _LightColor ("水裡的光", Color) = (0.85, 0.95, 1, 1)
        _AmbientColor ("環境光", Color) = (0.10, 0.22, 0.30, 1)
        _DeepColor ("深處的水色", Color) = (0.02, 0.09, 0.20, 1)
        _ShallowColor ("水面附近的水色", Color) = (0.14, 0.42, 0.56, 1)
        _WaterPlaneZ ("水從哪裡開始（壓克力的水那一側，z）", Float) = 9.75
        _WaterFloorY ("沙地的高度", Float) = 0.3
        _WaterSurfaceY ("水面的高度", Float) = 4.6
        _FogDensity ("水的濁度（每公尺）", Float) = 0.2
        _DeepLight ("最深處的亮度（水面是 1）", Float) = 0.35
        // 實驗：Surface Cache GI 把水槽當發光體時用的顏色（線性）；平常的畫面不用它
        [HDR] _EmissionColor ("間接光用的水的光（線性）", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _CausticStrength;
            float _CausticScale;
            float4 _LightDir;
            half4 _LightColor;
            half4 _AmbientColor;
            half4 _DeepColor;
            half4 _ShallowColor;
            float _WaterPlaneZ;
            float _WaterFloorY;
            float _WaterSurfaceY;
            float _FogDensity;
            half _DeepLight;
            half4 _EmissionColor;
        CBUFFER_END

        #include "Assets/Homebound/Scripts/Runtime/Locations/Aquarium/AquariumCommon.hlsl"

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.color = v.color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 cameraWS = GetCameraPositionWS();
                float3 l = normalize(_LightDir.xyz);
                float depth01 = saturate((i.positionWS.y - _WaterFloorY) / max(_WaterSurfaceY - _WaterFloorY, 1e-3));
                half lightLevel = lerp(_DeepLight, 1.0, depth01);
                half3 water = WaterColorAt(i.positionWS.y, _WaterFloorY, _WaterSurfaceY, _DeepColor.rgb, _ShallowColor.rgb);
                half3 albedo = i.color.rgb * _BaseColor.rgb;

                half ndl = saturate(dot(n, l) * 0.65 + 0.35);
                half3 color = albedo * (_LightColor.rgb * ndl * lightLevel + _AmbientColor.rgb);
                half up = saturate(n.y);
                half caustic = CausticPattern(i.positionWS.xz * _CausticScale, _HbAquaTime);
                color += _LightColor.rgb * albedo * caustic * up * up * _CausticStrength * lightLevel;

                float path = WaterPathLength(cameraWS, i.positionWS, _WaterPlaneZ);
                half fog = 1.0 - exp(-_FogDensity * path);
                color = lerp(color, water, fog);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthVaryings DepthVert(Attributes v)
            {
                DepthVaryings o = (DepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                return o;
            }

            half DepthFrag(DepthVaryings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        // 移動向量（見檔頭；照 URP 17.6 的 ObjectMotionVectors.hlsl）。放在最後面：前面幾個 pass 的序號不變。
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            Cull Back
            ZWrite On
            ColorMask RG

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MotionVert
            #pragma fragment MotionFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"

            struct MotionVaryings
            {
                float4 positionCS : SV_POSITION;
                float4 positionCSNoJitter : TEXCOORD0;
                float4 previousPositionCSNoJitter : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            MotionVaryings MotionVert(Attributes v)
            {
                MotionVaryings o = (MotionVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS = TransformObjectToWorld(v.positionOS);
                float3 previousWS = mul(UNITY_PREV_MATRIX_M, float4(v.positionOS, 1.0)).xyz;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.positionCSNoJitter = mul(_NonJitteredViewProjMatrix, float4(positionWS, 1.0));
                o.previousPositionCSNoJitter = mul(_PrevViewProjMatrix, float4(previousWS, 1.0));
                return o;
            }

            float4 MotionFrag(MotionVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return float4(CalcNdcMotionVectorFromCsPositions(i.positionCSNoJitter, i.previousPositionCSNoJitter), 0.0, 0.0);
            }
            ENDHLSL
        }

        // 深度＋法線（URP 的 DepthNormals 預先算的那一次）：平滑度寫 0（水槽裡面自己不收反射）
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            struct DepthNormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthNormalsVaryings DepthNormalsVert(Attributes v)
            {
                DepthNormalsVaryings o = (DepthNormalsVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            void DepthNormalsFrag(DepthNormalsVaryings i, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
                )
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = NormalizeNormalPerPixel(i.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n);
                outNormalWS = half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
            #else
                outNormalWS = half4(n, 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        // Meta：Surface Cache GI 讀材質的反照率、發光（水槽裡的顏色是頂點色＋依深度的水色，這裡用一個代表的顏色：反照率很低，發光是 _EmissionColor）
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MetaVert
            #pragma fragment MetaFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            struct MetaAttributes
            {
                float4 positionOS : POSITION;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };

            struct MetaVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            MetaVaryings MetaVert(MetaAttributes v)
            {
                MetaVaryings o;
                o.positionCS = UnityMetaVertexPosition(v.positionOS.xyz, v.uv1, v.uv2);
                return o;
            }

            half4 MetaFrag(MetaVaryings i) : SV_Target
            {
                UnityMetaInput meta = (UnityMetaInput)0;
                meta.Albedo = _BaseColor.rgb * 0.1;
                meta.Emission = _EmissionColor.rgb;
                return UnityMetaFragment(meta);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
