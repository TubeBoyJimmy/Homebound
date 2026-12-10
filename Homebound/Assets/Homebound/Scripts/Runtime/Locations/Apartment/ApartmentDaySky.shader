// 白天的天空（第八批 W4-F daytime：他的住處、公園、咖啡廳的白天版本共用；見 ApartmentDaySky.cs）。
// 以地點原點為中心的大圓頂：地平線到天頂的漸層、太陽那一側地平線偏暖、太陽的光暈和圓盤、平面投影的雲（越靠近地平線越小、越淡）。
// 不吃霧：霧的顏色就是地平線的顏色，遠的建築融進天空。在不透明物體之後畫（透明物體的佇列之前），不寫深度，只填沒有東西的地方。
Shader "Homebound/Day Sky"
{
    Properties
    {
        _CloudTex ("Clouds (R = density, tileable)", 2D) = "black" {}
        _ZenithColor ("Zenith", Color) = (0.28, 0.48, 0.80, 1)
        _HorizonColor ("Horizon haze", Color) = (0.76, 0.81, 0.87, 1)
        _SunHorizonColor ("Horizon toward the sun", Color) = (1.0, 0.89, 0.74, 1)
        _GroundColor ("Below the horizon", Color) = (0.62, 0.66, 0.70, 1)
        _SunDirection ("Direction to the sun (object space)", Vector) = (0, 0.5, 0.86, 0)
        _SunColor ("Sun", Color) = (1, 0.95, 0.85, 1)
        _CloudLitColor ("Cloud lit", Color) = (1, 0.98, 0.95, 1)
        _CloudShadeColor ("Cloud shade", Color) = (0.70, 0.74, 0.82, 1)
        _CloudCoverage ("Cloud coverage", Range(0, 1)) = 0.45
        _CloudScale ("Cloud scale", Float) = 0.6
        _CloudOffset ("Cloud offset (xy)", Vector) = (0, 0, 0, 0)
        _Exposure ("Exposure", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Transparent-200" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Skybox" }
        Pass
        {
            Name "DaySky"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudTex);
            SAMPLER(sampler_CloudTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _CloudTex_ST;
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _SunHorizonColor;
                half4 _GroundColor;
                float4 _SunDirection;
                half4 _SunColor;
                half4 _CloudLitColor;
                half4 _CloudShadeColor;
                float _CloudCoverage;
                float _CloudScale;
                float4 _CloudOffset;
                float _Exposure;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // 圓頂的中心就是物件的原點：物件空間的位置就是看出去的方向（鏡頭離中心只有幾公尺，圓頂有幾百公尺，視差可以忽略）
                output.direction = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                float3 sun = normalize(_SunDirection.xyz);
                float up = d.y;
                float cosSun = dot(d, sun);
                float sunSide = saturate(cosSun * 0.5 + 0.5);

                // 漸層：地平線附近是一層霾，越往上越藍
                float h = saturate(up);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(h, 0.5));
                // 太陽那一側的地平線偏暖
                float band = pow(1.0 - h, 5.0);
                sky = lerp(sky, _SunHorizonColor.rgb, band * pow(sunSide, 4.0) * 0.85);
                // 太陽的光暈（大、淡）和圓盤（約 1 度，比真的大一點，泛光才看得到）
                float c = saturate(cosSun);
                sky += _SunColor.rgb * (pow(c, 10.0) * 0.10 + pow(c, 120.0) * 0.45);
                sky += _SunColor.rgb * smoothstep(0.99980, 0.99993, cosSun) * 4.0;

                if (up > 0.0)
                {
                    // 雲：投影在一個水平面上（越靠近地平線越小、越密），地平線附近淡掉
                    float2 uv = d.xz / (up + 0.10) * _CloudScale + _CloudOffset.xy;
                    float density = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uv).r;
                    float edge = 1.0 - _CloudCoverage;
                    float cover = smoothstep(edge, edge + 0.22, density) * saturate(up * 7.0);
                    // 朝太陽的那一側亮、雲的厚處暗一點；太陽附近的雲邊有一圈亮邊
                    half3 cloud = lerp(_CloudShadeColor.rgb, _CloudLitColor.rgb, saturate(0.45 + 0.55 * sunSide - 0.35 * (density - edge)));
                    cloud += _SunColor.rgb * pow(c, 6.0) * 0.30 * (1.0 - cover);
                    sky = lerp(sky, cloud, cover * 0.94);
                }
                else
                {
                    sky = lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-up * 10.0));
                }
                return half4(sky * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
}
