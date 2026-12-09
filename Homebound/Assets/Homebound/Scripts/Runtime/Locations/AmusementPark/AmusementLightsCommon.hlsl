// 遊樂園的燈點（Homebound/Amusement Lights）的共用算式：Forward 和移動向量的 pass 都用這裡，兩邊才會一樣。
// 每一盞燈是一片朝鏡頭的小方塊（四個頂點的位置都是燈的中心，用 uv 決定是哪個角）；
// 或是平放在地上的一圈光暈（路燈照在地上的那一圈：從觀覽車上往下看，園區的步道才看得出來）。
#ifndef HB_AMUSEMENT_LIGHTS_COMMON
#define HB_AMUSEMENT_LIGHTS_COMMON

struct LightAttributes
{
    float3 positionOS : POSITION;   // 燈的中心（四個頂點一樣）
    half4 color : COLOR;            // 燈的顏色（線性）
    float2 uv : TEXCOORD0;          // 方塊的角（0–1）
    float4 uv1 : TEXCOORD1;         // x 開燈的門檻（0 = 一直亮著）、y 半徑（公尺）、z 相位（0–1）、w 亮度起伏的幅度（0 = 不起伏）
    float2 uv2 : TEXCOORD2;         // x 亮度、y 1 = 平放在地上的光暈（不朝鏡頭、不放大）
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// 畫出來的半徑至少 _MinPixels 個像素；畫大了就照面積調暗（總亮度不變）：遠處的小燈是一顆柔和的小點，鏡頭動的時候不會一閃一閃。
void HbLightSize(float3 centerWS, float radius, out float drawRadius, out float energy)
{
    float dist = distance(centerWS, GetCameraPositionWS());
    float pixelWorld = 2.0 * dist / (max(abs(UNITY_MATRIX_P[1][1]), 1e-4) * max(_ScreenParams.y, 1.0));
    drawRadius = max(radius, _MinPixels * pixelWorld);
    energy = (radius * radius) / max(drawRadius * drawRadius, 1e-8);
}

// 朝鏡頭的方塊的角（VR 每隻眼睛各自朝自己的鏡頭）
float3 HbBillboardOffset(float2 uv, float drawRadius)
{
    float2 c = uv * 2.0 - 1.0;
    return (UNITY_MATRIX_V[0].xyz * c.x + UNITY_MATRIX_V[1].xyz * c.y) * drawRadius;
}

// 這一盞的角的位置（世界座標）：朝鏡頭的小圓點，或平放在地上的光暈（物件的 xz 平面）。
// energy 是亮度的調整：小圓點照面積調；光暈從很斜的角度看（站在地上看遠處）會變成細細一條、鏡頭一動就一閃一閃，斜到一定程度就淡掉。
float3 HbLightCorner(float2 uv, float4 uv1, float2 uv2, float3 centerWS, out float energy)
{
    if (uv2.y > 0.5)
    {
        float3 toLight = centerWS - GetCameraPositionWS();
        energy = smoothstep(0.02, 0.08, abs(toLight.y) / max(length(toLight), 1e-4));
        float2 c = uv * 2.0 - 1.0;
        return centerWS + TransformObjectToWorldDir(float3(c.x, 0.0, c.y), false) * uv1.y;
    }
    float drawRadius;
    HbLightSize(centerWS, uv1.y, drawRadius, energy);
    return centerWS + HbBillboardOffset(uv, drawRadius);
}

// 這盞燈亮了多少：開燈的比例跨過它的門檻之後，再增加 _FadeWidth 才全亮（慢慢亮起來，不會一閃）
half HbLightOn(float threshold)
{
    return threshold <= 0.0 ? 1.0 : smoothstep(threshold, threshold + _FadeWidth, _Coverage);
}

// 亮度慢慢起伏（週期 _WavePeriod 秒，很慢、不閃）
half HbLightWave(float phase, float amplitude)
{
    return 1.0 - amplitude * (0.5 + 0.5 * sin((_LightTime / max(_WavePeriod, 1.0) + phase) * 6.2831853));
}

// 柔和的圓點：中間最亮、往外淡掉
half HbLightDisc(float2 uv)
{
    float2 c = uv * 2.0 - 1.0;
    half d = saturate(1.0 - dot(c, c));
    return d * d;
}

#endif
