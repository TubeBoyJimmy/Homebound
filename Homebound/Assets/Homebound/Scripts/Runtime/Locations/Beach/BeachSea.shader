// 海面（Homebound/Beach Sea）：不透明的一整片網格（近的地方是細的格子、遠的地方一圈大三角形，一直到海平線）。
// <para>
// 頂點著色器：湧浪、碎浪之後的白浪、水邊的上下（溯上）都用 BeachCommon.hlsl 的 BeachSeaHeight 算，只看「離岸距離」和時間
// （每個頂點的離岸距離、底下沙的高度、離岸的方向都是建網格時算好的，存在 uv1、uv2），所以浪一定和岸邊平行；海面和沙灘相交的那一條線就是水邊，
// 浪一來，水邊就沿著沙灘往上爬、再退下去。
// 片段著色器：海水的顏色（淺的地方透出濕的沙）、天空的倒影（和天空同一個式子，看得到雲和地平線的顏色）、太陽在水面上的反光帶
// （照圓盤的方向算，越遠越粗糙，遠處連成一條平順的光帶，不會一閃一閃）、浪頭被太陽透過去的光、白浪和水邊的泡沫、遠方接到海平線的顏色。
// 不用即時燈、不做即時反射、不投影子、不受霧影響；支援 VR 的單通道實例化。
// </para>
// 移動向量（MotionVectors pass）：海面在頂點著色器裡動，物件本身不動，所以用上一幀的時間（_HbBeachTimePrev）再算一次上一幀的位置
// （照 Aquarium 的魚的著色器、URP 17.6 的 ObjectMotionVectors.hlsl）。只有打開時間累積的方法時 URP 才畫它，平常（MSAA）完全不受影響。
Shader "Homebound/Beach Sea"
{
    Properties
    {
        [NoScaleOffset] _RippleTex ("細的波紋（法線，可以無縫重複）", 2D) = "bump" {}
        _RippleScaleA ("大的波紋：每公尺幾張", Float) = 0.11
        _RippleScaleB ("小的波紋：每公尺幾張", Float) = 0.37
        _RippleStrength ("波紋的強度", Float) = 0.55
        _WetSand ("水底的濕沙（線性）", Color) = (0.16, 0.12, 0.085, 1)
        _Absorb ("海水吸收光的程度（紅綠藍，每公尺）", Vector) = (2.6, 1.3, 0.95, 0)
        _GlitterMax ("反光帶最亮的值", Float) = 7
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _RippleScaleA;
            float _RippleScaleB;
            float _RippleStrength;
            half4 _WetSand;
            float4 _Absorb;
            float _GlitterMax;
        CBUFFER_END

        TEXTURE2D(_RippleTex);
        SAMPLER(sampler_RippleTex);

        #include "BeachCommon.hlsl"

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 uv1 : TEXCOORD1;   // x：底下沙的高度（世界 y）、y：離岸距離（公尺）、z：浪的振幅比例（遠的海 0）
            float2 uv2 : TEXCOORD2;   // 離岸的方向（世界 xz，單位向量）
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // 這個頂點在時間 t 的位置（物件座標）
        float3 SeaPositionOS(Attributes v, float t)
        {
            float3 p = v.positionOS;
            p.y += BeachSeaHeight(v.uv1.y, v.uv1.z, t);
            return p;
        }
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
                float4 sea : TEXCOORD2;      // x：沙的高度、y：離岸距離、z：振幅比例、w：浪頭（這一點的高度 ÷ 振幅）
                float2 offshore : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float t = _HbBeachTime;
                float s = v.uv1.y, amp = v.uv1.z;
                float h = BeachSeaHeight(s, amp, t);
                // 沿著離岸方向的斜率（數值微分）→ 法線
                float slope = (BeachSeaHeight(s + 0.3, amp, t) - BeachSeaHeight(s - 0.3, amp, t)) / 0.6;
                float2 dir = v.uv2;
                float3 n = normalize(float3(-slope * dir.x, 1.0, -slope * dir.y));
                float3 positionOS = v.positionOS + float3(0.0, h, 0.0);
                o.positionWS = TransformObjectToWorld(positionOS);
                o.normalWS = TransformObjectToWorldNormal(n);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.sea = float4(v.uv1.x, s, amp, h / max(_HbBeachWave.z * amp, 1e-3));
                o.offshore = dir;
                return o;
            }

            float3 Ripple(float2 uv)
            {
                float3 n = SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, uv).xyz * 2.0 - 1.0;
                return n;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = _HbBeachTime;
                float3 cameraWS = GetCameraPositionWS();
                float3 toCamera = cameraWS - i.positionWS;
                float dist = length(toCamera);
                float3 V = toCamera / max(dist, 1e-4);
                float3 L = _HbBeachSunDir.xyz;

                // ---- 法線：浪的大形狀 ＋ 兩層慢慢漂的細波紋（越遠越淡，改由粗糙度表現） ----
                float2 xz = i.positionWS.xz;
                // 三層：大的起伏、中的、小的（小的那一層轉 37 度，紋路才不會對齊成格子）
                float2 xzB = float2(xz.x * 0.8 - xz.y * 0.6, xz.x * 0.6 + xz.y * 0.8);
                float3 r0 = Ripple(xz * (_RippleScaleA * 0.29) + float2(0.004, -0.006) * t + 0.71);
                float3 r1 = Ripple(xz * _RippleScaleA + float2(0.011, -0.017) * t);
                float3 r2 = Ripple(xzB * _RippleScaleB + float2(-0.023, -0.009) * t + 0.37);
                float fade = lerp(1.0, 0.3, saturate(dist / 300.0));
                float2 slope = (r0.xy * 0.45 + r1.xy * 0.5 + r2.xy * 0.3) * _RippleStrength * fade;
                float3 N = normalize(normalize(i.normalWS) + float3(slope.x, 0.0, slope.y));
                float NdV = saturate(dot(N, V));

                // ---- 天空的倒影 ----
                float3 R = reflect(-V, N);
                R.y = max(R.y, 0.004);
                R = normalize(R);
                float3 reflection = BeachSkyWithClouds(R);
                float F = 0.02 + 0.98 * pow(1.0 - NdV, 5.0);

                // ---- 太陽的反光帶（照圓盤的方向；越遠越粗糙，遠處連成平順的一條） ----
                float3 H = normalize(L + V);
                float NdH = saturate(dot(N, H));
                float alpha = lerp(0.05, 0.17, saturate(dist / 700.0));
                float a2 = alpha * alpha;
                float d = NdH * NdH * (a2 - 1.0) + 1.0;
                float D = a2 / (PI * d * d);
                float VdH = saturate(dot(V, H));
                float FH = 0.02 + 0.98 * pow(1.0 - VdH, 5.0);
                float spec = D * FH / (4.0 * max(NdV, 0.08));
                float3 glitter = _HbBeachSunLight.rgb * min(spec * 0.09 * _HbBeachFoam.a, _GlitterMax);

                // ---- 海水的顏色：深的地方是海水本身，淺的地方透出濕的沙 ----
                float3 ambient = _HbBeachAmbient.rgb;
                float3 body = _HbBeachSeaDeep.rgb * (ambient * 0.9 + _HbBeachSunLight.rgb * 0.10);
                float depth = max(i.positionWS.y - i.sea.x, 0.0);
                float path = depth / max(NdV, 0.18);
                float3 transmit = exp(-_Absorb.xyz * path);
                float3 bottom = _WetSand.rgb * (ambient * 1.1 + _HbBeachSunLight.rgb * 0.12);
                float3 water = lerp(body, bottom, transmit);
                // 浪頭：看向太陽時，浪的尖端被太陽透過去（淡淡的青綠）
                float crest = saturate(i.sea.w) * saturate(i.sea.z);
                float toward = pow(saturate(dot(-V, L)), 3.0);
                water += _HbBeachSeaShallow.rgb * _HbBeachSunLight.rgb * crest * toward * 0.35;

                float3 col = lerp(water, reflection, F) + glitter;

                // ---- 泡沫：白浪（碎浪帶）和水邊 ----
                float s = i.sea.y;
                float2 along = float2(i.offshore.y, -i.offshore.x);
                float2 fp = float2(dot(xz, along), s);
                float lace = BeachFbm(fp * float2(0.55, 1.6) + float2(0.0, t * 0.10), 4);
                float lace2 = BeachFbm(fp * float2(2.2, 4.5) + float2(3.1, t * 0.25), 3);
                float bore = BeachBoreFoam(s, t) * saturate(i.sea.z);
                float edge = 1.0 - smoothstep(0.0, 0.055, depth);
                float foam = saturate(bore * 1.5 * smoothstep(0.22, 0.55, lace + lace2 * 0.35));
                foam = max(foam, edge * (0.45 + 0.5 * smoothstep(0.20, 0.50, lace2)));
                float3 foamLight = ambient * 1.05 + _HbBeachSunLight.rgb * (0.30 + 0.45 * toward);
                col = lerp(col, _HbBeachFoam.rgb * foamLight, foam);

                // ---- 遠方：接到海平線的顏色（和天空的球在地平線以下畫的一樣） ----
                float haze = smoothstep(380.0, 1360.0, dist);
                col = lerp(col, BeachFarSea(-V), haze * haze);
                return half4(col, 1.0);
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
                o.positionCS = TransformObjectToHClip(SeaPositionOS(v, _HbBeachTime));
                return o;
            }

            half DepthFrag(DepthVaryings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        // 移動向量（見檔頭）。放在最後面：前面幾個 pass 的序號不變。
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
                float3 positionWS = TransformObjectToWorld(SeaPositionOS(v, _HbBeachTime));
                float3 previousWS = mul(UNITY_PREV_MATRIX_M, float4(SeaPositionOS(v, _HbBeachTimePrev), 1.0)).xyz;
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
    }
    Fallback Off
}
