// 【畫面實驗室（render-lab 分支專用）】MToon10 Fade 的 vrmc_materials_mtoon_lighting_unity.hlsl 的實驗版：
// 只改一處——Surface Cache GI（光線追蹤的間接光）打開時，間接光改用 URP 算好的螢幕空間間接光（_SCREEN_SPACE_IRRADIANCE）。
// include guard 和原本的一樣：實驗版的著色器先 include 這一份，原本那份就不會再被 include。
#ifndef VRMC_MATERIALS_MTOON_LIGHTING_UNITY_INCLUDED
#define VRMC_MATERIALS_MTOON_LIGHTING_UNITY_INCLUDED

#include "Assets/Homebound/Shaders/MToon10Fade/vrmc_materials_mtoon_render_pipeline.hlsl"
#include "Assets/Homebound/Shaders/MToon10Fade/vrmc_materials_mtoon_define.hlsl"
#include "Assets/Homebound/Shaders/MToon10Fade/vrmc_materials_mtoon_input.hlsl"
#include "Assets/Homebound/Shaders/MToon10Fade/vrmc_materials_mtoon_attribute.hlsl"

struct UnityLighting
{
    half3 indirectLight;
    half3 indirectLightEqualized;
    half3 directLightColor;
    half3 directLightDirection;
    half3 directLightAttenuation;
};

UnityLighting GetUnityLighting(const Varyings input, const half3 normalWS)
{
    MTOON_LIGHT_DESCRIPTION(input, atten, lightDir, lightColor);

    if (MToon_IsForwardBasePass())
    {
        UnityLighting output;
#if defined(_SCREEN_SPACE_IRRADIANCE)
        // 【畫面實驗室】Surface Cache GI 打開時：URP 已經替這個像素（深度＋法線，MToon 有 DepthNormals pass）查好間接光（_ScreenSpaceIrradiance），
        // URP Lit 就是拿它取代 SH 的環境光。這裡也拿它取代；MToon「把環境光攤平」（_GiEqualization，預設 0.9）照樣做：
        // 攤平的那一份 = 原本攤平的亮度 ×（GI 的亮度 ÷ SH 的亮度，最多 4 倍）× GI 的顏色（色相、飽和度跟著 GI，亮度不因法線方向出現柔和的明暗＝動漫風的平塗）。
        const half3 hbLuma = half3(0.2126, 0.7152, 0.0722);
        const half3 hbSh = MToon_SampleSH(half3(normalWS));
        const half3 hbShFlat = (MToon_SampleSH(half3(0, 1, 0)) + MToon_SampleSH(half3(0, -1, 0))) * 0.5;
        const half3 hbGi = SampleScreenSpaceGI(input.pos.xy);
        const half hbGiLuma = dot(hbGi, hbLuma);
        const half3 hbGiTint = hbGi / max(hbGiLuma, (half)1e-4);
        const half hbScale = min(hbGiLuma / max(dot(hbSh, hbLuma), (half)1e-3), (half)4.0);
        output.indirectLight = hbGi;
        output.indirectLightEqualized = hbGiTint * dot(hbShFlat, hbLuma) * hbScale;
#else
        output.indirectLight = MToon_SampleSH(half3(normalWS));
        output.indirectLightEqualized = (MToon_SampleSH(half3(0, 1, 0)) + MToon_SampleSH(half3(0, -1, 0))) * 0.5;
#endif
        output.directLightColor = lightColor;
        output.directLightDirection = lightDir;
        output.directLightAttenuation = atten;
        return output;
    }
    UnityLighting output;
    output.indirectLight = 0;
    output.indirectLightEqualized = 0;
    output.directLightColor = lightColor;
    output.directLightDirection = lightDir;
    output.directLightAttenuation = atten;
    return output;
}

#ifdef MTOON_URP
UnityLighting GetAdditionalUnityLighting(const Varyings input, const half3 normalWS, int lightIndex)
{
    // TODO: Duplicate in GetUnityLighting
    #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord = input.shadowCoord;
    #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    #else
    float4 shadowCoord = float4(0, 0, 0, 0);
    #endif
        
    half4 shadowMask = SAMPLE_SHADOWMASK(input.lightmapUV);
    Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);

    UnityLighting output;
    output.indirectLight = 0;
    output.indirectLightEqualized = 0;
    output.directLightColor = light.color;
    output.directLightDirection = light.direction;
    output.directLightAttenuation = light.shadowAttenuation * light.distanceAttenuation;
    return output;
}
#endif

#endif
