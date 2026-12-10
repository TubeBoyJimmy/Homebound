// 山上的步道的天空（Homebound/Hill Sky）：秋天下午的晴天。一個很大的半球（從裡面看），顏色照看出去的方向算：
// 地平線附近是淡淡的霾（和霧的顏色一樣，遠山會融進去）、往上變成秋天乾淨的藍；太陽那一側的地平線偏暖、比較亮；
// 太陽本身是一個小圓盤加上光暈（太陽的方向由 HillTrailLighting 設定，和主光源一致）；高空有一片薄薄的鱗雲（貼圖，不會動）。
// 不受霧影響、不寫深度（畫在所有東西後面）；天空不動，所以不需要自己的移動向量（鏡頭的移動由 URP 用深度算）。
// 支援 VR 的單通道實例化。沒有任何文字。
Shader "Homebound/Hill Sky"
{
    Properties
    {
        _ZenithColor ("天頂的顏色", Color) = (0.24, 0.45, 0.78, 1)
        _HorizonColor ("地平線的顏色（＝霧）", Color) = (0.72, 0.76, 0.80, 1)
        _SunHorizonColor ("太陽那一側地平線的顏色", Color) = (1.0, 0.86, 0.66, 1)
        _GroundColor ("地平線以下的顏色", Color) = (0.55, 0.57, 0.58, 1)
        _SunDirection ("往太陽的方向", Vector) = (0.81, 0.34, 0.47, 0)
        _SunColor ("太陽的顏色", Color) = (1.0, 0.93, 0.80, 1)
        _SunDiscIntensity ("太陽圓盤的亮度", Float) = 6
        _SunGlowIntensity ("光暈的亮度", Float) = 0.9
        _GradientPower ("從地平線到天頂的變化", Float) = 0.45
        [NoScaleOffset] _CloudTex ("鱗雲（a 是濃淡）", 2D) = "black" {}
        _CloudScale ("雲的大小", Float) = 0.6
        _CloudColor ("雲的顏色", Color) = (1, 1, 1, 1)
        _CloudShade ("雲的暗面", Color) = (0.70, 0.74, 0.82, 1)
        _CloudOpacity ("雲的濃度", Float) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Skybox" }

        Pass
        {
            Name "Sky"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _SunHorizonColor;
                half4 _GroundColor;
                float4 _SunDirection;
                half4 _SunColor;
                half _SunDiscIntensity;
                half _SunGlowIntensity;
                half _GradientPower;
                float _CloudScale;
                half4 _CloudColor;
                half4 _CloudShade;
                half _CloudOpacity;
            CBUFFER_END

            TEXTURE2D(_CloudTex);
            SAMPLER(sampler_CloudTex);

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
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
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 dir = normalize(i.positionWS - GetCameraPositionWS());
                float3 sun = normalize(_SunDirection.xyz);
                float h = dir.y;
                float toSun = saturate(dot(dir, sun));
                // 太陽那一側（水平方向）的比例：地平線的霾偏暖、比較亮
                float2 flatDir = normalize(dir.xz + float2(1e-4, 0.0));
                float2 flatSun = normalize(sun.xz + float2(1e-4, 0.0));
                float sunSide = pow(saturate(dot(flatDir, flatSun) * 0.5 + 0.5), 3.0);
                half3 horizon = lerp(_HorizonColor.rgb, _SunHorizonColor.rgb, sunSide * 0.75);
                half3 color;
                if (h >= 0.0)
                {
                    float t = pow(saturate(h), _GradientPower);
                    color = lerp(horizon, _ZenithColor.rgb, t);
                    // 地平線上一條很薄、很亮的霾
                    color += horizon * 0.12 * pow(1.0 - saturate(h), 12.0);
                }
                else
                {
                    color = lerp(horizon, _GroundColor.rgb, saturate(-h * 6.0));
                }
                // 光暈：大範圍、柔和的偏暖亮光（近地平線時更暖）
                color += _SunColor.rgb * (pow(toSun, 6.0) * 0.30 + pow(toSun, 48.0) * 0.55) * _SunGlowIntensity;
                // 鱗雲：平面投影到天上（越靠近地平線越扁、越淡），朝太陽的一側比較亮
                if (h > 0.02)
                {
                    float2 cloudUV = dir.xz / (h + 0.18) * _CloudScale;
                    half density = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, cloudUV).a;
                    half fade = saturate((h - 0.02) * 6.0) * (1.0 - saturate((h - 0.75) * 3.0));
                    half lit = lerp(0.65, 1.15, pow(toSun, 2.0));
                    half3 cloud = lerp(_CloudShade.rgb, _CloudColor.rgb * lit, saturate(density * 1.4));
                    color = lerp(color, cloud, density * fade * _CloudOpacity);
                }
                // 太陽的圓盤（角直徑約 0.5 度，邊緣柔和）
                float disc = smoothstep(0.99994, 0.99997, dot(dir, sun));
                color += _SunColor.rgb * disc * _SunDiscIntensity;
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
