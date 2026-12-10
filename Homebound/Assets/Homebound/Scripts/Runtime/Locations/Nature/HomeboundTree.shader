// 共用的樹（Homebound/Tree）：每個地點的樹、灌木、樹籬、落葉都用它（Locations/Nature/）。用 _Mode 分兩種：
//   0 葉叢：一片一片的卡片（圖集裡一簇一簇的葉子，透明的地方剪掉，兩面都畫）。
//     顏色 = 頂點色（綠）和 uv2.w 裡壓縮的第二個顏色（轉紅、轉黃的葉子），照圖集 G 通道每一片葉子自己的亂數和 uv0.z（這張卡片轉色的比例）混；
//     圖集的 R 通道是葉子的明暗（葉脈、邊緣）。法線往外攤（建網格時和樹冠的球面法線混過），整簇看起來是柔的一團、不是一張一張的紙。
//   1 樹皮（和實心的葉團、樹籬的芯）：不透明、只畫正面；樹皮的貼圖四個通道是四種紋路（uv0.z 選：0 縱裂、1 橫的皮目、2 斑駁、3 密的葉子）。
// 光：主光源（太陽或月光，含陰影和 SSAO）＋其他的即時燈（公園燈；Forward+ 的分群燈光迴圈和一般的逐物件燈光都支援，含陰影）＋環境光（球諧）＋霧。
//   葉子：環繞光（背光面不會死黑）、逆光時透光（在別的葉子的影子裡弱很多）；頂點色的 a 是「這張卡片在樹冠外側的程度」，外側透光多。
// 風：頂點著色器裡算（TreeWind.hlsl，四層：樹冠、大枝、次級枝、葉子）。所有的 pass（畫面、影子、深度、深度法線、移動向量）都用同一個擺動，位置一致。
// 移動向量（MotionVectors pass）：物件本身不動，風在頂點著色器裡；用上一幀的風的時間（_HbTreeTimePrev）再算一次上一幀的位置
// （同 Homebound/Hill Nature、Homebound/Aquarium Fish 的做法）。DLSS、FSR2、STP、TAA 靠它才不會拖影。
// 支援 VR 的單通道實例化（立體的巨集）。沒有任何文字、標誌。
Shader "Homebound/Tree"
{
    Properties
    {
        _BaseColor ("顏色（乘上頂點色）", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BaseMap ("葉叢的圖集（_Mode 0）或樹皮（_Mode 1）", 2D) = "white" {}
        _Mode ("0 葉叢、1 樹皮和實心的葉團", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("哪一面不畫", Float) = 0
        _AlphaClip ("剪裁（圖集的 a 低於這個不畫；0 = 不剪）", Float) = 0.45
        _WindStrength ("風的倍數", Float) = 1
        _WindDirection ("風往哪裡吹（xz）", Vector) = (0.6, 0, 0.8, 0)
        _Translucency ("逆光時葉子透光", Float) = 0.7
        _Wrap ("背光面的亮度（環繞光）", Float) = 0.5
        _AmbientBoost ("環境光的倍數", Float) = 1
        _TurnSharpness ("轉色的葉子和綠葉之間的界線（越大越分明）", Float) = 4
        [HideInInspector] _AlphaToMask ("剪裁的邊用 MSAA 的覆蓋率（葉叢 1、樹皮 0）", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Mode;
            float _Cull;
            half _AlphaClip;
            float _WindStrength;
            float4 _WindDirection;
            half _Translucency;
            half _Wrap;
            half _AmbientBoost;
            half _TurnSharpness;
            float _AlphaToMask;
        CBUFFER_END

        #include "TreeWind.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;        // rgb 顏色（已經乘上樹冠裡面的暗）、a 外側的程度（葉叢）
            float4 uv0 : TEXCOORD0;     // xy 貼圖座標、z 轉色的比例（葉叢）或紋路（樹皮）、w = 1 時側對著鏡頭也不淡掉（落葉）
            float4 uv1 : TEXCOORD1;     // 風：大枝的相位、大枝的彎曲比例、次級枝的相位、次級枝的彎曲比例
            float4 uv2 : TEXCOORD2;     // 風：整棵樹的相位、樹冠整體擺動的比例、葉子細微晃動的比例；w 轉色的葉子的顏色（壓縮）
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        bool IsBark() { return _Mode > 0.5; }

        // 這個頂點在時間 t 的位置（世界座標）
        float3 TreePositionWSAt(Attributes v, float t, float4x4 objectToWorld)
        {
            float3 positionWS = mul(objectToWorld, float4(v.positionOS, 1.0)).xyz;
            return positionWS + HbTreeWindOffset(positionWS, v.uv1, v.uv2, t, _WindStrength, _WindDirection.xz);
        }

        float3 TreePositionWS(Attributes v)
        {
            return TreePositionWSAt(v, _HbTreeTime, GetObjectToWorldMatrix());
        }

        // 葉叢：圖集的 a 低於 _AlphaClip 的地方不畫（影子用這個）
        void TreeClip(float2 uv)
        {
            if (_AlphaClip > 0.0) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _AlphaClip);
        }

        // 卡片快要側對著鏡頭時淡掉：側著看，一張卡片只剩一條被拉長的細線（很假）。卡片的面法線用螢幕上的微分算（卡片是平的）；
        // 偏離正對 66 度以內不變，往側邊慢慢淡（葉子在 76 度左右剪掉），83 度以上看不到。keep > 0.5（落葉：平躺在地上，遠的時候本來就是斜著看）不淡。
        half EdgeFade(float3 positionWS, float keep)
        {
            if (keep > 0.5) return 1.0h;
            float3 faceN = cross(ddy(positionWS), ddx(positionWS));
            float len = length(faceN);
            if (len < 1e-12) return 1.0h;
            half facing = abs(dot(faceN / len, GetWorldSpaceNormalizeViewDir(positionWS)));
            return saturate((facing - 0.12h) / 0.28h);
        }

        // 鏡頭看的 pass（畫面、深度、深度法線、移動向量）：剪裁加上側對著鏡頭的淡出，各 pass 剪的地方一致
        void TreeClipCamera(float2 uv, float3 positionWS, float keep)
        {
            if (_AlphaClip > 0.0) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * EdgeFade(positionWS, keep) - _AlphaClip);
        }

        // 轉色的葉子的顏色：三個 0–255 的整數壓在一個浮點數裡（建網格時算好；同一張卡片四個頂點一樣）
        half3 UnpackTurnColor(float packed)
        {
            uint p = (uint)max(packed, 0.0);
            return half3((p >> 16) & 255u, (p >> 8) & 255u, p & 255u) / 255.0h;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            // 葉子的邊：MSAA 開著時用覆蓋率（alpha to coverage），邊是柔的、遠處不會閃（同 URP Lit 的做法）
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float4 uv : TEXCOORD2;
                half3 turnColor : TEXCOORD3;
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
                float3 positionWS = TreePositionWS(v);
                o.positionWS = positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.color = v.color;
                o.uv = v.uv0;
                o.turnColor = IsBark() ? half3(0.0h, 0.0h, 0.0h) : UnpackTurnColor(v.uv2.w);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // 一盞燈照在樹上：環繞的漫射光（wrap = 0 時就是一般的漫射）；葉子另外有逆光的透光（在影子裡弱很多，不會整棵發光）
            half3 TreeLight(Light light, half3 n, half3 viewDir, half wrap, half translucency)
            {
                half ndl = dot(n, light.direction);
                half diffuse = saturate((ndl + wrap) / (1.0h + wrap));
                half back = pow(saturate(dot(viewDir, -light.direction)), 4.0h);
                half through = translucency * back * (0.25h + 0.75h * light.shadowAttenuation);
                return light.color * light.distanceAttenuation * (diffuse * light.shadowAttenuation + through);
            }

            // 剪裁的邊的覆蓋率（照 URP 17.6 的 SharpenAlphaStrict）：MSAA 時輸出給 alpha to coverage；沒有 MSAA 時照樣剪
            half TreeAlpha(half alpha)
            {
                if (_AlphaClip <= 0.0) return 1.0h;
                bool a2c = _AlphaToMaskAvailable != 0.0;
                half dAlpha = fwidth(alpha);
                half sharpened = saturate(((alpha - _AlphaClip - 0.5h * dAlpha) / max(dAlpha, 0.0001h)) + 1.0h);
                clip(a2c ? sharpened - 0.0001h : alpha - _AlphaClip);
                return a2c ? sharpened : 1.0h;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                half3 n = normalize(i.normalWS);
                bool bark = IsBark();
                half3 albedo;
                half alphaOut = 1.0h;
                if (bark)
                {
                    // 四種紋路選一種（uv0.z：0 縱裂、1 橫的皮目、2 斑駁、3 密的葉子）
                    half4 pick = half4(i.uv.z < 0.5, i.uv.z >= 0.5 && i.uv.z < 1.5, i.uv.z >= 1.5 && i.uv.z < 2.5, i.uv.z >= 2.5);
                    albedo = i.color.rgb * dot(texel, pick);
                }
                else
                {
                    alphaOut = TreeAlpha(texel.a * EdgeFade(i.positionWS, i.uv.w));
                    // 圖集的 G 是每一片葉子的亂數：比這張卡片的轉色比例小的那幾片用第二個顏色（遠處平均起來是兩個顏色照比例混）
                    half turn = saturate(((half)i.uv.z - texel.g) * _TurnSharpness + 0.5h);
                    albedo = lerp(i.color.rgb, i.turnColor, turn) * texel.r;
                }
                albedo *= _BaseColor.rgb;

                float3 positionWS = i.positionWS;
                half3 viewDir = GetWorldSpaceNormalizeViewDir(positionWS);
                half4 shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);
                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                Light mainLight = GetMainLight(shadowCoord, positionWS, shadowMask);
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
                half wrap = bark ? 0.1h : _Wrap;
                half translucency = bark ? 0.0h : _Translucency * i.color.a;

                half3 direct = TreeLight(mainLight, n, viewDir, wrap, translucency);
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;
                uint lightCount = GetAdditionalLightsCount();
            #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light light = GetAdditionalLight(lightIndex, positionWS, shadowMask);
                    direct += TreeLight(light, n, viewDir, wrap, translucency);
                }
            #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, positionWS, shadowMask);
                    direct += TreeLight(light, n, viewDir, wrap, translucency);
                LIGHT_LOOP_END
            #endif
                direct *= ao.directAmbientOcclusion;

                // 環境光：葉子的法線往上偏一點（樹冠下緣不會比天空暗太多）
                half3 ambientNormal = bark ? n : normalize(n + half3(0.0h, 0.5h, 0.0h));
                half3 ambient = SampleSH(ambientNormal) * _AmbientBoost * ao.indirectAmbientOcclusion;
                half3 color = albedo * (direct + ambient);
                color = MixFog(color, i.fogFactor);
                return half4(color, alphaOut);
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
                float3 positionWS = TreePositionWS(v);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                o.positionCS = ApplyShadowClamping(positionCS);
                o.uv = v.uv0.xy;
                return o;
            }

            half4 ShadowFrag(ShadowVaryings i) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(i);
                TreeClip(i.uv);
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
                float3 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthVaryings DepthVert(Attributes v)
            {
                DepthVaryings o = (DepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TreePositionWS(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = float3(v.uv0.xy, v.uv0.w);
                return o;
            }

            half DepthFrag(DepthVaryings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                TreeClipCamera(i.uv.xy, i.positionWS, i.uv.z);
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
                float3 uv : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthNormalsVaryings DepthNormalsVert(Attributes v)
            {
                DepthNormalsVaryings o = (DepthNormalsVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TreePositionWS(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(v.normalOS));
                o.uv = float3(v.uv0.xy, v.uv0.w);
                return o;
            }

            half4 DepthNormalsFrag(DepthNormalsVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                TreeClipCamera(i.uv.xy, i.positionWS, i.uv.z);
                float3 normalWS = normalize(i.normalWS);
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
        // 畫的位置（SV_POSITION）用有抖動的矩陣，和這一幀的深度對齊。樹幹不動（風的比例是 0），算出來只剩鏡頭的移動。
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
                float3 uv : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            MotionVaryings MotionVert(Attributes v)
            {
                MotionVaryings o = (MotionVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS = TreePositionWS(v);
                float3 previousWS = TreePositionWSAt(v, _HbTreeTimePrev, UNITY_PREV_MATRIX_M);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.positionCSNoJitter = mul(_NonJitteredViewProjMatrix, float4(positionWS, 1.0));
                o.previousPositionCSNoJitter = mul(_PrevViewProjMatrix, float4(previousWS, 1.0));
                o.uv = float3(v.uv0.xy, v.uv0.w);
                o.positionWS = positionWS;
                return o;
            }

            float4 MotionFrag(MotionVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                TreeClipCamera(i.uv.xy, i.positionWS, i.uv.z);
                return float4(CalcNdcMotionVectorFromCsPositions(i.positionCSNoJitter, i.previousPositionCSNoJitter), 0.0, 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
