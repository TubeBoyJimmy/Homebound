// 水母（Homebound/Aquarium Jelly）：一個水槽裡的水母全部合成一個網格（水族館的四個水母水槽也合在同一個網格），
// 傘慢慢開合、觸手跟著晚一點擺、每一隻自己上下，整群一起慢慢上下漂（和 FishMarker 用同一個式子）。都在頂點著色器裡算。
// 畫法是加亮（Blend One One）：邊緣比較亮，看起來是半透明、會發光的水母。不用即時燈；支援 VR 的單通道實例化。
Shader "Homebound/Aquarium Jelly"
{
    Properties
    {
        _BaseColor ("顏色", Color) = (0.75, 0.86, 1, 1)
        _Brightness ("亮度", Float) = 1
        _PulseRate ("開合的角速度（弧度／秒）", Float) = 2.2
        _PulseDepth ("收縮的比例", Float) = 0.16
        _BobAmplitude ("每一隻自己的上下（公尺）", Float) = 0.03
        _DriftAmplitude ("整群一起上下漂（公尺）", Float) = 0.1
        _DriftRate ("整群上下漂的角速度（弧度／秒）", Float) = 0.273
        _Fresnel ("邊緣變亮的程度", Float) = 1.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-40" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Brightness;
                float _PulseRate;
                float _PulseDepth;
                float _BobAmplitude;
                float _DriftAmplitude;
                float _DriftRate;
                half _Fresnel;
            CBUFFER_END

            #include "AquariumCommon.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;   // 這隻水母自己的座標（傘的頂在上面）
                float3 normalOS : NORMAL;
                half4 color : COLOR;            // rgb 顏色、a 亮度
                float2 uv0 : TEXCOORD0;         // x：傘從中心到邊緣 0–1（觸手：從根到尖 0–1）；y：部位（0 傘、1 邊緣的細觸手、2 生殖腺、3 口腕）
                float4 uv1 : TEXCOORD1;         // xyz 水母的中心、w 相位
                float4 uv2 : TEXCOORD2;         // x 整群上下漂的相位、y 傘的半徑、z 開合快慢的倍數
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float part : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float t = _HbAquaTime;
                float phase = v.uv1.w;
                float rate = _PulseRate * v.uv2.z;
                float cycle = t * rate + phase;
                // 收縮比較快、放鬆比較慢
                float pulse = pow(saturate(sin(cycle)), 2.0);
                float part = v.uv0.y;
                float radius = max(v.uv2.y, 1e-3);
                float3 p = v.positionOS;
                if (part < 0.5 || (part > 1.5 && part < 2.5))
                {
                    float radial = saturate(length(p.xz) / radius);
                    p.xz *= 1.0 - _PulseDepth * pulse * radial;
                    p.y *= 1.0 + 0.6 * _PulseDepth * pulse;
                }
                else
                {
                    // 觸手、口腕：根跟著傘的邊緣收縮，越往尖端越晚、擺得越多
                    float along = v.uv0.x;
                    float late = pow(saturate(sin(cycle - along * 1.5)), 2.0);
                    p.xz *= 1.0 - _PulseDepth * late * (part < 1.5 ? 1.0 : 0.3);
                    p.x += 0.025 * along * sin(t * 0.7 + phase * 1.7 + along * 2.0);
                    p.z += 0.025 * along * cos(t * 0.6 + phase * 2.3 + along * 2.0);
                    p.y += 0.02 * along * sin(cycle - 1.2 - along * 2.0);
                }
                float bob = _BobAmplitude * sin(t * 0.5 * rate + phase * 1.3) + 0.02 * pulse;
                float drift = _DriftAmplitude * sin(t * _DriftRate + v.uv2.x);
                float3 positionWS = TransformObjectToWorld(v.uv1.xyz + p + float3(0.0, bob + drift, 0.0));
                o.positionWS = positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.color = v.color;
                o.part = part;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                half facing = abs(dot(n, v));
                half rim = pow(1.0 - saturate(facing), _Fresnel);
                half glow = i.part > 1.5 && i.part < 2.5 ? 0.55 + 0.45 * rim : 0.10 + 0.90 * rim;
                half3 color = _BaseColor.rgb * i.color.rgb * glow * i.color.a * _Brightness;
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
