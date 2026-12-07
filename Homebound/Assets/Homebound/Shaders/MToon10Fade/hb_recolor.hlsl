#ifndef HB_RECOLOR_INCLUDED
#define HB_RECOLOR_INCLUDED

// 《Homebound》加的：換色（2026-12-07，背景乘客用同一套衣服、同一頂頭髮變出不同的顏色）。
// - _HbRecolor = (色相位移 0–1 圈, 飽和度倍率, 明度倍率, 套用的程度 0–1)。程度是 0 時原樣回傳（和原本的 MToon10 一模一樣）。
// - _HbColorize = (指定的色相 0–1, 指定的飽和度, 沒用到, 指定的程度 0–1)：原本幾乎沒有顏色的東西（黑髮、灰色的布）
//   位移色相沒有用，要直接指定色相和飽和度（例如黑髮變棕髮）。程度大於 0 時色相直接換成指定的，飽和度照程度混合；明度仍然用倍率。
// - 作用在亮部色（_MainTex × _Color）和陰影色（_ShadeTex × _ShadeColor），兩個用同一組數字，明暗的關係不變。
//   描邊、發光、邊緣光不換。
// - 貼圖本身有顏色（_Color 都是白的），單純乘一個顏色只能變暗；改色相要在這裡轉成 HSV 再轉回來。
// - 每個材質一組數字（放在 UnityPerMaterial），不用 MaterialPropertyBlock，SRP Batcher 照樣合批。

#include "./vrmc_materials_mtoon_input.hlsl"

inline half3 HbRgbToHsv(half3 c)
{
    const half4 K = half4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
    const half4 p = lerp(half4(c.bg, K.wz), half4(c.gb, K.xy), step(c.b, c.g));
    const half4 q = lerp(half4(p.xyw, c.r), half4(c.r, p.yzx), step(p.x, c.r));
    const half d = q.x - min(q.w, q.y);
    const half e = 1.0e-4;
    return half3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
}

inline half3 HbHsvToRgb(half3 c)
{
    const half4 K = half4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
    const half3 p = abs(frac(c.xxx + K.xyz) * 6.0 - K.www);
    return c.z * lerp(K.xxx, saturate(p - K.xxx), c.y);
}

inline half3 HbRecolor(half3 rgb)
{
    if (_HbRecolor.w <= 0.0)
    {
        return rgb;
    }
    half3 hsv = HbRgbToHsv(rgb);
    hsv.x = frac(hsv.x + _HbRecolor.x);
    hsv.y = saturate(hsv.y * _HbRecolor.y);
    hsv.z = hsv.z * _HbRecolor.z;
    if (_HbColorize.w > 0.0)
    {
        hsv.x = _HbColorize.x;
        hsv.y = lerp(hsv.y, _HbColorize.y, _HbColorize.w);
    }
    return lerp(rgb, HbHsvToRgb(hsv), _HbRecolor.w);
}

#endif
