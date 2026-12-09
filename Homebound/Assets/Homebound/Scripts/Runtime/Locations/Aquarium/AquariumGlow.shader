// 水的光（Homebound/Aquarium Glow）：加亮（Blend One One）的半透明片，不用即時燈、不用後製。
// _Mode：0 水槽裡從水面斜斜照下來的光束（下端慢慢擺、亮度慢慢變）；1 展示廳地上（或天花板、牆上）的水波光影（從水槽那邊往廳裡淡掉）；
// 2 從窗口往上看到的水面（底面亮亮的、會動的波紋）；3 水波光影的 cookie（畫到 RenderTexture，給水槽的光當 cookie，見 AquariumLightMotion）；
// 4 漂浮的光點（每個光點是一片朝鏡頭的小方塊，在頂點著色器裡慢慢飄）；5 展示廳裡從窗口斜斜落下的光柱（錐體，邊緣淡掉）。
// 水槽裡的東西依視線在水裡走的距離變淡。所有會動的都很慢（週期 10 秒以上），不閃。支援 VR 的單通道實例化。
Shader "Homebound/Aquarium Glow"
{
    Properties
    {
        _BaseColor ("顏色（加在畫面上）", Color) = (0.5, 0.8, 1, 1)
        _Mode ("用途：0 光束、1 地上的水波光、2 水面、3 cookie、4 光點、5 光柱", Float) = 0
        _Phase ("相位（弧度）", Float) = 0
        _Sway ("光束下端擺動的幅度、光點飄動的幅度（公尺）", Float) = 0.12
        _CausticScale ("水波光的密度（每公尺幾張；cookie 是整張重複幾次）", Float) = 0.5
        [NoScaleOffset] _CausticTex ("水波光影（灰階）", 2D) = "black" {}
        _WaterPlaneZ ("水從哪裡開始（壓克力的水那一側，z）", Float) = 9.75
        _FogDensity ("水的濁度（每公尺）", Float) = 0.2
        _CookieFloor ("cookie：亮紋以外的亮度（0–1）", Float) = 0.5
        _CookieGain ("cookie：亮紋的倍數", Float) = 1.6
        _Twinkle ("光點、光柱：亮度慢慢變的幅度（0–1）", Float) = 0.35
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
                half _CookieFloor;
                half _CookieGain;
                half _Twinkle;
            CBUFFER_END

            #include "AquariumCommon.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;   // 光點：光點的中心
                float3 normalOS : NORMAL;       // 光柱：錐面的法線
                half4 color : COLOR;            // 光點：rgb 顏色、a 亮度
                float2 uv : TEXCOORD0;          // 光束：x 橫的 0–1、y 從下（0）到上（1）；地上的水波光：y 從廳裡（0）到水槽（1）；光點：方塊的角（0–1）；光柱：y 從下（0）到上（1）
                float4 uv1 : TEXCOORD1;         // 光束：x 這一條自己的相位；光點：x 相位（0–1）、y 半徑（公尺）、z 1 = 在水槽裡（慢慢往上飄）、w 往上飄的範圍（公尺）
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float phase : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                half4 color : COLOR;
                float2 extra : TEXCOORD4;        // 光點：x 淡入淡出、y 1 = 在水槽裡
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
                float t = _HbAquaTime;
                o.extra = float2(1.0, 0.0);
                if (_Mode < 0.5)
                {
                    // 光束的下端慢慢左右擺（上端固定在水面）
                    positionWS.x += (1.0 - v.uv.y) * _Sway * sin(t * 0.31 + phase);
                }
                else if (_Mode > 3.5 && _Mode < 4.5)
                {
                    // 漂浮的光點：慢慢繞（週期 2–3 分鐘）；水槽裡的另外慢慢往上飄，到頂之後從底下重新淡入
                    float p = v.uv1.x;
                    float tank = v.uv1.z;
                    float fade = 1.0;
                    positionWS += float3(sin(t * 0.050 + p * 6.2832), 0.6 * sin(t * 0.037 + p * 11.0), cos(t * 0.043 + p * 17.0)) * _Sway;
                    if (tank > 0.5)
                    {
                        float band = max(v.uv1.w, 0.1);
                        float rise = frac(p * 7.31 + t * 0.03 / band);
                        positionWS.y += rise * band;
                        fade = smoothstep(0.0, 0.2, rise) * (1.0 - smoothstep(0.8, 1.0, rise));
                    }
                    else
                    {
                        // 展示廳的光點離鏡頭很近時淡掉（VR 裡貼在眼前的光點會不舒服）
                        fade = smoothstep(0.6, 1.5, distance(GetCameraPositionWS(), positionWS));
                    }
                    // 朝鏡頭的小方塊（VR 每隻眼睛各自朝自己的鏡頭）
                    float2 corner = v.uv * 2.0 - 1.0;
                    float3 right = UNITY_MATRIX_V[0].xyz;
                    float3 up = UNITY_MATRIX_V[1].xyz;
                    positionWS += (right * corner.x + up * corner.y) * v.uv1.y;
                    o.extra = float2(fade, tank);
                }
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = v.uv;
                o.phase = phase;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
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
                    // 地板、天花板（法線上下）用 xz 平面的圖樣；側牆（法線朝東西）用 zy 平面
                    float2 plane = abs(i.normalWS.y) > 0.5 ? i.positionWS.xz : i.positionWS.zy;
                    half caustic = CausticPattern(plane * _CausticScale, t);
                    half toward = smoothstep(0.0, 1.0, saturate(i.uv.y));
                    half side = sqrt(sin(PI * saturate(i.uv.x)));
                    color = _BaseColor.rgb * caustic * toward * toward * side;
                }
                else if (_Mode < 2.5)
                {
                    half caustic = CausticPattern(i.positionWS.xz * _CausticScale, t);
                    float path = WaterPathLength(GetCameraPositionWS(), i.positionWS, _WaterPlaneZ);
                    color = _BaseColor.rgb * (0.25 + 0.85 * caustic) * exp(-1.1 * _FogDensity * path);
                }
                else if (_Mode < 3.5)
                {
                    // cookie：和地上的水波光同一張圖、同樣的移動，但兩層取平均（比取比較暗的那一層柔、線粗一點，投到遠處才看得出水紋）；
                    // 亮紋以外留一個底（燈不會整片變暗）
                    float2 p = i.uv * _CausticScale;
                    half a = SAMPLE_TEXTURE2D(_CausticTex, sampler_CausticTex, p + float2(0.021, 0.013) * t).r;
                    half b = SAMPLE_TEXTURE2D(_CausticTex, sampler_CausticTex, p * 1.31 + float2(-0.017, 0.024) * t + 0.37).r;
                    half c = saturate(_CookieFloor + (1.0 - _CookieFloor) * saturate(0.5 * (a + b) * _CookieGain));
                    return half4(c, c, c, c);
                }
                else if (_Mode < 4.5)
                {
                    float2 corner = i.uv * 2.0 - 1.0;
                    half disc = saturate(1.0 - dot(corner, corner));
                    disc *= disc;
                    // 亮度慢慢變（週期約 20 秒），不閃
                    half twinkle = 1.0 - _Twinkle * (0.5 + 0.5 * sin(t * 0.31 + i.phase * 6.2832));
                    float path = i.extra.y > 0.5 ? WaterPathLength(GetCameraPositionWS(), i.positionWS, _WaterPlaneZ) : 0.0;
                    color = _BaseColor.rgb * i.color.rgb * (i.color.a * disc * twinkle * i.extra.x) * exp(-_FogDensity * path);
                }
                else
                {
                    // 光柱：正面看最亮、邊緣淡掉（像有體積）；上面亮、落到地上之前淡掉；亮度慢慢變
                    float3 n = normalize(i.normalWS);
                    float3 toCamera = normalize(GetCameraPositionWS() - i.positionWS);
                    half facing = abs(dot(n, toCamera));
                    half soft = facing * facing;
                    half along = saturate(i.uv.y);
                    half fall = smoothstep(0.0, 0.45, along) * (0.45 + 0.55 * along) * (1.0 - smoothstep(0.92, 1.0, along));
                    half breath = 1.0 - _Twinkle * (0.5 + 0.5 * sin(t * 0.23 + i.phase));
                    color = _BaseColor.rgb * soft * fall * breath;
                }
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
