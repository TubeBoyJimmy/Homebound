// 山上的步道的自然物（Homebound/Hill Nature）：樹葉、芒草（和其他草）、地面、遠景四種，用 _Mode 分（0 樹葉、1 草、2 地面、3 遠景）。
// 遠景（山下的森林、城市的房子、高架橋、遠景的電車、遠山）：紋理 × 頂點色、一般的漫射光，不受風吹（電車本身會移動：上一幀的物件矩陣算移動向量）。
// 樹木、草叢依材質合併成少數幾個網格；每棵樹、每叢草的顏色放在頂點色（秋天的綠、黃、橘、紅混在一起，一個材質就夠），
// 風的資料也放在頂點上（頂點色的 a 是會動的比例、uv1.x 是相位、uv1.y 是葉子細微晃動的比例），擺動在頂點著色器裡算（HillTrailWind.hlsl）。
// 光：太陽（主光源，含陰影和 SSAO）＋環境光（球諧）＋霧。
//   樹葉：環繞光（背光面不會死黑）、逆光時透光（下午低角度的太陽從樹後面照過來，葉子的邊會亮）。
//   地面：地上的光斑——樹蔭裡（太陽的陰影裡）一點一點透下來的光，順著太陽的方向拉長，跟著風慢慢晃（不閃）；
//         只畫在地面（人的臉不會被打成花臉），只在樹冠底下（頂點的 uv1.y 是頭上樹冠的濃淡，涼亭的影子裡不會有光斑）。
// 移動向量（MotionVectors pass）：物件本身不動，風在頂點著色器裡；用上一幀的風的時間（_HbHillTimePrev）再算一次上一幀的位置
// （同 Homebound/Aquarium Fish 的做法）。陰影、深度、深度法線的 pass 都用同一個擺動，畫出來的位置一致。
// 支援 VR 的單通道實例化（立體的巨集）。沒有任何文字、標誌。
Shader "Homebound/Hill Nature"
{
    Properties
    {
        _BaseColor ("顏色（乘上頂點色）", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BaseMap ("紋理（灰階）：樹葉、草、落葉的地面", 2D) = "white" {}
        _MapScale ("紋理的密度（每公尺幾張）", Float) = 1
        [NoScaleOffset] _DetailMap ("地面：步道的土（灰階）", 2D) = "white" {}
        _DetailScale ("步道的土的密度（每公尺幾張）", Float) = 0.5
        _Mode ("0 樹葉、1 草、2 地面、3 遠景", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("哪一面不畫", Float) = 2
        _WindStrength ("風的幅度（公尺）", Float) = 0.05
        _WindSpeed ("風的快慢（弧度／秒）", Float) = 1.2
        _WindDirection ("風往哪裡吹（xz）", Vector) = (0.6, 0, 0.8, 0)
        _Flutter ("葉子細微的晃動（公尺）", Float) = 0.008
        _Translucency ("逆光時葉子透光", Float) = 0.6
        _Wrap ("背光面的亮度（環繞光）", Float) = 0.4
        _AmbientBoost ("環境光的倍數", Float) = 1
        _AlphaClip ("葉片的剪裁（紋理的 a 低於這個不畫；0 = 不剪）", Float) = 0
        _FogAmount ("霧的比例（遠山自己帶空氣透視的顏色，霧少一點）", Float) = 1
        [NoScaleOffset] _DappleTex ("地上的光斑（灰階）", 2D) = "black" {}
        _DappleScale ("光斑的密度（每公尺幾張）", Float) = 0.3
        _DappleStrength ("光斑的亮度", Float) = 0.9
        _DappleSway ("光斑晃動的幅度（公尺）", Float) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _MapScale;
            float _DetailScale;
            float _Mode;
            float _Cull;
            float _WindStrength;
            float _WindSpeed;
            float4 _WindDirection;
            float _Flutter;
            half _Translucency;
            half _Wrap;
            half _AmbientBoost;
            half _AlphaClip;
            half _FogAmount;
            float _DappleScale;
            half _DappleStrength;
            float _DappleSway;
        CBUFFER_END

        #include "HillTrailWind.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // 葉片（樹冠外圍的一片一片葉叢）：紋理的 a 低於 _AlphaClip 的地方不畫（所有的 pass 都一樣剪，陰影、深度和畫面一致）
        void HillClip(float2 uv)
        {
            if (_AlphaClip > 0.0) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _MapScale).a - _AlphaClip);
        }

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;        // rgb 顏色、a 會動的比例
            float2 uv0 : TEXCOORD0;     // 紋理座標（公尺）
            float4 uv1 : TEXCOORD1;     // x 相位（樹葉、草）或步道的比例（地面）、y 葉子細微晃動的比例（樹葉、草）或頭上樹冠的濃淡（地面）
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        bool IsGrass() { return _Mode > 0.5 && _Mode < 1.5; }
        bool IsGround() { return _Mode > 1.5 && _Mode < 2.5; }
        bool IsPlain() { return _Mode > 2.5; }

        // 這個頂點在時間 t 的位置（世界座標）：地面、遠景不受風吹
        float3 HillPositionWSAt(Attributes v, float t, float4x4 objectToWorld)
        {
            float3 positionWS = mul(objectToWorld, float4(v.positionOS, 1.0)).xyz;
            if (_Mode > 1.5) return positionWS;
            return positionWS + HillWindOffset(positionWS, v.color.a, v.uv1.x, v.uv1.y, t, _WindStrength, _WindSpeed, _WindDirection.xz, _Flutter, IsGrass());
        }

        float3 HillPositionWS(Attributes v)
        {
            return HillPositionWSAt(v, _HbHillTime, GetObjectToWorldMatrix());
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_DetailMap);
            SAMPLER(sampler_DetailMap);
            TEXTURE2D(_DappleTex);
            SAMPLER(sampler_DappleTex);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float2 uv : TEXCOORD2;
                float2 extra : TEXCOORD3;   // 地面：x 步道的比例、y 頭上樹冠的濃淡
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS = HillPositionWS(v);
                o.positionWS = positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.color = v.color;
                o.uv = v.uv0;
                o.extra = v.uv1.xy;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                // 草葉兩面都畫：背面用反過來的法線
                if (IsGrass()) n = IS_FRONT_VFACE(face, n, -n);
                half3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);

                half3 albedo;
                if (IsGround())
                {
                    // 地面：落葉的地面和步道的土（彩色的紋理：紅、黃、咖啡色的落葉），照步道的比例混；紋理用世界座標（地面幾乎是平的）
                    half3 litter = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.positionWS.xz * _MapScale).rgb;
                    half3 earth = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.positionWS.xz * _DetailScale).rgb;
                    albedo = i.color.rgb * lerp(litter, earth, saturate(i.extra.x));
                }
                else
                {
                    half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv * _MapScale);
                    if (_AlphaClip > 0.0) clip(texel.a - _AlphaClip);
                    albedo = i.color.rgb * texel.rgb;
                }
                albedo *= _BaseColor.rgb;

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord, i.positionWS, half4(1.0, 1.0, 1.0, 1.0));
                half3 L = half3(mainLight.direction);
                half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half ndl = dot(n, L);

                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);

                half3 color;
                if (IsPlain())
                {
                    // 遠景：一般的漫射光（背光面靠環境光），沒有光斑、沒有透光
                    half diffuse = saturate((ndl + 0.1) / 1.1);
                    half3 direct = mainLight.color * diffuse * shadow;
                    half3 ambient = SampleSH(n) * _AmbientBoost;
                    color = albedo * (direct + ambient);
                }
                else if (IsGround())
                {
                    half diffuse = saturate(ndl);
                    half3 direct = mainLight.color * diffuse * shadow * ao.directAmbientOcclusion;
                    // 光斑：樹蔭裡透下來的光。順著太陽的水平方向拉長（太陽低，光斑是長長的橢圓），跟著風慢慢晃
                    float2 sunFlat = normalize(L.xz + float2(1e-4, 0.0));
                    float stretch = 1.0 / max((float)L.y, 0.25);
                    float2 q = i.positionWS.xz;
                    float2 sway = float2(sin(_HbHillTime * 0.9 + q.x * 0.31), cos(_HbHillTime * 0.7 + q.y * 0.27)) * _DappleSway;
                    q += sway;
                    float2 dappleUV = float2(dot(q, sunFlat) / stretch, dot(q, float2(-sunFlat.y, sunFlat.x))) * _DappleScale;
                    half spots = SAMPLE_TEXTURE2D(_DappleTex, sampler_DappleTex, dappleUV).r;
                    half canopy = saturate(i.extra.y);
                    direct += mainLight.color * diffuse * spots * (1.0 - shadow) * canopy * _DappleStrength;
                    half3 ambient = SampleSH(n) * _AmbientBoost * ao.indirectAmbientOcclusion;
                    color = albedo * (direct + ambient);
                }
                else
                {
                    // 樹葉、草：環繞光（背光面不會死黑）
                    half diffuse = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                    half3 direct = mainLight.color * diffuse * shadow * ao.directAmbientOcclusion;
                    // 逆光時透光：看向太陽那一側的葉子邊緣發亮；在別的樹的陰影裡弱一點，不會整棵發光
                    half back = pow(saturate(dot(viewDir, -L)), 3.0);
                    half edge = 1.0 - 0.5 * saturate(dot(n, viewDir));
                    direct += mainLight.color * back * edge * _Translucency * lerp(0.3, 1.0, shadow);
                    // 環境光：法線往上偏一點（樹冠下緣不會比天空暗太多）
                    half3 ambient = SampleSH(normalize(n + half3(0.0, 0.6, 0.0))) * _AmbientBoost * ao.indirectAmbientOcclusion;
                    color = albedo * (direct + ambient);
                }
                color = lerp(color, MixFog(color, i.fogFactor), _FogAmount);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings ShadowVert(Attributes v)
            {
                ShadowVaryings o = (ShadowVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 positionWS = HillPositionWS(v);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                o.positionCS = ApplyShadowClamping(positionCS);
                o.uv = v.uv0;
                return o;
            }

            half4 ShadowFrag(ShadowVaryings i) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(i);
                HillClip(i.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthVaryings DepthVert(Attributes v)
            {
                DepthVaryings o = (DepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformWorldToHClip(HillPositionWS(v));
                o.uv = v.uv0;
                return o;
            }

            half DepthFrag(DepthVaryings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                HillClip(i.uv);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        // 深度法線（SSAO 用法線、深度貼圖）：照 URP 17.6 的 DepthNormalsPass.hlsl
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            struct DepthNormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthNormalsVaryings DepthNormalsVert(Attributes v)
            {
                DepthNormalsVaryings o = (DepthNormalsVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformWorldToHClip(HillPositionWS(v));
                o.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(v.normalOS));
                o.uv = v.uv0;
                return o;
            }

            half4 DepthNormalsFrag(DepthNormalsVaryings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                HillClip(i.uv);
                float3 normalWS = normalize(i.normalWS);
                if (IsGrass()) normalWS = IS_FRONT_VFACE(face, normalWS, -normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                return half4(packedNormalWS, 0.0);
            #else
                return half4(normalWS, 0.0);
            #endif
            }
            ENDHLSL
        }

        // 移動向量（照 URP 17.6 的 ObjectMotionVectors.hlsl）：這一幀、上一幀的位置都用沒有抖動的矩陣算，差就是移動向量；
        // 畫的位置（SV_POSITION）用有抖動的矩陣，和這一幀的深度對齊。地面不動，算出來是零（只剩鏡頭的移動）。
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ZWrite On
            ColorMask RG
            Cull [_Cull]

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
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            MotionVaryings MotionVert(Attributes v)
            {
                MotionVaryings o = (MotionVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS = HillPositionWS(v);
                float3 previousWS = HillPositionWSAt(v, _HbHillTimePrev, UNITY_PREV_MATRIX_M);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.positionCSNoJitter = mul(_NonJitteredViewProjMatrix, float4(positionWS, 1.0));
                o.previousPositionCSNoJitter = mul(_PrevViewProjMatrix, float4(previousWS, 1.0));
                o.uv = v.uv0;
                return o;
            }

            float4 MotionFrag(MotionVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                HillClip(i.uv);
                return float4(CalcNdcMotionVectorFromCsPositions(i.positionCSNoJitter, i.previousPositionCSNoJitter), 0.0, 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
