using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Homebound.Runtime.Rendering
{
    /// <summary>
    /// 除錯、測試用：把一台鏡頭每一幀的移動向量（URP 的 <c>_MotionVectorTexture</c>，RG 兩個半精度浮點數，單位是「螢幕 UV 的位移」：
    /// 這一幀的位置減掉上一幀的位置，x 往右、y 往上為正）複製到 <see cref="Texture"/>，之後可以讀出來檢查某個物件有沒有寫移動向量。
    /// <para>
    /// 只有那台鏡頭這一幀有在算移動向量時才會複製（打開時間累積的方法：URP 的 TAA、STP、DLSS、FSR2；預設的 MSAA 4× 不算，這裡也什麼都不做）。
    /// 用 <see cref="RenderPipelineManager.beginCameraRendering"/> 在那台鏡頭上加一個 render pass，不改任何資產或 Renderer 的設定；用完一定要 <see cref="Dispose"/>。
    /// </para>
    /// </summary>
    public sealed class MotionVectorCapture : IDisposable
    {
        readonly Camera _camera;
        readonly CapturePass _pass;
        bool _disposed;

        /// <summary>最近一次複製到的移動向量（還沒複製過時是 null）。大小是這台鏡頭算圖的解析度（放大之前）。</summary>
        public RenderTexture Texture => _pass.Target;
        /// <summary>最近一次複製的那一幀（Time.frameCount；還沒有時是 -1）。</summary>
        public int CapturedFrame => _pass.Frame;

        public MotionVectorCapture(Camera camera)
        {
            _camera = camera;
            _pass = new CapturePass();
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (_disposed || camera != _camera) return;
            if (!camera.TryGetComponent(out UniversalAdditionalCameraData data) || data.scriptableRenderer == null) return;
            data.scriptableRenderer.EnqueuePass(_pass);
        }

        /// <summary>
        /// 讀回最近一次的移動向量（等 GPU 做完；測試、量測用，會讓 CPU 等一下）。回傳每個像素的 (x, y)，第一列是畫面的最下面一列。沒有資料時回傳 null。
        /// </summary>
        public Vector2[] ReadBack(out int width, out int height)
        {
            width = height = 0;
            RenderTexture texture = Texture;
            if (texture == null || CapturedFrame < 0) return null;
            AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(texture, 0, TextureFormat.RGFloat);
            request.WaitForCompletion();
            if (request.hasError) return null;
            width = texture.width;
            height = texture.height;
            return request.GetData<Vector2>().ToArray();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            _pass.Release();
        }

        sealed class CapturePass : ScriptableRenderPass
        {
            RTHandle _handle;
            public RenderTexture Target { get; private set; }
            public int Frame { get; private set; } = -1;

            public CapturePass()
            {
                // 在後製（TAA、STP、放大）之前：URP 的移動向量 pass 和透明物件都已經畫完了
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                profilingSampler = new ProfilingSampler("Homebound：讀移動向量");
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                TextureHandle source = resources.motionVectorColor;
                // URP 每一幀都宣告移動向量的貼圖，只有需要時才畫：沒有畫的幀不複製（不然會讓它多配置一張清空的貼圖）
                if (!TransparentMotionVectors.MotionVectorsRendered(frameData.Get<UniversalCameraData>()) || !source.IsValid()) return;
                TextureDesc desc = renderGraph.GetTextureDesc(source);
                if (Target == null || Target.width != desc.width || Target.height != desc.height)
                {
                    Release();
                    Target = new RenderTexture(desc.width, desc.height, 0, GraphicsFormat.R16G16_SFloat)
                    {
                        name = "Homebound：移動向量（讀回用）",
                        filterMode = FilterMode.Point,
                    };
                    Target.Create();
                    _handle = RTHandles.Alloc(Target);
                }
                TextureHandle destination = renderGraph.ImportTexture(_handle);
                renderGraph.AddBlitPass(source, destination, Vector2.one, Vector2.zero, filterMode: RenderGraphUtils.BlitFilterMode.ClampNearest, passName: "Homebound：讀移動向量");
                Frame = Time.frameCount;
            }

            public void Release()
            {
                _handle?.Release();
                _handle = null;
                if (Target != null)
                {
                    Target.Release();
                    UnityEngine.Object.Destroy(Target);
                }
                Target = null;
            }
        }
    }
}
