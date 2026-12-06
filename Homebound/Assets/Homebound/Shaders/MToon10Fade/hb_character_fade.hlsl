#ifndef HB_CHARACTER_FADE_INCLUDED
#define HB_CHARACTER_FADE_INCLUDED

// 《Homebound》加的：角色「虛化」（淡出），2026-12-06。
// - _HbFade = 0：照常畫（和原本的 MToon10 一模一樣，只多一個判斷）；1：整個不畫。
// - 網點式（screen-door）：每個像素只有「畫」或「不畫」，不是半透明。門檻只看螢幕上的像素位置（4×4 Bayer 網點），
//   所以同一個像素上，她身上每一層（裙子、裙子裡面、身體）的決定都一樣：裙子不畫的像素，裡面那一層也不畫，
//   淡出到一半時也不會「透視」到衣服裡面。半透明（alpha）做不到這一點。
// - 每一個步驟（一般上色、描邊、深度、深度法線、陰影）都要呼叫，否則深度和顏色對不上。
// - 在片段程式最前面呼叫：被丟掉的像素不做後面的計算。

#include "./vrmc_materials_mtoon_input.hlsl"

// 4×4 Bayer 網點（0–15）：淡出 1/16、2/16…時，不畫的像素盡量平均分散。
static const float HB_BAYER4[16] =
{
     0.0,  8.0,  2.0, 10.0,
    12.0,  4.0, 14.0,  6.0,
     3.0, 11.0,  1.0,  9.0,
    15.0,  7.0, 13.0,  5.0
};

// svPosition：片段程式拿到的 SV_POSITION（xy 是這個像素在畫面上的位置）。
inline void HbFadeClip(float4 svPosition)
{
    if (_HbFade <= 0.0)
    {
        return;
    }
    const uint2 cell = (uint2)svPosition.xy & 3u;
    const float threshold = (HB_BAYER4[cell.y * 4u + cell.x] + 0.5) / 16.0;
    clip(threshold - _HbFade);
}

#endif
