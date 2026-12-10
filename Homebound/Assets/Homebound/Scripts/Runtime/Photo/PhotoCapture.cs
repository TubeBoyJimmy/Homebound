using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

namespace Homebound.Runtime.Photo
{
    /// <summary>一次存照片的結果（量測用：回報要寫一張照片存檔花多少毫秒、檔案多大）。</summary>
    public struct PhotoSaveStats
    {
        public bool Ok;
        /// <summary>按下快門到照片寫進硬碟（毫秒）。</summary>
        public double TotalMs;
        /// <summary>這一幀主執行緒花在拍照上的時間（毫秒；之後的讀回、壓縮、寫檔都不在主執行緒）。</summary>
        public double MainThreadMs;
        public long Bytes;
        public string Path;
    }

    /// <summary>
    /// 把拍照的鏡頭算到的畫面存成 PNG（第八批 W3-C）。
    /// <list type="bullet">
    /// <item>鏡頭一直算到一張 16:9 的貼圖（<see cref="Target"/>，預設 1920×1080；畫面上的取景框、提示是另外畫在上面的，不會進到照片裡）。
    /// 照遊戲的設定：MSAA 的倍數照桌面畫質的 URP 資產（URP 對算到貼圖的鏡頭用貼圖自己的 MSAA 倍數），超解析度、時間累積的抗鋸齒、
    /// 後製照樣作用在這台鏡頭上（每一幀都在算，時間累積的方法有歷史可以用）。</item>
    /// <item>按下快門：在 GPU 上複製一份、縮一張縮圖，用 <see cref="AsyncGPUReadback"/> 讀回（主執行緒不用等 GPU），
    /// 在背景執行緒壓成 PNG、寫檔（先寫暫存檔再換名字）。寫完之後回到主執行緒收進索引（<see cref="Pump"/>）。</item>
    /// <item>沒有在每一幀算的時候（例如沒有視窗的 Unity、自動測試）先明確地算一次再存。</item>
    /// </list>
    /// </summary>
    public sealed class PhotoCapture : IDisposable
    {
        static readonly ConcurrentQueue<Action> MainThread = new ConcurrentQueue<Action>();

        /// <summary>最近一次存照片的量測（回報、測試用）。</summary>
        public static PhotoSaveStats LastStats { get; private set; }

        RenderTexture _target;
        RenderTexture _resolved;
        RenderTexture _preview;
        int _msaa;
        /// <summary>還沒讀回來的要求（讀回之前不能把貼圖放掉）。</summary>
        int _inFlight;
        bool _disposeRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            while (MainThread.TryDequeue(out _)) { }
            LastStats = default;
        }

        public PhotoCapture()
        {
            Rebuild();
        }

        /// <summary>拍照的鏡頭算到的貼圖（MSAA 的倍數照遊戲的設定）。</summary>
        public RenderTexture Target => _target;
        /// <summary>最近一張的縮圖（拍完從角落滑出來的小預覽）。</summary>
        public RenderTexture Preview => _preview;

        /// <summary>現在桌面畫質的 MSAA 倍數（時間累積的抗鋸齒打開時是 1）。</summary>
        public static int CurrentMsaa()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            return asset != null ? Mathf.Max(1, asset.msaaSampleCount) : 1;
        }

        /// <summary>遊戲的設定改了（例如在暫停選單改了抗鋸齒）：MSAA 的倍數不一樣時重建貼圖。回傳有沒有重建。</summary>
        public bool MatchSettings()
        {
            if (CurrentMsaa() == _msaa && _target != null && _target.IsCreated()) return false;
            Rebuild();
            return true;
        }

        void Rebuild()
        {
            ReleaseTextures();
            _msaa = CurrentMsaa();
            _target = new RenderTexture(new RenderTextureDescriptor(PhotoSpec.Width, PhotoSpec.Height, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.D24_UNorm_S8_UInt)
            {
                msaaSamples = _msaa,
                useMipMap = false,
            })
            { name = "拍照：鏡頭", hideFlags = HideFlags.DontSave };
            _target.Create();
            _resolved = new RenderTexture(new RenderTextureDescriptor(PhotoSpec.Width, PhotoSpec.Height, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.D24_UNorm_S8_UInt))
            { name = "拍照：照片", hideFlags = HideFlags.DontSave };
            _resolved.Create();
            _preview = new RenderTexture(new RenderTextureDescriptor(PhotoSpec.ThumbWidth, PhotoSpec.ThumbHeight, GraphicsFormat.R8G8B8A8_SRGB, 0))
            { name = "拍照：縮圖", hideFlags = HideFlags.DontSave };
            _preview.Create();
        }

        /// <summary>
        /// 拍一張：renderNow 時先明確地算一次（沒有在每一幀算的時候）；複製、縮圖、讀回、在背景壓成 PNG 寫進 entry 的檔名。
        /// 寫完（或失敗）時在主執行緒呼叫 done。
        /// </summary>
        public void Capture(Camera camera, bool renderNow, PhotoEntry entry, Action<PhotoEntry, PhotoSaveStats> done)
        {
            var clock = Stopwatch.StartNew();
            if (renderNow) RenderInto(camera, _resolved);
            else Graphics.Blit(_target, _resolved);
            Downscale(_resolved, _preview);
            string photoPath = PhotoStore.FullPath(entry.file);
            string thumbPath = PhotoStore.ThumbPath(entry.thumb);
            double mainMs = 0;
            bool photoDone = false, thumbDone = false, photoOk = false;
            long bytes = 0;
            void Finish()
            {
                if (!photoDone || !thumbDone) return;
                var stats = new PhotoSaveStats { Ok = photoOk, TotalMs = clock.Elapsed.TotalMilliseconds, MainThreadMs = mainMs, Bytes = bytes, Path = photoPath };
                LastStats = stats;
                done?.Invoke(entry, stats);
            }
            _inFlight += 2;
            ReadAndWrite(_resolved, photoPath, ReadBack, (ok, size) =>
            {
                photoDone = true;
                photoOk = ok;
                bytes = size;
                Finish();
            });
            ReadAndWrite(_preview, thumbPath, ReadBack, (ok, size) =>
            {
                thumbDone = true;
                Finish();
            });
            mainMs = clock.Elapsed.TotalMilliseconds;
        }

        /// <summary>明確地算一次這台鏡頭（照遊戲的鏡頭設定：後製、抗鋸齒）到 destination。</summary>
        public static void RenderInto(Camera camera, RenderTexture destination)
        {
            if (camera == null || destination == null) return;
            var request = new RenderPipeline.StandardRequest { destination = destination };
            if (RenderPipeline.SupportsRenderRequest(camera, request))
            {
                RenderPipeline.SubmitRenderRequest(camera, request);
                return;
            }
            RenderTexture previous = camera.targetTexture;
            camera.targetTexture = destination;
            camera.Render();
            camera.targetTexture = previous;
        }

        /// <summary>縮成縮圖：一次縮一半（每次剛好是四個像素的平均），最後一步縮到縮圖的大小。</summary>
        public static void Downscale(RenderTexture source, RenderTexture destination)
        {
            RenderTexture current = source;
            RenderTexture temporary = null;
            while (current.width / 2 >= destination.width * 1.4f)
            {
                RenderTexture half = RenderTexture.GetTemporary(current.width / 2, current.height / 2, 0, GraphicsFormat.R8G8B8A8_SRGB);
                half.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, half);
                if (temporary != null) RenderTexture.ReleaseTemporary(temporary);
                temporary = half;
                current = half;
            }
            Graphics.Blit(current, destination);
            if (temporary != null) RenderTexture.ReleaseTemporary(temporary);
        }

        /// <summary>一個讀回的要求回來了：這時候才可以放掉貼圖（離開拍照模式時還在讀的話，等讀完再放）。</summary>
        void ReadBack()
        {
            _inFlight = Mathf.Max(0, _inFlight - 1);
            if (_inFlight == 0 && _disposeRequested) ReleaseTextures();
        }

        /// <summary>
        /// 讀回一張貼圖、在背景壓成 PNG、寫到 path（先寫暫存檔再換名字）。readBack 在讀回來的那一刻呼叫（主執行緒），
        /// done 在寫完之後呼叫（主執行緒；成功與否、檔案大小）。
        /// </summary>
        static void ReadAndWrite(RenderTexture texture, string path, Action readBack, Action<bool, long> done)
        {
            int width = texture.width, height = texture.height;
            AsyncGPUReadback.Request(texture, 0, TextureFormat.RGBA32, request =>
            {
                readBack?.Invoke();
                if (request.hasError)
                {
                    Debug.LogWarning($"[拍照] 讀不回照片（{Path.GetFileName(path)}）");
                    done(false, 0);
                    return;
                }
                byte[] pixels = request.GetData<byte>().ToArray();
                Task.Run(() =>
                {
                    bool ok;
                    long size;
                    try
                    {
                        ok = Encode(pixels, width, height, path, out size);
                    }
                    catch (Exception e)
                    {
                        // 這一版的 PNG 壓縮不能在背景執行緒用：改在主執行緒壓
                        MainThread.Enqueue(() =>
                        {
                            bool okMain;
                            long sizeMain;
                            try
                            {
                                okMain = Encode(pixels, width, height, path, out sizeMain);
                            }
                            catch (Exception inner)
                            {
                                Debug.LogWarning($"[拍照] 照片壓不成 PNG：{inner.Message}（背景：{e.Message}）");
                                okMain = false;
                                sizeMain = 0;
                            }
                            done(okMain, sizeMain);
                        });
                        return;
                    }
                    MainThread.Enqueue(() => done(ok, size));
                });
            });
        }

        /// <summary>RGBA 的像素（讀回的順序：第一列是畫面最下面一列）壓成 PNG 寫進 path。不透明（alpha 一律 255）。</summary>
        static bool Encode(byte[] rgba, int width, int height, string path, out long size)
        {
            for (int i = 3; i < rgba.Length; i += 4) rgba[i] = 255;
            byte[] png = ImageConversion.EncodeArrayToPNG(rgba, GraphicsFormat.R8G8B8A8_SRGB, (uint)width, (uint)height);
            size = png != null ? png.LongLength : 0;
            if (png == null || png.Length == 0) return false;
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            string temp = path + ".tmp";
            File.WriteAllBytes(temp, png);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
            return true;
        }

        /// <summary>背景寫完之後要在主執行緒做的事（收進索引、通知畫面）。每一幀由拍照模式、相簿呼叫。</summary>
        public static void Pump()
        {
            int guard = 0;
            while (guard++ < 32 && MainThread.TryDequeue(out Action action))
            {
                try
                {
                    action();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        /// <summary>還有沒有背景的工作在等主執行緒（測試用）。</summary>
        public static bool HasPendingWork => !MainThread.IsEmpty;

        void ReleaseTextures()
        {
            foreach (RenderTexture rt in new[] { _target, _resolved, _preview })
            {
                if (rt == null) continue;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
            _target = null;
            _resolved = null;
            _preview = null;
        }

        public void Dispose()
        {
            _disposeRequested = true;
            if (_inFlight == 0) ReleaseTextures();
        }
    }
}
