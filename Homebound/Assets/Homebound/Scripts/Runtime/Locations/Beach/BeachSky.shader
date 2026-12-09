// 海邊的天空（Homebound/Beach Sky）：畫在一顆很大的球（半徑 1440 公尺）的內側。顏色只看「從鏡頭往這個像素的方向」，
// 不看球的位置，所以太陽、雲都像在無限遠（走動時不會跟著飄）。漸層、光暈、雲、太陽的圓盤都在 BeachCommon.hlsl。
// 地平線以下（海面網格最外圈和地平線之間的一條細縫）畫成遠方的海的顏色，和海面接得起來。
// 不用即時燈、不受霧影響、不投影子；不寫移動向量（天空不會動，URP 用深度算的鏡頭移動就對了）；支援 VR 的單通道實例化。
// 輸出加一點點抖動（±0.5／255），大片的漸層才不會出現一圈一圈的色階。
Shader "Homebound/Beach Sky"
{
    Properties
    {
        _Exposure ("整體亮度", Float) = 1
    }

    SubShader
    {
        // 不透明的最後面畫（被前面的東西擋住的像素不用算）
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+400" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Exposure;
        CBUFFER_END

        #include "BeachCommon.hlsl"
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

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
                float3 col;
                if (dir.y < 0.0)
                {
                    col = BeachFarSea(dir);
                }
                else
                {
                    col = BeachSkyWithClouds(dir);
                    // 太陽的圓盤：邊緣反鋸齒、邊緣稍暗（臨邊昏暗）
                    float3 S = _HbBeachSunDir.xyz;
                    float angle = 2.0 * asin(saturate(length(dir - S) * 0.5));
                    float r = _HbBeachSunDir.w;
                    float aa = max(fwidth(angle), 1e-5);
                    float disc = 1.0 - smoothstep(r - aa, r + aa, angle);
                    float limb = 1.0 - 0.30 * pow(saturate(angle / r), 2.0);
                    col += _HbBeachSunDisc.rgb * disc * limb;
                }
                col *= _Exposure;
                // 抖動：大片漸層不出現色階
                float dither = (BeachHash(i.positionCS.xy) - 0.5) / 255.0;
                col += dither;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
