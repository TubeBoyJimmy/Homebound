#ifndef HB_HILL_TRAIL_WIND_INCLUDED
#define HB_HILL_TRAIL_WIND_INCLUDED

// 山上的步道（Homebound/Hill Nature）共用的風：樹葉、芒草在頂點著色器裡慢慢擺。
// 這裡只放函式和全域變數；材質的屬性（_WindStrength 等）放在著色器自己的 UnityPerMaterial 裡（SRP Batcher 相容），
// 要先宣告那些屬性、include URP 的 Core.hlsl，再 include 這個檔。

// 風的時間（秒）：HillTrailWind 每幀設定一次（Shader.SetGlobalFloat）
float _HbHillTime;
// 上一幀的風的時間（秒）：只有移動向量（MotionVectors pass）用，算「上一幀這個頂點在哪裡」
float _HbHillTimePrev;

// 這個頂點在時間 t 被風吹動的位移（世界座標，公尺）。
// weight（頂點色的 a）：0 不動（樹幹、地面）、1 動得最多（樹冠外緣、芒草的穗）。
// phase（uv1.x）：每棵樹、每叢草不一樣，整片不會一起擺；flutter（uv1.y）：葉子細微晃動的比例。
// 擺動很慢（主要的週期 4–6 秒）、很小（樹冠幾公分、芒草的穗十公分左右），一陣一陣的風沿著風向慢慢掃過去；
// 沒有任何跳動或閃爍（之後要在 VR 頭盔裡看）。grass = true 時往下彎（草的長度大致不變）。
float3 HillWindOffset(float3 positionWS, float weight, float phase, float flutter, float t, float strength, float speed, float2 direction, float flutterAmount, bool grass)
{
    if (weight <= 0.0) return float3(0.0, 0.0, 0.0);
    float2 dir = normalize(direction + float2(1e-4, 0.0));
    // 陣風：沿著風向慢慢掃過去的起伏（週期約 25 秒），讓整片不會同時擺到最大
    float travel = dot(positionWS.xz, dir) * 0.08;
    float gust = 0.55 + 0.45 * sin(t * speed * 0.21 - travel + phase * 0.37);
    // 主要的擺動：兩個慢的正弦疊起來（不是單純的鐘擺），加上一點順風的傾斜
    float sway = 0.7 * sin(t * speed + phase - travel * 2.0) + 0.3 * sin(t * speed * 1.63 + phase * 1.7 + 1.3);
    float bend = strength * weight * gust * (sway + 0.45);
    float3 offset = float3(dir.x, 0.0, dir.y) * bend;
    // 和風向垂直的小擺動（樹冠會畫小小的橢圓，不是只前後晃）
    offset += float3(-dir.y, 0.0, dir.x) * (strength * 0.35 * weight * gust * sin(t * speed * 0.83 + phase * 2.3));
    // 葉子細微的晃動：每個頂點的相位不一樣，幅度很小（不到一兩公分）
    float f = flutter * flutterAmount * weight;
    offset += float3(sin(t * 2.1 + positionWS.x * 1.7 + positionWS.y * 1.1 + phase),
                     0.5 * sin(t * 2.6 + positionWS.z * 1.9 + phase * 1.3),
                     cos(t * 1.9 + positionWS.z * 1.3 + positionWS.x * 0.7 + phase)) * f;
    if (grass) offset.y -= length(offset.xz) * 0.4 * weight;
    return offset;
}

#endif
