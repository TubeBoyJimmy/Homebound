// 水族館的魚（Homebound/Aquarium Fish）：游動、擺尾、擺鰭都在頂點著色器裡算，CPU 每幀只設定時間和魚群的中心。
// _Mode：0 鯊魚（尾巴左右擺）、1 魚群（整群合成一個網格，每條魚繞著魚群的中心游）、2 魟魚（胸鰭上下波動）、3 海龜（前鰭划水）。
// 光照是自己算的（水裡從上面來的光、越深越暗、背上的水波光、魚身的反光），再依視線在水裡走的距離混進水的顏色（水的霧）；
// 不用即時燈、不投影子。支援 VR 的單通道實例化（立體的巨集）。
// MotionVectors pass（render-lab，2026-12-10）：時間累積的抗鋸齒、放大（URP 的 TAA、STP、DLSS、FSR2）要知道每個像素上一幀在哪裡。
// 游動全在頂點著色器裡，物件本身（魚群）不動，所以要自己用「上一幀的時間」（_HbAquaTimePrev）和魚群上一幀的中心、形狀再算一次上一幀的位置；
// 大的動物另外乘上一幀的物件矩陣（UNITY_PREV_MATRIX_M）。只有打開時間累積的方法時 URP 才畫這個 pass，平常（MSAA）完全不受影響。
// 材質的 MotionVectors pass 是打開的（預設）：URP 每幀都畫它（物件沒有動也畫，因為魚在頂點著色器裡動）。
Shader "Homebound/Aquarium Fish"
{
    Properties
    {
        _BaseColor ("顏色", Color) = (1, 1, 1, 1)
        _Mode ("動法：0 鯊魚、1 魚群、2 魟魚、3 海龜", Float) = 1
        _Phase ("相位（弧度）", Float) = 0
        _SwimFrequency ("擺動的角速度（弧度／秒）", Float) = 7
        _SwimAmplitude ("擺動的幅度（公尺）", Float) = 0.025
        _SwimWave ("身體上的波（弧度）", Float) = 5
        _HalfSpan ("魟魚：半個體盤寬（公尺）", Float) = 0.5
        _FlipperStroke ("海龜：前鰭划水的角度（弧度）", Float) = 0.6
        _SchoolCenter ("魚群的中心", Vector) = (0, 2.4, 13, 0)
        _SchoolShape ("魚群的形狀（東西倍數、南北倍數、上下倍數、轉角）", Vector) = (1, 1, 1, 0)
        _Specular ("反光", Float) = 0.4
        _SpecularPower ("反光的銳利度", Float) = 24
        _Rim ("邊緣透出的水色", Float) = 0.35
        _CausticStrength ("背上的水波光", Float) = 0.6
        _CausticScale ("水波光的密度（每公尺幾張）", Float) = 0.45
        [NoScaleOffset] _CausticTex ("水波光影（灰階）", 2D) = "black" {}
        _LightDir ("水裡的光的方向（往光源）", Vector) = (0.2, 1, -0.25, 0)
        _LightColor ("水裡的光", Color) = (0.85, 0.95, 1, 1)
        _AmbientColor ("環境光", Color) = (0.10, 0.22, 0.30, 1)
        _DeepColor ("深處的水色", Color) = (0.02, 0.09, 0.20, 1)
        _ShallowColor ("水面附近的水色", Color) = (0.14, 0.42, 0.56, 1)
        _WaterPlaneZ ("水從哪裡開始（壓克力的水那一側，z）", Float) = 9.75
        _WaterFloorY ("沙地的高度", Float) = 0.3
        _WaterSurfaceY ("水面的高度", Float) = 4.6
        _FogDensity ("水的濁度（每公尺）", Float) = 0.2
        _DeepLight ("最深處的亮度（水面是 1）", Float) = 0.35
        // 移動向量用：魚群上一幀的中心、形狀（AquariumSwimmer 每幀設定）
        [HideInInspector] _SchoolCenterPrev ("魚群上一幀的中心", Vector) = (0, 2.4, 13, 0)
        [HideInInspector] _SchoolShapePrev ("魚群上一幀的形狀", Vector) = (1, 1, 1, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Mode;
            float _Phase;
            float _SwimFrequency;
            float _SwimAmplitude;
            float _SwimWave;
            float _HalfSpan;
            float _FlipperStroke;
            float4 _SchoolCenter;
            float4 _SchoolShape;
            half _Specular;
            half _SpecularPower;
            half _Rim;
            half _CausticStrength;
            float _CausticScale;
            float4 _LightDir;
            half4 _LightColor;
            half4 _AmbientColor;
            half4 _DeepColor;
            half4 _ShallowColor;
            float _WaterPlaneZ;
            float _WaterFloorY;
            float _WaterSurfaceY;
            float _FogDensity;
            half _DeepLight;
            float4 _SchoolCenterPrev;
            float4 _SchoolShapePrev;
        CBUFFER_END

        #include "AquariumCommon.hlsl"

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float2 uv0 : TEXCOORD0;  // x：沿著身體（0 尾巴、1 頭）
            float4 uv1 : TEXCOORD1;  // 魚群：x 繞圈的半徑、y 起始角度、z 上下的位置、w 游速（負的是反方向繞）
            float4 uv2 : TEXCOORD2;  // 海龜：x 部位（0 身體、1 左前鰭、2 右前鰭、3 左後鰭、4 右後鰭、5 頭）、yzw 關節的位置；魚群：xyz 這一群自己的中心（加在 _SchoolCenter 上）
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // 算這個頂點在時間 t 的位置和法線（世界座標）：schoolCenter、schoolShape 是那時候魚群的中心、形狀，objectToWorld 是那時候的物件矩陣。
        // 法線一律用現在的物件矩陣（只有這一幀的上色用得到；上一幀的只要位置）。
        void AnimateFishAt(Attributes v, float t, float4 schoolCenter, float4 schoolShape, float4x4 objectToWorld, out float3 positionWS, out float3 normalWS)
        {
            positionWS = float3(0.0, 0.0, 0.0);
            normalWS = float3(0.0, 1.0, 0.0);
            float3 p = v.positionOS;
            float3 n = v.normalOS;
            float along = v.uv0.x;
            float tail = 1.0 - along;

            if (_Mode > 0.5 && _Mode < 1.5)
            {
                // 魚群：每條魚繞著魚群的中心游（半徑、上下的位置、速度每條不一樣），整群的大小和轉角由 C# 每幀給
                float radius = v.uv1.x;
                float a0 = v.uv1.y;
                float height = v.uv1.z;
                float speed = abs(v.uv1.w);
                float dir = v.uv1.w < 0.0 ? -1.0 : 1.0;
                float angle = a0 + dir * speed / max(radius, 0.2) * t;
                float breathe = radius * (1.0 + 0.10 * sin(t * 0.37 + a0 * 3.1));
                float s, c;
                sincos(angle, s, c);
                float waveArg = angle * 2.0 + a0 * 5.0 + t * 0.2;
                float3 offset = float3(c * breathe * schoolShape.x, height * schoolShape.z + 0.12 * sin(waveArg), s * breathe * schoolShape.y);
                float3 tangent = float3(-s * breathe * schoolShape.x, 0.24 * cos(waveArg), c * breathe * schoolShape.y) * dir;
                float sw, cw;
                sincos(schoolShape.w, sw, cw);
                offset.xz = float2(cw * offset.x - sw * offset.z, sw * offset.x + cw * offset.z);
                tangent.xz = float2(cw * tangent.x - sw * tangent.z, sw * tangent.x + cw * tangent.z);
                float3 forward = normalize(tangent);
                float3 right = normalize(cross(float3(0.0, 1.0, 0.0), forward));
                float3 up = cross(forward, right);
                // 擺尾：越靠近尾巴擺得越大，每條魚的節奏不一樣
                float rate = _SwimFrequency * (0.8 + 0.4 * frac(a0 * 7.13));
                p.x += sin(t * rate + a0 * 11.0 - along * _SwimWave) * _SwimAmplitude * tail * tail;
                // uv2.xyz：這條魚那一群自己的中心（小魚缸的小魚：四群合成一個網格，各自繞著自己的魚缸；大水槽的魚群是 0）
                positionWS = schoolCenter.xyz + v.uv2.xyz + offset + right * p.x + up * p.y + forward * p.z;
                normalWS = normalize(right * n.x + up * n.y + forward * n.z);
                return;
            }

            float w = t * _SwimFrequency + _Phase;
            if (_Mode < 0.5)
            {
                // 鯊魚：尾巴左右擺（越後面越大），頭稍微往反方向
                p.x += sin(w - along * _SwimWave) * _SwimAmplitude * (tail * tail - 0.12 * along * along);
            }
            else if (_Mode < 2.5)
            {
                // 魟魚：胸鰭像波浪一樣上下（從前往後傳），尾巴輕輕擺
                float span = max(_HalfSpan, 1e-3);
                float wing = saturate(abs(p.x) / span);
                float lift = sin(w - p.z * _SwimWave);
                p.y += _SwimAmplitude * pow(wing, 1.6) * lift;
                float slope = _SwimAmplitude * 1.6 * pow(max(wing, 1e-3), 0.6) / span * lift * (p.x < 0.0 ? -1.0 : 1.0);
                n = normalize(n + float3(-slope, 0.0, 0.0) * n.y);
                p.x += 0.05 * sin(w * 0.5 - p.z * 2.0) * saturate(-p.z - 0.3);
            }
            else
            {
                // 海龜：前鰭上下划水（同時往後撥），後鰭小幅擺動，頭輕輕點
                float part = v.uv2.x;
                float3 pivot = v.uv2.yzw;
                if (part > 0.5 && part < 2.5)
                {
                    float side = part < 1.5 ? -1.0 : 1.0;
                    float stroke = _FlipperStroke * sin(w);
                    float sweep = _FlipperStroke * 0.45 * sin(w - 1.4);
                    p = RotateAround(p, pivot, float3(0.0, 0.0, 1.0), side * stroke);
                    n = RotateAround(n, float3(0.0, 0.0, 0.0), float3(0.0, 0.0, 1.0), side * stroke);
                    p = RotateAround(p, pivot, float3(0.0, 1.0, 0.0), side * sweep);
                    n = RotateAround(n, float3(0.0, 0.0, 0.0), float3(0.0, 1.0, 0.0), side * sweep);
                }
                else if (part > 2.5 && part < 4.5)
                {
                    float side = part < 3.5 ? -1.0 : 1.0;
                    float paddle = 0.30 * sin(w + 1.0);
                    p = RotateAround(p, pivot, float3(0.0, 1.0, 0.0), side * paddle);
                    n = RotateAround(n, float3(0.0, 0.0, 0.0), float3(0.0, 1.0, 0.0), side * paddle);
                }
                else if (part > 4.5)
                {
                    float nod = 0.10 * sin(w * 0.5);
                    p = RotateAround(p, pivot, float3(1.0, 0.0, 0.0), nod);
                    n = RotateAround(n, float3(0.0, 0.0, 0.0), float3(1.0, 0.0, 0.0), nod);
                }
            }
            positionWS = mul(objectToWorld, float4(p, 1.0)).xyz;
            normalWS = TransformObjectToWorldNormal(n);
        }

        // 算這個頂點在這一幀的位置和法線（世界座標）
        void AnimateFish(Attributes v, out float3 positionWS, out float3 normalWS)
        {
            AnimateFishAt(v, _HbAquaTime, _SchoolCenter, _SchoolShape, GetObjectToWorldMatrix(), positionWS, normalWS);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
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
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS, normalWS;
                AnimateFish(v, positionWS, normalWS);
                o.positionWS = positionWS;
                o.normalWS = normalWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.color = v.color;
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                n = IS_FRONT_VFACE(face, n, -n);
                float3 cameraWS = GetCameraPositionWS();
                float3 v = normalize(cameraWS - i.positionWS);
                float3 l = normalize(_LightDir.xyz);
                float depth01 = saturate((i.positionWS.y - _WaterFloorY) / max(_WaterSurfaceY - _WaterFloorY, 1e-3));
                half lightLevel = lerp(_DeepLight, 1.0, depth01);
                half3 water = WaterColorAt(i.positionWS.y, _WaterFloorY, _WaterSurfaceY, _DeepColor.rgb, _ShallowColor.rgb);
                half3 albedo = i.color.rgb * _BaseColor.rgb;

                half ndl = saturate(dot(n, l) * 0.6 + 0.4);
                half3 color = albedo * (_LightColor.rgb * ndl * lightLevel + _AmbientColor.rgb);
                float3 h = normalize(l + v);
                color += _LightColor.rgb * pow(saturate(dot(n, h)), _SpecularPower) * _Specular * lightLevel;
                half caustic = CausticPattern(i.positionWS.xz * _CausticScale, _HbAquaTime);
                color += _LightColor.rgb * albedo * caustic * saturate(n.y) * _CausticStrength * lightLevel;
                color += water * pow(1.0 - saturate(dot(n, v)), 3.0) * _Rim;

                float path = WaterPathLength(cameraWS, i.positionWS, _WaterPlaneZ);
                half fog = 1.0 - exp(-_FogDensity * path);
                color = lerp(color, water, fog);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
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
                float3 positionWS, normalWS;
                AnimateFish(v, positionWS, normalWS);
                o.positionCS = TransformWorldToHClip(positionWS);
                return o;
            }

            half DepthFrag(DepthVaryings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        // 移動向量（照 URP 17.6 的 ObjectMotionVectors.hlsl）：這一幀、上一幀的位置都用沒有抖動的矩陣算，差就是移動向量；
        // 畫的位置（SV_POSITION）用有抖動的矩陣，和這一幀的深度對齊。放在最後面：前面幾個 pass 的序號不變。
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            Cull Off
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
                float3 positionWS, normalWS, previousWS, previousNormalWS;
                AnimateFish(v, positionWS, normalWS);
                AnimateFishAt(v, _HbAquaTimePrev, _SchoolCenterPrev, _SchoolShapePrev, UNITY_PREV_MATRIX_M, previousWS, previousNormalWS);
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
