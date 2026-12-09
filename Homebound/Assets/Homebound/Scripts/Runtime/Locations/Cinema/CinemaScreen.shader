// 電影院的銀幕和光（Homebound/Cinema Screen）：不用即時燈、不吃霧、沒有任何時間的計算（會動的都由 C# 用遊戲的時間推進，這裡不會自己閃）。
// _Mode：
//   0 銀幕的畫面（不透明、自己發光）：最多三層的背景漸層，加上最多 24 個柔邊的形狀（色塊、圓環、光帶、圓盤）。
//     形狀和顏色每一幀由 CinemaScreen 用全域變數交過來（_HbCinema*）；CinemaPicture.Shade 用同一套數學算平均顏色，兩邊要一起改。
//   1 放映的光束（加亮）：正面看最亮、邊緣淡掉（像有體積）；靠放映窗亮、往銀幕慢慢變淡。uv.y：放映窗 0、銀幕 1。
//   2 地上的光暈（加亮）：方塊的中心最亮、圓形淡到邊緣。
//   3 長條的光暈（加亮）：uv.y = 0 那一邊最亮、往 uv.y = 1 淡掉；uv.x 的兩端也淡掉（燈槽照在牆上緣、天花板邊的光）。
// 支援 VR 的單通道實例化。銀幕（_Mode 0）另外有 DepthOnly、DepthNormals 兩個 pass（環境光遮蔽要用）；加亮的三種在透明的佇列，不會用到它們。
Shader "Homebound/Cinema Screen"
{
    Properties
    {
        _BaseColor ("顏色（光束、光暈：加在畫面上）", Color) = (1, 1, 1, 1)
        _Mode ("用途：0 銀幕、1 光束、2 地上的光暈、3 長條的光暈", Float) = 0
        _Gain ("亮度倍數", Float) = 1
        _Aspect ("銀幕的寬高比", Float) = 2.39
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Mode;
            float _Gain;
            float _Aspect;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #define HB_CINEMA_MAX_SHAPES 24
            #define HB_CINEMA_MAX_LAYERS 3

            // 全域變數（CinemaPicture.Upload）：同一時間只有一個電影院
            float4 _HbCinemaShapeA[HB_CINEMA_MAX_SHAPES];   // xy 中心（銀幕座標）、z 形狀參數
            float4 _HbCinemaShapeB[HB_CINEMA_MAX_SHAPES];   // rgb 顏色（線性，已乘上權重）、w 種類（0 色塊、1 圓環、2 光帶、3 圓盤）
            float4 _HbCinemaShapeC[HB_CINEMA_MAX_SHAPES];   // xy 方向（cos、sin）、zw 1 ÷ 半徑
            float4 _HbCinemaBackA[HB_CINEMA_MAX_LAYERS];    // 背景漸層起點的顏色（已乘權重）
            float4 _HbCinemaBackB[HB_CINEMA_MAX_LAYERS];    // 背景漸層終點的顏色（已乘權重）
            float4 _HbCinemaBackDir[HB_CINEMA_MAX_LAYERS];  // xy 漸層的中心、zw 方向 ÷ 長度的平方
            float _HbCinemaShapeCount;
            float _HbCinemaLayerCount;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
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
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            // 柔邊：x = 0 時 1、x ≥ 1 時 0，中間是 (1 − x²)²（和 CinemaPicture.Bump 一樣）
            float Bump(float x)
            {
                float t = saturate(1.0 - x * x);
                return t * t;
            }

            // 銀幕座標的顏色（和 CinemaPicture.Shade 一樣）
            float3 Picture(float2 uv)
            {
                float2 p = float2(uv.x * _Aspect, uv.y);
                float3 col = 0;
                int layers = (int)_HbCinemaLayerCount;
                [loop] for (int k = 0; k < layers; k++)
                {
                    float4 dir = _HbCinemaBackDir[k];
                    float t = saturate(dot(p - dir.xy, dir.zw) + 0.5);
                    t = t * t * (3.0 - 2.0 * t);
                    col += lerp(_HbCinemaBackA[k].rgb, _HbCinemaBackB[k].rgb, t);
                }
                int count = (int)_HbCinemaShapeCount;
                [loop] for (int i = 0; i < count; i++)
                {
                    float4 a = _HbCinemaShapeA[i];
                    float4 b = _HbCinemaShapeB[i];
                    float4 c = _HbCinemaShapeC[i];
                    float2 d = p - a.xy;
                    float2 q = float2(d.x * c.x + d.y * c.y, -d.x * c.y + d.y * c.x) * c.zw;
                    float r = length(q);
                    float v;
                    if (b.w < 0.5) v = Bump(r);
                    else if (b.w < 1.5) v = Bump(abs(r - 1.0) * a.z);
                    else if (b.w < 2.5) v = Bump(abs(q.y)) * Bump(max(abs(q.x) - 0.5, 0.0) * 2.0);
                    else v = 1.0 - smoothstep(1.0 - a.z, 1.0 + a.z, r);
                    col += b.rgb * v;
                }
                return saturate(col);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 color;
                if (_Mode < 0.5)
                {
                    color = Picture(i.uv) * _Gain;
                }
                else if (_Mode < 1.5)
                {
                    float3 n = normalize(i.normalWS);
                    float3 toCamera = normalize(GetCameraPositionWS() - i.positionWS);
                    float facing = abs(dot(n, toCamera));
                    float soft = facing * facing;
                    float along = saturate(i.uv.y);
                    float fall = smoothstep(0.0, 0.05, along) * (0.25 + 0.75 * (1.0 - along) * (1.0 - along)) * (1.0 - smoothstep(0.93, 1.0, along));
                    color = _BaseColor.rgb * soft * fall * _Gain;
                }
                else if (_Mode < 2.5)
                {
                    float2 c = i.uv * 2.0 - 1.0;
                    color = _BaseColor.rgb * Bump(length(c)) * _Gain;
                }
                else
                {
                    float across = Bump(saturate(i.uv.y));
                    float ends = smoothstep(0.0, 0.08, i.uv.x) * smoothstep(0.0, 0.08, 1.0 - i.uv.x);
                    color = _BaseColor.rgb * across * ends * _Gain;
                }
                return half4(color, 1.0);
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

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                return o;
            }

            half DepthFrag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings NormalsVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 NormalsFrag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 normalWS = normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remapped = saturate(octNormalWS * 0.5 + 0.5);
                    return half4(PackFloat2To888(remapped), 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
