// 遊樂園的燈點（Homebound/Amusement Lights）：燈串的燈泡、觀覽車的輪廓燈、路燈、城市的窗和路上的燈。
// 加亮（Blend One One）、不寫深度；每一盞燈是一片朝鏡頭的柔和圓點，至少 _MinPixels 個像素大，畫大了就照面積調暗（遠處不會一閃一閃）。
// 城市的燈一盞一盞亮起來：每盞燈有自己的門檻（uv1.x），_Coverage（程式慢慢加大）跨過門檻後在 _FadeWidth 的範圍裡慢慢亮起來。
// 霧：遠處的燈照 _FogFade 調暗（不是混成霧的顏色：加亮的東西混霧色會變成一片灰）。
// 移動向量：最後面的 "HbTransparentMotionVectors" pass（TransparentMotionVectors 在打開時間累積的抗鋸齒、放大時才畫）：
// 燈點跟著物件動（觀覽車的輪子在轉、坐觀覽車時整個園區在動），用這一幀、上一幀的物件矩陣各算一次。支援 VR 的單通道實例化。
Shader "Homebound/Amusement Lights"
{
    Properties
    {
        _Brightness ("整體亮度", Float) = 1
        _Coverage ("開燈的比例（0–1）", Float) = 1
        _FadeWidth ("每盞燈從暗到亮的比例範圍", Float) = 0.012
        _LightTime ("時間（秒，程式推進）", Float) = 0
        _WavePeriod ("亮度起伏的週期（秒）", Float) = 24
        _MinPixels ("最小的半徑（像素）", Float) = 1.25
        _FogFade ("霧對燈的影響（0–1）", Float) = 0.55
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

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
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Brightness;
                float _Coverage;
                float _FadeWidth;
                float _LightTime;
                float _WavePeriod;
                float _MinPixels;
                float _FogFade;
            CBUFFER_END

            #include "AmusementLightsCommon.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;          // rgb：顏色 × 亮度 × 面積的調整 × 開燈 × 起伏 × 霧
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(LightAttributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 centerWS = TransformObjectToWorld(v.positionOS);
                float energy;
                float3 positionWS = HbLightCorner(v.uv, v.uv1, v.uv2, centerWS, energy);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = v.uv;
                half visibility = 1.0;
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                    visibility = ComputeFogIntensity(ComputeFogFactor(TransformWorldToHClip(centerWS).z));
                #endif
                half fog = lerp(1.0 - _FogFade, 1.0, visibility);
                half scale = v.uv2.x * energy * HbLightOn(v.uv1.x) * HbLightWave(v.uv1.z, v.uv1.w) * fog * _Brightness;
                o.color = half4(v.color.rgb * scale, 1.0);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return half4(i.color.rgb * HbLightDisc(i.uv), 0.0);
            }
            ENDHLSL
        }

        // 透明物的移動向量（見檔頭）：不寫深度；和場景的深度比，被擋住的不寫；燈點看得到的地方才寫。
        Pass
        {
            Name "HbTransparentMotionVectors"
            Tags { "LightMode" = "HbTransparentMotionVectors" }
            Blend Off
            ZWrite Off
            ZTest LEqual
            Cull Off
            ColorMask RG

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MotionVert
            #pragma fragment MotionFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // 和 Forward pass 一樣的材質常數（SRP Batcher 要每個 pass 一樣）
            CBUFFER_START(UnityPerMaterial)
                float _Brightness;
                float _Coverage;
                float _FadeWidth;
                float _LightTime;
                float _WavePeriod;
                float _MinPixels;
                float _FogFade;
            CBUFFER_END

            #include "AmusementLightsCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"

            struct MotionVaryings
            {
                float4 positionCS : SV_POSITION;
                float4 positionCSNoJitter : TEXCOORD0;
                float4 previousPositionCSNoJitter : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float on : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            MotionVaryings MotionVert(LightAttributes v)
            {
                MotionVaryings o = (MotionVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 centerNow = TransformObjectToWorld(v.positionOS);
                float3 centerPrev = mul(UNITY_PREV_MATRIX_M, float4(v.positionOS, 1.0)).xyz;
                float energy;
                // 方塊的角：上一幀也用這一幀的方向和大小（燈點的移動向量看中心就夠）
                float3 positionWS = HbLightCorner(v.uv, v.uv1, v.uv2, centerNow, energy);
                float3 previousWS = centerPrev + (positionWS - centerNow);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.positionCSNoJitter = mul(_NonJitteredViewProjMatrix, float4(positionWS, 1.0));
                o.previousPositionCSNoJitter = mul(_PrevViewProjMatrix, float4(previousWS, 1.0));
                o.uv = v.uv;
                o.on = HbLightOn(v.uv1.x) * saturate(v.uv2.x * energy);
                return o;
            }

            float4 MotionFrag(MotionVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                clip(HbLightDisc(i.uv) * i.on - 0.05); // 燈點看得到的地方才寫
                return float4(CalcNdcMotionVectorFromCsPositions(i.positionCSNoJitter, i.previousPositionCSNoJitter), 0.0, 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
