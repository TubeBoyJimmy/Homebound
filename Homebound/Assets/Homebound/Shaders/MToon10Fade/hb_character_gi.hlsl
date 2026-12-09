#ifndef HB_CHARACTER_GI_INCLUDED
#define HB_CHARACTER_GI_INCLUDED

// 《Homebound》加的：角色收「光線追蹤的間接光」（URP 的 Surface Cache GI），2026-12-10（render-lab）。
// - 只在 _SCREEN_SPACE_IRRADIANCE 這個變體裡 include（vrmc_materials_mtoon_lighting_unity.hlsl）。這是 URP 的全域關鍵字：
//   間接光的 Renderer Feature 打開時，URP 每幀替畫面上每個像素（用這一幀的深度和法線）查好間接光，放在 _ScreenSpaceIrradiance，
//   URP Lit 就是拿它取代 SH 的環境光。關鍵字沒開時（主線、VR、間接光關著）不會 include 這個檔，畫面和原本一模一樣。
// - 強度（全域參數 _HbCharacterGiStrength，Shader.SetGlobalFloat）：間接光 = SH ＋（螢幕空間的間接光 − SH）× 強度，不小於 0。
//   0 ＝ 和原本一樣（沒有人設的時候也是 0）；1 ＝ 完全照螢幕空間的間接光；大於 1 ＝ 把差別放大。
// - 亮度下限（全域參數 _HbCharacterGiFloor）：算出來的間接光，亮度不低於原本 SH 的這麼多倍（例如 0.95）；不夠的部分用原本 SH 的顏色補上。
//   本來就亮的地方（咖啡廳、車廂）螢幕空間的間接光常比 SH 暗，角色不會因此變暗、變髒。0 ＝ 不設下限。
// - MToon 的「把環境光攤平」（_GiEqualization，預設 0.9）照樣做：攤平的那一份 ＝ 間接光的顏色 × 原本攤平的亮度 ×（間接光比 SH 亮幾倍，夾在 1/4–4 倍），
//   亮度不會因為法線方向出現柔和的明暗（保住動漫風的平塗）。
// - 透明的材質（_ALPHABLEND_ON）照舊用 SH（和 URP Lit 一樣）：透明的東西不在深度、法線裡，那個像素查到的是後面那個不透明表面的間接光。
//   虛化（_HbFade）是網點式的：畫出來的像素在深度、法線裡也是角色自己，所以照樣收。
// - 描邊的 pass 沒有這個變體（照舊用 SH）。

float _HbCharacterGiStrength;
float _HbCharacterGiFloor;

// svPositionXY：片段程式拿到的 SV_POSITION.xy（這個像素在畫面上的位置）；indirect、indirectEqualized：原本的 SH 環境光（照法線的、攤平的），換成收了間接光的。
void HbCharacterGi(float2 svPositionXY, inout half3 indirect, inout half3 indirectEqualized)
{
#if !defined(_ALPHABLEND_ON)
    const half strength = (half)_HbCharacterGiStrength;
    if (strength > 0)
    {
        const half3 luma = half3(0.2126, 0.7152, 0.0722);
        const half3 sh = indirect;
        const half3 shFlat = indirectEqualized;
        const half shLuma = dot(sh, luma);
        const half shFlatLuma = dot(shFlat, luma);
        const half3 gi = max(SampleScreenSpaceGI(svPositionXY), 0);
        const half giLuma = dot(gi, luma);
        // 攤平的那一份：顏色照螢幕空間的間接光，亮度 ＝ 原本攤平的亮度 ×（這個像素的間接光比 SH 亮幾倍，夾在 1/4–4 倍）
        const half3 giFlat = gi / max(giLuma, (half)1e-4) * shFlatLuma * clamp(giLuma / max(shLuma, (half)1e-3), (half)0.25, (half)4.0);
        half3 outIndirect = max(sh + (gi - sh) * strength, 0);
        half3 outFlat = max(shFlat + (giFlat - shFlat) * strength, 0);
        // 亮度下限：比原本的 _HbCharacterGiFloor 倍暗的部分，用原本 SH 的顏色補到剛好那麼亮
        const half floorK = (half)_HbCharacterGiFloor;
        outIndirect += sh * (max(floorK * shLuma - dot(outIndirect, luma), 0) / max(shLuma, (half)1e-4));
        outFlat += shFlat * (max(floorK * shFlatLuma - dot(outFlat, luma), 0) / max(shFlatLuma, (half)1e-4));
        indirect = outIndirect;
        indirectEqualized = outFlat;
    }
#endif
}

#endif
