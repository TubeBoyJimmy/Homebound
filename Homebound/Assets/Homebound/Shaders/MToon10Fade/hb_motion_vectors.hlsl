#ifndef HB_MTOON_MOTION_VECTORS_INCLUDED
#define HB_MTOON_MOTION_VECTORS_INCLUDED

// 《Homebound》加的（render-lab，2026-12-10）：MToon10 Fade 的移動向量（"LightMode" = "MotionVectors"）。
// - 為什麼：時間累積的抗鋸齒、放大（URP 的 TAA、STP、DLSS、FSR2）靠移動向量知道每個像素上一幀在哪裡；UniVRM 的 MToon10 只有
//   XRMotionVectors（VR 的 Application SpaceWarp 用），沒有 URP 一般的 MotionVectors pass，角色動的時候（走路、轉頭、眨眼、頭髮）只有鏡頭的移動向量，會拖影。
// - 寫法照 URP 17.6 的 ObjectMotionVectors.hlsl：這一幀、上一幀的位置都用沒有抖動的矩陣算，差就是移動向量；畫的位置用有抖動的矩陣（和深度對齊）。
//   蒙皮網格（SkinnedMeshRenderer 的 skinnedMotionVectors，預設開）由 Unity 把上一幀蒙皮後的位置放在 TEXCOORD4（unity_MotionVectorsParams.x == 1）。
// - 描邊（MToonOutline，MToonOutlineRenderFeature 另外畫的那一圈）：URP 的移動向量 pass 一個物件只畫一次，描邊那一圈本來只會拿到背景的移動向量
//   （描邊也不在深度預先算的那一次裡）。這裡在有描邊的材質上把網格照描邊同樣的寬度往外撐開來畫，描邊那一圈也拿到角色的移動向量。
// - 虛化（HbFadeClip）、剪下（_ALPHATEST_ON）、UV 動畫和一般上色的那一次一樣：哪些像素有畫，移動向量就只寫在那些像素。
// - 只有打開時間累積的方法時 URP 才畫這個 pass（預設的 MSAA 4× 完全不畫）；材質的這個 pass 是打開的（預設），角色沒有動也會畫（蒙皮網格本來就每幀畫）。

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"

#include "./vrmc_materials_mtoon_define.hlsl"
#include "./vrmc_materials_mtoon_utility.hlsl"
#include "./vrmc_materials_mtoon_input.hlsl"
#include "./hb_character_fade.hlsl"
#include "./vrmc_materials_mtoon_geometry_uv.hlsl"
#include "./vrmc_materials_mtoon_geometry_alpha.hlsl"
#include "./vrmc_materials_mtoon_geometry_vertex.hlsl"

struct HbMotionAttributes
{
    float4 vertex : POSITION;
    float3 normalOS : NORMAL;
    float2 texcoord0 : TEXCOORD0;
    float3 positionOld : TEXCOORD4; // 蒙皮網格上一幀的位置（unity_MotionVectorsParams.x == 1 時才有）
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct HbMotionVaryings
{
    float4 pos : SV_POSITION;
    float4 positionCSNoJitter : TEXCOORD0;
    float4 previousPositionCSNoJitter : TEXCOORD1;
    float2 uv : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

HbMotionVaryings MToonMotionVectorsVertex(HbMotionAttributes v)
{
    HbMotionVaryings output = (HbMotionVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.uv = v.texcoord0;

    const float3 positionOS = v.vertex.xyz;
    const float3 previousOS = (unity_MotionVectorsParams.x == 1) ? v.positionOld : positionOS;
    float3 positionWS = TransformObjectToWorld(positionOS);
    float3 previousWS = mul(UNITY_PREV_MATRIX_M, float4(previousOS, 1.0)).xyz;

#if defined(_MTOON_OUTLINE_WORLD)
    // 世界座標的描邊：往法線方向撐開描邊的寬度（和 MToon_GetOutlineVertex 一樣），上一幀用同樣的位移
    const VertexPositionInfo outline = MToon_GetOutlineVertex(positionOS, normalize(v.normalOS), v.texcoord0);
    const float3 outlineOffsetWS = outline.positionWS.xyz - positionWS;
    positionWS += outlineOffsetWS;
    previousWS += outlineOffsetWS;
#endif

    output.pos = TransformWorldToHClip(positionWS);
    output.positionCSNoJitter = mul(_NonJitteredViewProjMatrix, float4(positionWS, 1.0));
    output.previousPositionCSNoJitter = mul(_PrevViewProjMatrix, float4(previousWS, 1.0));

#if defined(_MTOON_OUTLINE_SCREEN)
    // 螢幕座標的描邊：在 clip space 往法線方向推（和 MToon_GetOutlineVertex 一樣）；上一幀推一樣多（照 w 換算成同樣的螢幕距離）
    const VertexPositionInfo outline = MToon_GetOutlineVertex(positionOS, normalize(v.normalOS), v.texcoord0);
    const float2 outlineOffsetCS = outline.positionCS.xy - MToon_TransformObjectToHClip(positionOS).xy;
    output.pos.xy += outlineOffsetCS;
    output.positionCSNoJitter.xy += outlineOffsetCS;
    output.previousPositionCSNoJitter.xy += outlineOffsetCS * (output.previousPositionCSNoJitter.w / max(output.positionCSNoJitter.w, 1e-5));
#endif

    return output;
}

float4 MToonMotionVectorsFragment(HbMotionVaryings input) : SV_Target
{
    HbFadeClip(input.pos); // 虛化：和其他每一個步驟同樣的網點
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    // 剪下（_ALPHATEST_ON）：和深度、一般上色同樣的判斷（含 UV 動畫）
    const float2 uv = GetMToonGeometry_Uv(input.uv);
    const half4 litColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * _Color;
    GetMToonGeometry_Alpha(litColor);

    return float4(CalcNdcMotionVectorFromCsPositions(input.positionCSNoJitter, input.previousPositionCSNoJitter), 0.0, 0.0);
}

#endif
