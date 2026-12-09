// 遊樂園的天空（Homebound/Amusement Sky）：黃昏到剛入夜（太陽在地平線下約 4 度，blue hour）。
// 一個包住鏡頭的球（每隻眼睛各自以自己為中心，等於在無限遠：VR 裡沒有視差），深度放在遠裁切面，在不透明的東西畫完之後畫（佇列 2501），
// 只畫在沒有東西的地方。顏色全部用方向算：天頂深藍 → 地平線；太陽那一側的地平線橘紅、再上面淡淡的粉紫；
// 反方向的地平線上一條比較暗的藍（地球的影子）和它上緣的粉紅；地平線以下是遠方的城市（和霧的顏色接起來，有一點一點的燈）；
// 夕陽那一側高一點的地方一顆亮星（宵の明星）。最後在 sRGB 上加一點點抖動（深色的漸層在 8 位元的畫面上不會一圈一圈的）。
// 天空不會動，不寫深度：移動向量用 URP 從深度算的鏡頭移動（遠裁切面）就對了。不受霧影響。支援 VR 的單通道實例化。
Shader "Homebound/Amusement Sky"
{
    Properties
    {
        _ZenithColor ("天頂", Color) = (0.035, 0.055, 0.16, 1)
        _UpperColor ("天空的中段", Color) = (0.08, 0.12, 0.30, 1)
        _HorizonColor ("地平線（太陽的反方向）", Color) = (0.26, 0.24, 0.36, 1)
        _GlowColor ("太陽那一側的地平線", Color) = (1.0, 0.45, 0.20, 1)
        _GlowHighColor ("太陽那一側高一點的粉紫", Color) = (0.55, 0.28, 0.38, 1)
        _ShadowColor ("地球的影子（反方向的地平線）", Color) = (0.12, 0.13, 0.25, 1)
        _BeltColor ("影子上緣的粉紅", Color) = (0.30, 0.16, 0.20, 1)
        _GroundColor ("地平線以下（和霧一樣）", Color) = (0.07, 0.07, 0.11, 1)
        _CityLightColor ("遠方城市的燈", Color) = (1.0, 0.78, 0.50, 1)
        _SunDir ("往太陽的方向", Vector) = (-0.32, -0.07, -0.945, 0)
        _StarDir ("亮星的方向", Vector) = (-0.62, 0.20, -0.76, 0)
        _GlowStrength ("夕陽的強度", Float) = 1
        _Exposure ("整體亮度", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-499" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Skybox" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _UpperColor;
                half4 _HorizonColor;
                half4 _GlowColor;
                half4 _GlowHighColor;
                half4 _ShadowColor;
                half4 _BeltColor;
                half4 _GroundColor;
                half4 _CityLightColor;
                float4 _SunDir;
                float4 _StarDir;
                half _GlowStrength;
                half _Exposure;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;   // 單位球上的點（只用方向）
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 dir = normalize(v.positionOS);
                float3 positionWS = GetCameraPositionWS() + dir * 50.0;
                float4 cs = TransformWorldToHClip(positionWS);
                // 深度放在遠裁切面（往裡面一點點，不會被裁掉）：只畫在沒有東西的地方
                #if UNITY_REVERSED_Z
                    cs.z = cs.w * 1e-6;
                #else
                    cs.z = cs.w * (1.0 - 1e-6);
                #endif
                o.positionCS = cs;
                o.direction = dir;
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half3 SkyColor(float3 d)
            {
                float e = d.y;
                float3 sunH = normalize(float3(_SunDir.x, 0.0, _SunDir.z));
                float2 dh = d.xz;
                float lenH = max(length(dh), 1e-5);
                float cosA = dot(float3(dh.x, 0.0, dh.y) / lenH, sunH);
                float toward = saturate(cosA * 0.5 + 0.5);
                float away = saturate(-cosA * 0.5 + 0.5);

                // 地平線到天頂
                float up = saturate(e);
                float t = pow(up, 0.5);
                half3 sky = lerp(_HorizonColor.rgb, _UpperColor.rgb, smoothstep(0.0, 0.55, t));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.45, 1.0, t));

                // 太陽那一側：地平線附近的橘紅（很窄），再上面一點粉紫（寬）
                float sunSide = pow(toward, 3.0);
                float low = exp(-max(e, 0.0) / 0.075);
                float mid = exp(-max(e, 0.0) / 0.30);
                sky = lerp(sky, _GlowColor.rgb, saturate(sunSide * low * 0.92 * _GlowStrength));
                sky += _GlowHighColor.rgb * (pow(toward, 1.6) * mid * (1.0 - low) * 0.55 * _GlowStrength);

                // 反方向：地平線上一條暗一點的藍（地球的影子），上緣一條淡粉紅
                float anti = pow(away, 1.6);
                float shadowBand = 1.0 - smoothstep(0.015, 0.085, e);
                sky = lerp(sky, _ShadowColor.rgb, anti * shadowBand * 0.65 * step(0.0, e));
                float belt = exp(-pow((e - 0.115) / 0.05, 2.0));
                sky += _BeltColor.rgb * (anti * belt * 0.55);

                // 地平線以下：遠方的城市（霧的顏色），太陽那一側帶一點暖；一點一點的燈
                if (e < 0.0)
                {
                    float k = saturate(-e / 0.03);
                    half3 haze = lerp(_GroundColor.rgb, _GroundColor.rgb * 1.25 + _GlowColor.rgb * 0.05, sunSide);
                    sky = lerp(lerp(sky, haze, 0.75), haze, k);
                    // 燈：方位、仰角切成小格（約 0.18 度），少數格子裡有一顆柔和的小點
                    float az = atan2(d.z, d.x);
                    float2 cell = float2(az / 0.0031, e / 0.0031);
                    float2 id = floor(cell);
                    float2 f = frac(cell) - 0.5;
                    float h = Hash21(id);
                    float dots = step(0.955, h) * smoothstep(0.5, 0.05, length(f));
                    float band = smoothstep(0.0, 0.004, -e) * (1.0 - smoothstep(0.03, 0.06, -e));
                    sky += _CityLightColor.rgb * (dots * band * (0.25 + 0.75 * frac(h * 37.0)) * 0.6);
                }

                // 宵の明星：一顆柔和的亮點（半徑約 0.12 度）
                float3 star = normalize(_StarDir.xyz);
                float s = saturate(1.0 - acos(saturate(dot(d, star))) / 0.0021);
                sky += half3(1.0, 0.97, 0.9) * (s * s * 2.5);
                return sky * _Exposure;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 color = SkyColor(normalize(i.direction));
                // 抖動（sRGB 上 ±0.5/255）：深色的漸層不會一圈一圈的
                float n = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715)))) - 0.5;
                half3 srgb = LinearToSRGB(max(color, 0.0));
                color = SRGBToLinear(saturate(srgb + n / 255.0));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
