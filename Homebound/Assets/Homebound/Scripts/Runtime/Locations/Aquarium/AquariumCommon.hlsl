#ifndef HB_AQUARIUM_COMMON_INCLUDED
#define HB_AQUARIUM_COMMON_INCLUDED

// 水族館的著色器（Homebound/Aquarium *）共用的函式：時間、水的顏色、水裡的霧、水波光影。
// 這裡只放函式和全域變數；每個著色器自己的材質屬性放在各自的 UnityPerMaterial 裡（SRP Batcher 相容）。
// 要先 include URP 的 Core.hlsl。

// 游動的時間（秒）：AquariumSwimmer 每幀設定一次（Shader.SetGlobalFloat），所有魚、水母、光影都用它
float _HbAquaTime;
// 上一幀的游動時間（秒）：只有移動向量（MotionVectors pass、透明物的移動向量）用，算「上一幀這個頂點在哪裡」
float _HbAquaTimePrev;

TEXTURE2D(_CausticTex);
SAMPLER(sampler_CausticTex);

// 水波光影：同一張可以無縫重複的圖，用兩種大小、往兩個方向慢慢移動，取比較暗的那一個（兩層亮紋交錯，一直變形）
half CausticPattern(float2 p, float t)
{
    half a = SAMPLE_TEXTURE2D(_CausticTex, sampler_CausticTex, p + float2(0.021, 0.013) * t).r;
    half b = SAMPLE_TEXTURE2D(_CausticTex, sampler_CausticTex, p * 1.31 + float2(-0.017, 0.024) * t + 0.37).r;
    return min(a, b);
}

// 視線在水裡走了多遠（公尺）：水從 z = planeZ（壓克力的水那一側）開始往 +Z，鏡頭在水外面
float WaterPathLength(float3 cameraWS, float3 positionWS, float planeZ)
{
    float3 d = positionWS - cameraWS;
    float behind = positionWS.z - planeZ;
    if (behind <= 0.0) return 0.0;
    float len = length(d);
    if (cameraWS.z >= planeZ) return len;
    return len * saturate(behind / max(d.z, 1e-4));
}

// 水的顏色：越深越暗藍，靠近水面是淺青色（水槽深處的藍色漸層）
half3 WaterColorAt(float y, float floorY, float surfaceY, half3 deep, half3 shallow)
{
    half k = saturate((y - floorY) / max(surfaceY - floorY, 1e-3));
    return lerp(deep, shallow, k * k);
}

// 繞著 axis（單位向量）、通過 pivot 轉 angle 弧度
float3 RotateAround(float3 p, float3 pivot, float3 axis, float angle)
{
    float s, c;
    sincos(angle, s, c);
    float3 v = p - pivot;
    return pivot + v * c + cross(axis, v) * s + axis * dot(axis, v) * (1.0 - c);
}

#endif
