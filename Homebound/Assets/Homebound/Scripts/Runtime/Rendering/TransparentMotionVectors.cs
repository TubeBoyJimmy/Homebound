using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Homebound.Runtime.Rendering
{
    /// <summary>
    /// 透明物件的移動向量：URP 只替不透明的物件畫移動向量（MotionVectorRenderPass 只收不透明的佇列），透明的東西只拿到「後面那個背景」的移動向量。
    /// 時間累積的方法（URP 的 TAA、STP、DLSS、FSR2）在鏡頭動的時候，會把半空中的透明物件（水族館的水母、漂浮的光點）照背景的視差搬，留下殘影、變暗。
    /// <para>
    /// 做法：只在 <see cref="UpscalingSettings.TemporalActive"/>（打開時間累積的方法）時，替遊戲的鏡頭多加一個 render pass（不改任何資產、不加 Renderer Feature），
    /// 在透明物件畫完之後，把著色器裡有 <see cref="LightMode"/> pass 的透明物件（只有水母、漂浮的光點有）的移動向量疊寫進 URP 的移動向量貼圖
    /// （和場景的深度比，被擋住的不寫；由遠到近畫，最近的那一個留下來）。預設的 MSAA 4× 完全不加這個 pass。
    /// </para>
    /// <para>
    /// 代價：被這些透明物蓋住的那幾個像素，背景也跟著透明物的移動走（水母後面是平滑的水槽壁，看不出來）。很大片、很淡的透明物（光柱、地上的水波光、水面）
    /// 沒有加這個 pass：它們蓋住大片的背景，跟著背景走反而比較好。
    /// </para>
    /// </summary>
    public static class TransparentMotionVectors
    {
        /// <summary>透明物件的著色器要有這個 LightMode 的 pass 才會被畫（輸出和 URP 的 MotionVectors pass 一樣：RG = 螢幕 UV 的位移）。</summary>
        public const string LightMode = "HbTransparentMotionVectors";

        static TransparentMotionVectorsPass s_pass;

        /// <summary>總開關（預設開；量測、比較用。關掉時透明物跟著背景的移動向量走，和 URP 原本一樣）。每次進 Play Mode 回到開。</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>這一幀有沒有替哪一台鏡頭加上這個 pass（測試用）。</summary>
        public static int LastEnqueuedFrame { get; private set; } = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Install()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            LastEnqueuedFrame = -1;
            Enabled = true;
        }

        static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (!Enabled || !UpscalingSettings.TemporalActive || camera == null || camera.cameraType != CameraType.Game) return;
            if (!camera.TryGetComponent(out UniversalAdditionalCameraData data) || data.renderType != CameraRenderType.Base || data.scriptableRenderer == null) return;
            if (s_pass == null) s_pass = new TransparentMotionVectorsPass();
            data.scriptableRenderer.EnqueuePass(s_pass);
            LastEnqueuedFrame = Time.frameCount;
        }

        /// <summary>
        /// 這台鏡頭這一幀 URP 有沒有真的畫移動向量：時間累積的抗鋸齒在跑（URP 的 TAA；STP、DLSS、FSR2 時 URP 也把抗鋸齒換成 TAA）、後製開著、沒有 MSAA。
        /// （URP 每一幀都會「宣告」移動向量的貼圖，只是不需要時不畫；只看貼圖有沒有效會在 MSAA 時讓它多配置一張清空的貼圖。）
        /// </summary>
        public static bool MotionVectorsRendered(UniversalCameraData camera) =>
            camera != null && camera.antialiasing == AntialiasingMode.TemporalAntiAliasing && camera.postProcessEnabled && camera.cameraTargetDescriptor.msaaSamples <= 1;

        sealed class TransparentMotionVectorsPass : ScriptableRenderPass
        {
            static readonly ShaderTagId s_tag = new ShaderTagId(LightMode);

            sealed class PassData
            {
                public RendererListHandle list;
            }

            public TransparentMotionVectorsPass()
            {
                // 透明物件畫完之後、後製（TAA、STP、放大）之前
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
                profilingSampler = new ProfilingSampler("Homebound：透明物的移動向量");
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                UniversalCameraData camera = frameData.Get<UniversalCameraData>();
                if (!MotionVectorsRendered(camera) || !resources.motionVectorColor.IsValid() || !resources.motionVectorDepth.IsValid()) return; // 這一幀沒有算移動向量
                UniversalRenderingData rendering = frameData.Get<UniversalRenderingData>();
                using (var builder = renderGraph.AddRasterRenderPass<PassData>("Homebound：透明物的移動向量", out PassData passData, profilingSampler))
                {
                    var sorting = new SortingSettings(camera.camera) { criteria = SortingCriteria.CommonTransparent };
                    var drawing = new DrawingSettings(s_tag, sorting) { perObjectData = PerObjectData.MotionVectors, enableInstancing = true };
                    // 沒有動的物件也畫（水母、光點在頂點著色器裡動，物件本身不動）
                    var filtering = new FilteringSettings(RenderQueueRange.transparent) { forceAllMotionVectorObjects = true };
                    var param = new RendererListParams(rendering.cullResults, drawing, filtering);
                    passData.list = renderGraph.CreateRendererList(param);
                    builder.UseRendererList(passData.list);
                    builder.SetRenderAttachment(resources.motionVectorColor, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(resources.motionVectorDepth, AccessFlags.Read);
                    builder.SetRenderFunc(static (PassData data, RasterGraphContext context) => context.cmd.DrawRendererList(data.list));
                }
            }
        }
    }
}
