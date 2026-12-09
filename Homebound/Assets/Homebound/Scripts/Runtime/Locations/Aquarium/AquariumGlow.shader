// 水的光（Homebound/Aquarium Glow）：加亮（Blend One One）的半透明片，不用即時燈、不用後製。
// _Mode：0 水槽裡從水面斜斜照下來的光束（下端慢慢擺、亮度慢慢變）；1 展示廳地上的水波光影（從水槽那邊往廳裡淡掉）；
// 2 從窗口往上看到的水面（底面亮亮的、會動的波紋）。水槽裡的兩種依視線在水裡走的距離變淡。支援 VR 的單通道實例化。
Shader "Homebound/Aquarium Glow"
{
    Properties
    {
        _BaseColor ("顏色（加在畫面上）", Color) = (0.5, 0.8, 1, 1)
        _Mode ("用途：0 光束、1 地上的水波光、2 水面", Float) = 0
        _Phase ("相位（弧度）", Float) = 0
        _Sway ("光束下端擺動的幅度（公尺）", Float) = 0.12
        _CausticScale ("水波光的密度（每公尺幾張）", Float) = 0.5
        [NoScaleOffset] _CausticTex ("水波光影（灰階）", 2D) = "black" {}
        _WaterPlaneZ ("水從哪裡開始（壓克力的水那一側，z）", Float) = 9.75
        _FogDensity ("水的濁度（每公尺）", Float) = 0.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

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
                float _Mode;
                float _Phase;
                float _Sway;
                float _CausticScale;
                float _WaterPlaneZ;
                float _FogDensity;
            CBUFFER_END

            #include "AquariumCommon.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;   // 光束：x 橫的 0–1、y 從下（0）到上（1）；地上的水波光：y 從廳裡（0）到水槽（1）
                float2 uv1 : TEXCOORD1;  // x：這一條光束自己的相位（好幾條光束合成一個網格，一次畫完）
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float phase : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS = TransformObjectToWorld(v.positionOS);
                float phase = _Phase + v.uv1.x;
                if (_Mode < 0.5)
                {
                    // 光束的下端慢慢左右擺（上端固定在水面）
                    positionWS.x += (1.0 - v.uv.y) * _Sway * sin(_HbAquaTime * 0.31 + phase);
                }
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = v.uv;
                o.phase = phase;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = _HbAquaTime;
                half3 color;
                if (_Mode < 0.5)
                {
                    half edge = sin(PI * saturate(i.uv.x));
                    edge *= edge;
                    half fall = pow(saturate(i.uv.y), 1.4);
                    half flicker = 0.72 + 0.28 * sin(t * 0.53 + i.phase * 1.7) * sin(t * 0.21 + i.phase);
                    float path = WaterPathLength(GetCameraPositionWS(), i.positionWS, _WaterPlaneZ);
                    color = _BaseColor.rgb * edge * fall * flicker * exp(-_FogDensity * path);
                }
                else if (_Mode < 1.5)
                {
                    half caustic = CausticPattern(i.positionWS.xz * _CausticScale, t);
                    half toward = smoothstep(0.0, 1.0, saturate(i.uv.y));
                    half side = sqrt(sin(PI * saturate(i.uv.x)));
                    color = _BaseColor.rgb * caustic * toward * toward * side;
                }
                else
                {
                    half caustic = CausticPattern(i.positionWS.xz * _CausticScale, t);
                    float path = WaterPathLength(GetCameraPositionWS(), i.positionWS, _WaterPlaneZ);
                    color = _BaseColor.rgb * (0.25 + 0.85 * caustic) * exp(-1.1 * _FogDensity * path);
                }
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
