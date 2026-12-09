#ifndef HB_BEACH_COMMON_INCLUDED
#define HB_BEACH_COMMON_INCLUDED

// 海邊的著色器（Homebound/Beach Sky、Homebound/Beach Sea）共用的東西：時間、太陽、天空的顏色、海浪的式子。
// 全域變數由 BeachLighting（建地點時一次）和 BeachWaves（每幀的時間）設定；每個著色器自己的材質屬性放在各自的 UnityPerMaterial 裡（SRP Batcher 相容）。
// 要先 include URP 的 Core.hlsl。顏色都是線性的值。

// 海浪的時間（秒）：BeachWaves 每幀設定；上一幀的時間只有移動向量用（算「上一幀這個頂點在哪裡」）
float _HbBeachTime;
float _HbBeachTimePrev;

float4 _HbBeachSunDir;        // xyz：往太陽圓盤中心的方向；w：圓盤的角半徑（弧度）
float4 _HbBeachSunDisc;       // rgb：圓盤的亮度（HDR）
float4 _HbBeachSunLight;      // rgb：陽光的顏色 × 強度（照在海面、泡沫上的光）
float4 _HbBeachZenith;
float4 _HbBeachUpper;
float4 _HbBeachHorizonAway;
float4 _HbBeachHorizonSun;
float4 _HbBeachGlow;          // rgb：太陽周圍的光暈
float4 _HbBeachCloudLit;
float4 _HbBeachCloudShade;    // a：雲量（0–1）
float4 _HbBeachAmbient;       // rgb：朝上的環境光（海面、泡沫用）
float4 _HbBeachSeaDeep;       // rgb：深的海水本身的顏色
float4 _HbBeachSeaShallow;    // rgb：淺的地方、浪頭透光的顏色
float4 _HbBeachFoam;          // rgb：泡沫；a：海面反光帶的強度
float4 _HbBeachWave;          // x：湧浪的週期（秒）、y：波長（公尺）、z：外海的振幅、w：碎浪的位置（離水邊幾公尺）
float4 _HbBeachSwash;         // x：水邊上下的振幅（公尺）、y：海面的高度（世界 y）

static const float HB_TAU = 6.28318530718;

// ---- 雜訊（天空的雲、海面的白浪的破碎） ----

float BeachHash(float2 p)
{
    p = frac(p * float2(443.897, 441.423));
    p += dot(p, p.yx + 19.19);
    return frac((p.x + p.y) * p.x);
}

float BeachNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = BeachHash(i);
    float b = BeachHash(i + float2(1.0, 0.0));
    float c = BeachHash(i + float2(0.0, 1.0));
    float d = BeachHash(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float BeachFbm(float2 p, int octaves)
{
    float sum = 0.0, amp = 0.5, total = 0.0;
    for (int i = 0; i < octaves; i++)
    {
        sum += BeachNoise(p) * amp;
        total += amp;
        p = p * 2.03 + float2(17.3, -9.1);
        amp *= 0.5;
    }
    return sum / total;
}

// ---- 天空 ----

// 天空的漸層和太陽周圍的光暈（不含圓盤、雲）：頭頂的藍 → 仰角 20–30 度的淡藍 → 地平線（太陽那一側金橘、反方向淡粉紫）。
float3 BeachSkyGradient(float3 dir)
{
    float3 S = _HbBeachSunDir.xyz;
    float y = dir.y;
    float2 dh = dir.xz;
    float lh = length(dh);
    dh = lh > 1e-5 ? dh / lh : float2(0.0, 1.0);
    float2 sh = normalize(S.xz);
    float toward = dot(dh, sh) * 0.5 + 0.5;
    float sunward = toward * toward;
    float3 horizon = lerp(_HbBeachHorizonAway.rgb, _HbBeachHorizonSun.rgb, sunward * sunward);
    float h = saturate(y);
    // 暖色的帶子在太陽那一側比較高（地平線上 30 度左右還帶著金色），反方向比較低
    float warmHeight = lerp(0.20, 0.62, sunward);
    float3 col = lerp(horizon, _HbBeachUpper.rgb, pow(smoothstep(0.0, warmHeight, h), 0.85));
    col = lerp(col, _HbBeachZenith.rgb, smoothstep(0.38, 1.0, h));
    // 貼著地平線的亮帶（大氣最厚的地方，太陽那一側最亮）
    col += _HbBeachHorizonSun.rgb * (0.30 * sunward * sunward + 0.05) * exp(-max(y, 0.0) * 22.0);
    // 太陽周圍的光暈
    float c = saturate(dot(dir, S));
    col += _HbBeachGlow.rgb * (0.10 * pow(c, 6.0) + 0.32 * pow(c, 60.0) + 1.1 * pow(c, 900.0));
    return col;
}

// 雲：薄的層雲（往地平線越來越扁），回傳濃度 0–1。太陽周圍 3 度留空（太陽沉進海裡的那一段一定看得到）。
float BeachCloudDensity(float3 dir)
{
    if (dir.y <= 0.003) return 0.0;
    float2 p = dir.xz / (dir.y + 0.06);
    float2 q = float2(p.x * 0.42 + p.y * 0.10, p.y * 1.35 - p.x * 0.05) * 0.9 + float2(5.3, 11.7);
    float n = BeachFbm(q, 5);
    float detail = BeachFbm(q * 3.1 + float2(2.1, -4.7), 3);
    n = n * 0.82 + detail * 0.18;
    float cover = _HbBeachCloudShade.a;
    float d = saturate((n - (1.0 - cover)) / 0.30);
    float fade = smoothstep(0.004, 0.05, dir.y) * (1.0 - smoothstep(0.30, 0.65, dir.y));
    float sunClear = smoothstep(0.9986, 0.9958, dot(dir, _HbBeachSunDir.xyz));
    return d * fade * sunClear;
}

// 加上雲以後的天空（不含太陽的圓盤）。
float3 BeachSkyWithClouds(float3 dir)
{
    float3 col = BeachSkyGradient(dir);
    float d = BeachCloudDensity(dir);
    if (d > 0.0)
    {
        float c = saturate(dot(dir, _HbBeachSunDir.xyz));
        float near = pow(c, 8.0);
        float thin = 1.0 - smoothstep(0.0, 0.7, d);
        // 背光（靠近太陽）：薄的邊緣金白發亮、厚的地方是灰紫的剪影；離太陽遠：底下被照成橘粉
        float3 lit = lerp(_HbBeachCloudLit.rgb, _HbBeachGlow.rgb * 1.5, near);
        float litAmount = saturate(thin * (0.35 + 0.65 * near) + (1.0 - near) * 0.5);
        float3 cloud = lerp(_HbBeachCloudShade.rgb, lit, litAmount);
        col = lerp(col, cloud, saturate(d * 1.3) * 0.92);
    }
    return col;
}

// 遠方的海（海平線附近）：大部分是地平線的天空的倒影，帶一點海水的顏色；太陽下面有一條金色的反光。
float3 BeachFarSea(float3 dir)
{
    float3 h = normalize(float3(dir.x, 0.0, dir.z) + 1e-5);
    float3 sky = BeachSkyGradient(h);
    float3 col = lerp(_HbBeachSeaDeep.rgb * (_HbBeachAmbient.rgb + 0.2), sky * 0.92, 0.80);
    float2 sh = normalize(_HbBeachSunDir.xz);
    float along = dot(h.xz, sh);
    float across = h.x * sh.y - h.z * sh.x;
    float streak = exp(-across * across / 0.0004) * step(0.0, along);
    col += _HbBeachSunLight.rgb * streak * 1.6 * _HbBeachFoam.a;
    return col;
}

// ---- 海浪 ----

// 海面在離岸距離 s（公尺，正的往海、負的往陸地）、時間 t 的高度（相對靜水面）。
// 外海是平順的湧浪；到碎浪點附近變高變尖，碎開之後變成前面陡、後面緩的白浪（往岸邊推），到了水邊就是沿著沙灘上下的溯上。
// 振幅另外乘 ampFactor（遠的海是 0：平的，只靠法線貼圖）。
float BeachSeaHeight(float s, float ampFactor, float t)
{
    float period = _HbBeachWave.x, wavelength = _HbBeachWave.y, amp = _HbBeachWave.z, breakS = _HbBeachWave.w;
    float phase = HB_TAU * (s / wavelength + t / period);
    // 外海：平順的湧浪（加一點二次諧波，浪頭稍尖）
    float swell = sin(phase) + 0.18 * sin(2.0 * phase - 1.1);
    // 碎浪之後：前面陡（往岸邊）、後面緩的白浪
    float u = frac(phase / HB_TAU);
    float bore = u < 0.16 ? lerp(-1.0, 1.0, smoothstep(0.0, 0.16, u)) : lerp(1.0, -1.0, smoothstep(0.16, 1.0, u));
    float surf = 1.0 - smoothstep(breakS - 2.0, breakS + 6.0, s); // 1：碎浪帶裡
    float shape = lerp(swell, bore * 0.85, surf);
    // 振幅：外海 amp，碎浪點前變大，碎開之後慢慢變小，水邊是溯上的振幅
    float grow = 1.0 + 0.5 * smoothstep(breakS + 30.0, breakS + 2.0, s);
    float decay = lerp(_HbBeachSwash.x / max(amp, 1e-4), 1.0, smoothstep(-1.0, breakS, s));
    float a = amp * lerp(grow, decay, surf);
    return a * shape * ampFactor;
}

// 白浪的泡沫：碎浪帶裡每一道白浪的前緣和後面拖著的一片（0–1，還沒乘破碎的雜訊）。
float BeachBoreFoam(float s, float t)
{
    float period = _HbBeachWave.x, wavelength = _HbBeachWave.y, breakS = _HbBeachWave.w;
    float phase = HB_TAU * (s / wavelength + t / period);
    float u = frac(phase / HB_TAU);
    // 白浪的前緣最白，後面拖著一片慢慢散掉的泡沫
    float trail = exp(-u * 4.0) * smoothstep(0.0, 0.05, u) + exp(-(1.0 - u) * 40.0) * 0.5;
    float zone = smoothstep(breakS + 4.0, breakS - 1.0, s) * smoothstep(-2.5, -0.3, s);
    return trail * zone;
}

#endif
