#ifndef HB_TREE_WIND_INCLUDED
#define HB_TREE_WIND_INCLUDED

// 共用的樹（Homebound/Tree）的風：樹冠整體、大枝、次級枝和小枝、葉子，四層各自擺動，在頂點著色器裡算。
// 這裡只放函式和全域變數；材質的屬性（_WindStrength、_WindDirection）放在著色器自己的 UnityPerMaterial 裡（SRP Batcher 相容）。
// C# 那邊有一模一樣的算法（TreeWind.Offset）：測試用它算「這個頂點上一幀在哪裡」，和移動向量比。改這裡一定要一起改那邊。

// 風的時間（秒）：TreeWindClock 每幀設定一次（Shader.SetGlobalFloat）
float _HbTreeTime;
// 上一幀的風的時間（秒）：只有移動向量（MotionVectors pass）用，算「上一幀這個頂點在哪裡」
float _HbTreeTimePrev;

// 這個頂點在時間 t 被風吹動的位移（世界座標，公尺）。
// branch（uv1）：x 大枝的相位、y 大枝的彎曲比例（大枝的根部 0、末端最大）、z 次級枝的相位、w 次級枝（含小枝、葉子）的彎曲比例。
// tree（uv2）：x 整棵樹的相位、y 樹冠整體擺動的比例（分岔以下 0，越高越大）、z 葉子細微晃動的比例（只有葉叢卡片的外側）。
// 每一層的相位都從上一層繼承：小枝接在次級枝上的那一點、葉子接在小枝上的那一點，位移和母枝一模一樣，不會斷開。
// 很慢、很小（樹冠整體約 6 秒一次、大枝約 3.5 秒、次級枝約 2 秒；末梢最多十幾公分），一陣一陣的風沿著風向慢慢掃過去（約 20 秒）。
float3 HbTreeWindOffset(float3 positionWS, float4 branch, float4 tree, float t, float strength, float2 direction)
{
    float2 dir = normalize(direction + float2(1e-4, 0.0));
    float3 along = float3(dir.x, 0.0, dir.y);
    float3 side = float3(-dir.y, 0.0, dir.x);
    float3 up = float3(0.0, 1.0, 0.0);
    float treePhase = tree.x;
    // 陣風：沿著風向慢慢掃過去的起伏
    float travel = dot(positionWS.xz, dir) * 0.05;
    float gust = 0.55 + 0.45 * sin(t * 0.29 - travel + treePhase * 0.15);
    // 樹冠整體
    float s0 = 0.75 * sin(t * 1.0 + treePhase) + 0.25 * sin(t * 1.63 + treePhase * 1.7 + 1.1);
    float3 o = (along * (0.35 + 0.65 * s0) + side * (0.3 * sin(t * 0.77 + treePhase * 2.3))) * (0.07 * tree.y);
    // 大枝
    float s1 = 0.7 * sin(t * 1.8 + branch.x) + 0.3 * sin(t * 2.9 + branch.x * 1.37 + 0.4);
    o += (along * 0.55 + up * 0.45 + side * 0.2) * (0.06 * branch.y * s1);
    // 次級枝、小枝、葉叢
    float s2 = 0.65 * sin(t * 3.1 + branch.z) + 0.35 * sin(t * 4.7 + branch.z * 1.21 + 2.0);
    o += (along * 0.4 + up * 0.5 + side * 0.35) * (0.05 * branch.w * s2);
    // 葉子細微的晃動：每個頂點的相位不一樣，幅度一公分左右
    float ph = dot(positionWS, float3(3.1, 2.3, 2.7)) + branch.z;
    o += float3(sin(t * 7.3 + ph), 0.6 * sin(t * 8.9 + ph * 1.3), cos(t * 6.7 + ph * 0.7)) * (0.012 * tree.z);
    return o * (strength * gust);
}

#endif
