using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace Homebound.Runtime.Rendering
{
    /// <summary>
    /// 超解析度（用比較低的解析度算圖、再放大成畫面的大小）和原生解析度抗鋸齒的開關：只動桌面那一組設定（<see cref="PcAssetName"/>）和桌面的鏡頭，VR 時不動作。
    /// <para>
    /// 預設是「關」：沒有呼叫 <see cref="Apply"/> 的時候，畫面和現在完全一樣（原生解析度、MSAA 4×）。
    /// 打開時：照優先順序（<see cref="Priority"/>：DLSS → STP → FSR2 → FSR 1.0）選這台機器可用的第一個，設定算圖比例（<see cref="RenderScaleFor"/>）、
    /// 放大的方法；時間累積的方法（DLSS、FSR2、STP、URP 的 TAA）要關掉 MSAA（URP 的 TAA 架構要求 msaaSamples == 1），所以一起關，<see cref="Restore"/> 時還原。
    /// </para>
    /// <para>
    /// 原生抗鋸齒（<see cref="UpscalingMode.NativeAA"/>）：算圖比例 1.0、不放大，只用時間累積的方法當抗鋸齒（<see cref="NativeAAPriority"/>：DLSS → STP → FSR2；
    /// DLSS 用它的 DLAA、FSR2 用 1:1 的比例）。選了 STP 時 URP 在 100% 也照樣跑它（UniversalRenderPipeline.cs：「we still consider 100% render scale an upscaling operation」）。
    /// FSR 1.0 在 100% 只有銳化、沒有抗鋸齒，這一檔不用它。另外可以指定 URP 自己的 TAA（<see cref="Taa"/>，只在這一檔，當對照；不會被自動選到）：
    /// 它是鏡頭上的設定（<see cref="UniversalAdditionalCameraData.antialiasing"/>），打開時改桌面的鏡頭，<see cref="Restore"/> 時改回來。
    /// </para>
    /// <para>
    /// DLSS、FSR2 要專案加上 NVIDIA／AMD 的內建模組（Packages/manifest.json 的 com.unity.modules.nvidia、com.unity.modules.amd）和
    /// Player 的 Scripting Define Symbols <c>ENABLE_UPSCALER_FRAMEWORK</c>；沒有的時候這裡只會選到 STP、FSR 1.0、TAA（URP 本來就有）。
    /// 2026-12-09 起主線的專案設定兩樣都有（桌面的建置）：DLSS、FSR2 和 STP、MSAA 並列，玩家在設定的特效頁自己選；
    /// 這一版 Unity 的放大器架構還是預覽功能，哪天要拿掉只要還原那三處設定，這個檔案不用改。
    /// 這個檔案不直接引用 NVIDIA／AMD 的型別（用字串名稱和反射），有沒有那些模組都編得過。
    /// </para>
    /// <para>
    /// 時間累積的方法靠「移動向量」知道每個像素上一幀在哪裡：專案自己的著色器裡會動的（水族館的魚、角色的 MToon10 Fade）都有 MotionVectors pass，
    /// 透明的加亮物件另外由 <see cref="TransparentMotionVectors"/> 補（只在這裡打開時間累積的方法時才會畫，預設的 MSAA 4× 完全不受影響）。
    /// </para>
    /// <para>
    /// Editor 裡改 URP Asset 的欄位會改到資產本身（存檔就寫回 .asset）：離開 Play Mode 時一定還原（<see cref="Restore"/>）。
    /// </para>
    /// </summary>
    public static class UpscalingSettings
    {
        // ---- 放大器的名稱（URP／core 註冊的名稱，見 DLSSIUpscaler.upscalerName 等） ----
        public const string Dlss = "Deep Learning Super Sampling 4";
        public const string Fsr2 = "FidelityFX Super Resolution 2";
        public const string Stp = "Spatial-Temporal Post-Processing";
        public const string Fsr1 = "FidelityFX Super Resolution 1.0";
        public const string Bilinear = "Bilinear";
        /// <summary>URP 自己的 TAA（鏡頭上的抗鋸齒，不是放大器）：只在 <see cref="UpscalingMode.NativeAA"/>，當對照。</summary>
        public const string Taa = "Temporal Anti-Aliasing";

        /// <summary>
        /// 選放大方法的優先順序：DLSS → STP → FSR2 → FSR 1.0（沒有就略過）。「自動」用的就是第一個可用的。
        /// 2026-12-09 DLSS、FSR2 搬進主線時把 STP 排到 FSR2 前面：沒有 DLSS 的電腦維持原本的預設（STP）。
        /// 量到的：DLSS 的細線最乾淨、很暗的地方沒有雜點；STP 和 FSR2 在暗處都有細的雜點，FSR2 在鏡頭轉動時亮的東西旁邊還多一條細線。
        /// FSR2 照樣可以在設定裡自己選。
        /// </summary>
        public static readonly string[] Priority = { Dlss, Stp, Fsr2, Fsr1 };

        /// <summary>原生抗鋸齒選方法的優先順序：DLSS（DLAA）→ STP → FSR2。TAA 不在裡面（要指定才用）。</summary>
        public static readonly string[] NativeAAPriority = { Dlss, Stp, Fsr2 };

        /// <summary>只作用在這個 URP Asset（桌面的畫質）；VR／低畫質用的 Mobile_RPAsset 不動。</summary>
        public const string PcAssetName = "PC_RPAsset";

        /// <summary>【可注入】這台機器可用的方法（測試用假的清單）。null 時用實際的（<see cref="DetectAvailable"/>）。</summary>
        public static Func<IReadOnlyList<string>> AvailableOverride;
        /// <summary>【可注入】現在是不是在 VR（測試用）。null 時看 <see cref="XRSettings.isDeviceActive"/>。</summary>
        public static Func<bool> VrActiveOverride;

        /// <summary>現在的模式（沒呼叫過 Apply 是 Off）。</summary>
        public static UpscalingMode Current { get; private set; } = UpscalingMode.Off;
        /// <summary>現在用的方法（Off 時是空字串）。</summary>
        public static string ActiveMethod { get; private set; } = "";

        /// <summary>現在是不是用時間累積的方法（要移動向量；<see cref="TransparentMotionVectors"/> 看這個決定要不要畫）。</summary>
        public static bool TemporalActive => Current != UpscalingMode.Off && IsTemporal(ActiveMethod);

        // 打開之前的原值（只存一份；Restore 時寫回）
        static bool s_saved;
#if ENABLE_UPSCALER_FRAMEWORK
        static readonly Dictionary<UpscalerOptions, (UpscalerResolutionMode mode, object quality)> s_savedOptions = new Dictionary<UpscalerOptions, (UpscalerResolutionMode, object)>();
#endif
        static UniversalRenderPipelineAsset s_asset;
        static float s_renderScale;
        static int s_msaa;
        static int s_filter;
        static string s_upscalerName;

        // URP 的 TAA：改過的鏡頭和它們原本的抗鋸齒（Restore 時寫回）
        static readonly Dictionary<UniversalAdditionalCameraData, AntialiasingMode> s_savedCameras = new Dictionary<UniversalAdditionalCameraData, AntialiasingMode>();
        static bool s_cameraTaa;

        /// <summary>每個模式的算圖比例（寬、高各乘這個數）：品質 0.77、平衡 0.67、效能 0.5；關和原生抗鋸齒是 1。</summary>
        public static float RenderScaleFor(UpscalingMode mode)
        {
            switch (mode)
            {
                case UpscalingMode.Quality: return 0.77f;
                case UpscalingMode.Balanced: return 0.67f;
                case UpscalingMode.Performance: return 0.5f;
                default: return 1f;
            }
        }

        /// <summary>時間累積（要移動向量、要關 MSAA）的方法。</summary>
        public static bool IsTemporal(string method) => method == Dlss || method == Fsr2 || method == Stp || method == Taa;

        public static bool IsVrActive => VrActiveOverride != null ? VrActiveOverride() : XRSettings.isDeviceActive;

        static IReadOnlyList<string> Available() => AvailableOverride != null ? AvailableOverride() : DetectAvailable();

        /// <summary>這台機器可用的放大方法，照 <see cref="Priority"/> 排好（不含 TAA：它不能放大）。</summary>
        public static List<string> AvailableMethods()
        {
            IReadOnlyList<string> available = Available();
            var list = new List<string>();
            foreach (string method in Priority)
                if (available != null && Contains(available, method)) list.Add(method);
            return list;
        }

        /// <summary>
        /// 這一檔可以用的方法（除錯面板 Ctrl+F7 輪流的就是這個清單）：放大的三檔＝<see cref="AvailableMethods"/>；
        /// 原生抗鋸齒＝<see cref="NativeAAPriority"/> 裡可用的，再加上 TAA（可用的話，排最後）；關＝空的。
        /// </summary>
        public static List<string> MethodsFor(UpscalingMode mode)
        {
            // 自動：方法不能另外指定（檔位和方法一起由 TryResolveAuto 決定）
            if (mode == UpscalingMode.Off || mode == UpscalingMode.Auto) return new List<string>();
            if (mode != UpscalingMode.NativeAA) return AvailableMethods();
            IReadOnlyList<string> available = Available();
            var list = new List<string>();
            if (available == null) return list;
            foreach (string method in NativeAAPriority)
                if (Contains(available, method)) list.Add(method);
            if (Contains(available, Taa)) list.Add(Taa);
            return list;
        }

        /// <summary>依模式選方法：這一檔照優先順序可用的第一個（TAA 不會被自動選到；Off 或沒有可用的方法時回傳空字串）。</summary>
        public static string ChooseMethod(UpscalingMode mode)
        {
            if (mode == UpscalingMode.Off) return "";
            foreach (string method in MethodsFor(mode))
                if (method != Taa) return method;
            return "";
        }

        /// <summary>
        /// 「自動」這一檔實際是哪一檔（<see cref="UpscalingMode.Auto"/>）：這台電腦有 DLSS → 品質（方法照優先順序就是 DLSS）；沒有 → 原生抗鋸齒（STP）。
        /// 可用的方法還沒列出來時（開機的頭幾幀）回傳 false，呼叫的人過一會兒再試。
        /// </summary>
        public static bool TryResolveAuto(out UpscalingMode mode)
        {
            mode = UpscalingMode.Off;
            IReadOnlyList<string> available = Available();
            if (available == null || available.Count == 0) return false;
            mode = Contains(available, Dlss) ? UpscalingMode.Quality : UpscalingMode.NativeAA;
            return true;
        }

        /// <summary>
        /// 設定裡存的方法在這一檔實際用哪一個：存的是空字串（自動）、這台機器沒有、或這一檔不適用（原生抗鋸齒的 FSR 1.0、放大檔位的 TAA）時，
        /// 用這一檔自動選的（<see cref="ChooseMethod"/>）。關的時候、沒有可用的方法時是空字串。
        /// </summary>
        public static string ResolveMethod(UpscalingMode mode, string saved)
        {
            if (mode == UpscalingMode.Off) return "";
            if (!string.IsNullOrEmpty(saved) && MethodsFor(mode).Contains(saved)) return saved;
            return ChooseMethod(mode);
        }

        /// <summary>
        /// 照設定套用（設定選單、開機、換鏡頭、進出 VR 時走這裡）：方法用 <see cref="ResolveMethod"/> 決定，已經是那個檔位、那個方法時不重做。
        /// VR 時不作用，而且把桌面時套用過的還原（VR 維持原本的 MSAA 4×；DLSS、FSR2 沒有處理兩眼）。
        /// 回傳 false＝這次沒套上：VR、現在不是桌面的畫質、或可用的方法還沒列出來（開機的頭幾幀會這樣，呼叫的人過一會兒再試）。
        /// </summary>
        public static bool ApplySaved(UpscalingMode mode, string saved)
        {
            if (mode == UpscalingMode.Auto && !IsVrActive)
            {
                // 自動：檔位照這台電腦決定，方法照優先順序（存著的方法是給手動選的檔位用的）
                if (!TryResolveAuto(out mode)) return false;
                saved = "";
            }
            if (mode == UpscalingMode.Off || IsVrActive)
            {
                if (Current != UpscalingMode.Off) Restore();
                return mode == UpscalingMode.Off;
            }
            string method = ResolveMethod(mode, saved);
            if (method.Length == 0) return false;
            if (Current == mode && ActiveMethod == method) return true;
            return Apply(mode, method);
        }

        /// <summary>
        /// 套用一個模式；Off 等於 <see cref="Restore"/>。VR 時、目前的 URP Asset 不是桌面那一組時不動作（回傳 false）。
        /// method 不是空字串時指定方法（量測、比較、除錯面板用；不在這一檔可以用的清單 <see cref="MethodsFor"/> 裡就回傳 false）。
        /// </summary>
        public static bool Apply(UpscalingMode mode, string method = "")
        {
            if (mode == UpscalingMode.Auto)
            {
                if (IsVrActive)
                {
                    Restore();
                    return false;
                }
                if (!TryResolveAuto(out mode)) return false;
                method = "";
            }
            if (mode == UpscalingMode.Off)
            {
                Restore();
                return true;
            }
            if (IsVrActive)
            {
                // 桌面時套用過、之後切到 VR：設定會再套用一次（換了鏡頭），這時把桌面的改動還原，VR 維持原本的 MSAA
                Restore();
                return false;
            }
            UniversalRenderPipelineAsset asset = PcAsset();
            if (asset == null) return false;
            if (string.IsNullOrEmpty(method)) method = ChooseMethod(mode);
            else if (!MethodsFor(mode).Contains(method)) return false;
            if (string.IsNullOrEmpty(method)) return false;

            Save(asset);
            asset.renderScale = RenderScaleFor(mode);
            // 時間累積的方法關 MSAA；只在空間上放大的（FSR 1.0）用原本的 MSAA（之前套用過別的方法也一樣）
            asset.msaaSampleCount = IsTemporal(method) ? 1 : s_msaa;
            SetMethod(asset, method, mode);
            SetCameraTaa(method == Taa);
            Current = mode;
            ActiveMethod = method;
            return true;
        }

        /// <summary>還原成打開之前的設定（沒打開過就什麼都不做）：URP Asset 和改過的鏡頭。</summary>
        public static void Restore()
        {
            if (s_saved && s_asset != null)
            {
                s_asset.renderScale = s_renderScale;
                s_asset.msaaSampleCount = s_msaa;
#pragma warning disable CS0618 // upscalingFilter 在有放大器架構時標成過時，沒有時是唯一的開關
                s_asset.upscalingFilter = (UpscalingFilterSelection)s_filter;
#pragma warning restore CS0618
#if ENABLE_UPSCALER_FRAMEWORK
                s_asset.upscalerName = s_upscalerName;
#endif
            }
#if ENABLE_UPSCALER_FRAMEWORK
            foreach (var kv in s_savedOptions)
            {
                if (kv.Key == null) continue;
                kv.Key.resolutionMode = kv.Value.mode;
                SetQuality(kv.Key, kv.Value.quality);
            }
            s_savedOptions.Clear();
#endif
            RestoreCameras();
            s_saved = false;
            s_asset = null;
            Current = UpscalingMode.Off;
            ActiveMethod = "";
        }

        static void Save(UniversalRenderPipelineAsset asset)
        {
            if (s_saved) return;
            s_asset = asset;
            s_renderScale = asset.renderScale;
            s_msaa = asset.msaaSampleCount;
#pragma warning disable CS0618
            s_filter = (int)asset.upscalingFilter;
#pragma warning restore CS0618
            s_upscalerName = asset.upscalerName;
            s_saved = true;
        }

        static void SetMethod(UniversalRenderPipelineAsset asset, string method, UpscalingMode mode)
        {
#if ENABLE_UPSCALER_FRAMEWORK
            // TAA 不是放大器：選不放大、不銳化的 Bilinear（算圖比例 1 時等於沒有放大），抗鋸齒由鏡頭的 TAA 做
            string upscaler = method == Taa ? Bilinear : method;
            asset.upscalerName = upscaler;
            // DLSS、FSR2 用它們自己的品質模式（算圖解析度由放大器決定：DLSS 的品質／平衡／效能約 0.67／0.58／0.5、FSR2 約 0.67／0.59／0.5）；
            // 原生抗鋸齒：DLSS 用 DLAA（品質模式），FSR2 沒有 1:1 的品質模式，改成照算圖比例（CustomScaling，比例 1.0）。
            // 設定存在 PC_RPAsset 的子資產（UpscalerOptions）裡：要先在 Inspector 打開一次 PC_RPAsset（URP 會自動建），沒有時用預設的品質模式。
            UpscalerOptions options = asset.GetUpscalerOptions(upscaler);
            if (options != null && (method == Dlss || method == Fsr2))
            {
                if (!s_savedOptions.ContainsKey(options)) s_savedOptions[options] = (options.resolutionMode, GetQuality(options));
                options.resolutionMode = UpscalerResolutionMode.QualityMode;
                if (!SetQualityByReflection(options, mode) && mode == UpscalingMode.NativeAA)
                    options.resolutionMode = UpscalerResolutionMode.CustomScaling;
            }
#else
#pragma warning disable CS0618
            asset.upscalingFilter = method == Stp ? UpscalingFilterSelection.STP
                : method == Fsr1 ? UpscalingFilterSelection.FSR
                : UpscalingFilterSelection.Linear;
#pragma warning restore CS0618
#endif
        }

#if ENABLE_UPSCALER_FRAMEWORK
        static readonly string[] QualityProperties = { "dlssQualityMode", "fsr2QualityMode" };

        static PropertyInfo QualityProperty(UpscalerOptions options)
        {
            foreach (string property in QualityProperties)
            {
                PropertyInfo info = options.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public);
                if (info != null && info.PropertyType.IsEnum && info.CanWrite) return info;
            }
            return null;
        }

        static object GetQuality(UpscalerOptions options) => QualityProperty(options)?.GetValue(options);

        static void SetQuality(UpscalerOptions options, object value)
        {
            PropertyInfo info = QualityProperty(options);
            if (info != null && value != null) info.SetValue(options, value);
        }

        /// <summary>
        /// DLSS 的 dlssQualityMode、FSR2 的 fsr2QualityMode（列舉，用名稱設；型別在 NVIDIA／AMD 的模組裡，不直接引用）。
        /// 原生抗鋸齒找 DLAA 這一類 1:1 的名稱。設到了回傳 true。
        /// </summary>
        static bool SetQualityByReflection(UpscalerOptions options, UpscalingMode mode)
        {
            if (options == null) return false;
            PropertyInfo info = QualityProperty(options);
            if (info == null) return false;
            string[] wanted = mode == UpscalingMode.NativeAA ? new[] { "DLAA", "NativeAA", "Native" }
                : mode == UpscalingMode.Quality ? new[] { "MaximumQuality", "MaxQuality", "Quality" }
                : mode == UpscalingMode.Balanced ? new[] { "Balanced" }
                : new[] { "MaximumPerformance", "MaxPerformance", "Performance" };
            foreach (string name in wanted)
            {
                if (!Enum.IsDefined(info.PropertyType, name)) continue;
                info.SetValue(options, Enum.Parse(info.PropertyType, name));
                return true;
            }
            return false;
        }

        /// <summary>DLSS／FSR2 現在的品質模式（除錯、量測用；不是 DLSS／FSR2、或拿不到設定時是空字串）。</summary>
        public static string DescribeUpscalerOptions(string method)
        {
            UniversalRenderPipelineAsset asset = PcAsset();
            UpscalerOptions options = asset != null ? asset.GetUpscalerOptions(method) : null;
            if (options == null) return "";
            return $"{options.resolutionMode} {GetQuality(options)}";
        }
#endif

        // ---- URP 的 TAA（鏡頭上的設定） ----

        /// <summary>
        /// TAA 打開：現在的桌面鏡頭（Base、遊戲用的）抗鋸齒改成 TAA，記下原本的；之後才出現的鏡頭在開始算圖時補上（VR 時不補）。
        /// 關掉：每個改過的鏡頭改回原本的。
        /// </summary>
        static void SetCameraTaa(bool on)
        {
            if (!on)
            {
                RestoreCameras();
                return;
            }
            s_cameraTaa = true;
            foreach (Camera camera in Camera.allCameras) ApplyTaa(camera);
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (s_cameraTaa && !IsVrActive) ApplyTaa(camera);
        }

        static void ApplyTaa(Camera camera)
        {
            if (camera == null || camera.cameraType != CameraType.Game) return;
            if (!camera.TryGetComponent(out UniversalAdditionalCameraData data) || data.renderType != CameraRenderType.Base) return;
            if (!s_savedCameras.ContainsKey(data)) s_savedCameras[data] = data.antialiasing;
            data.antialiasing = AntialiasingMode.TemporalAntiAliasing;
        }

        static void RestoreCameras()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            s_cameraTaa = false;
            foreach (var kv in s_savedCameras)
                if (kv.Key != null) kv.Key.antialiasing = kv.Value;
            s_savedCameras.Clear();
        }

        /// <summary>目前的畫質用的是不是桌面那一組（<see cref="PcAssetName"/>）。</summary>
        public static bool PcAssetIsCurrent => PcAsset() != null;

        /// <summary>
        /// 一個 URP Asset 上和放大有關的欄位（算圖比例、MSAA、舊的放大濾鏡、放大器名稱），測試、除錯面板比對用。不是 URP Asset 時回傳空字串。
        /// （測試的組件沒有引用 URP，所以由這裡讀。）
        /// </summary>
        public static string Describe(RenderPipelineAsset pipelineAsset)
        {
            if (!(pipelineAsset is UniversalRenderPipelineAsset asset)) return "";
#pragma warning disable CS0618
            return $"renderScale={asset.renderScale:F3} msaa={asset.msaaSampleCount} filter={asset.upscalingFilter} upscaler='{asset.upscalerName}'";
#pragma warning restore CS0618
        }

        /// <summary>
        /// 一個鏡頭上和抗鋸齒有關的欄位（URP 的鏡頭設定：抗鋸齒的方法、品質、TAA 的參數），測試比對用。沒有 URP 的鏡頭設定時回傳空字串。
        /// </summary>
        public static string DescribeCamera(Camera camera)
        {
            if (camera == null || !camera.TryGetComponent(out UniversalAdditionalCameraData data)) return "";
            TemporalAA.Settings taa = data.taaSettings;
            return $"antialiasing={data.antialiasing} quality={data.antialiasingQuality} renderType={data.renderType} postProcessing={data.renderPostProcessing} "
                + $"taa={taa.quality}/{taa.baseBlendFactor:F3}/{taa.jitterScale:F3}/{taa.mipBias:F3}/{taa.varianceClampScale:F3}/{taa.contrastAdaptiveSharpening:F3} "
                + $"allowMSAA={camera.allowMSAA} allowHDR={camera.allowHDR}";
        }

        /// <summary>測試用：替鏡頭加上 URP 的鏡頭設定（已經有就不動），並打開後製（遊戲的鏡頭都開著，見 GameRoot）。</summary>
        public static void PrepareCamera(Camera camera)
        {
            if (camera == null) return;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        /// <summary>目前的管線是桌面那一組（名稱是 <see cref="PcAssetName"/>）才回傳。</summary>
        static UniversalRenderPipelineAsset PcAsset()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            return asset != null && asset.name == PcAssetName ? asset : null;
        }

        /// <summary>
        /// 實際可用的方法：URP 註冊了這個名稱，而且（DLSS）NVIDIA 的外掛載入了、顯示卡是 NVIDIA；（FSR2）AMD 的外掛載入了。
        /// 沒有放大器架構（ENABLE_UPSCALER_FRAMEWORK）時只有 URP 本來就有的 STP（顯示卡支援時）、FSR 1.0。
        /// URP 的 TAA 只要這台機器支援移動向量就可以用。
        /// </summary>
        public static IReadOnlyList<string> DetectAvailable()
        {
            var list = new List<string>();
#if ENABLE_UPSCALER_FRAMEWORK
            var pipeline = RenderPipelineManager.currentPipeline as UniversalRenderPipeline;
            IReadOnlyList<string> registered = pipeline != null ? pipeline.availableUpscalerNames : Array.Empty<string>();
            foreach (string name in registered)
            {
                if (name == Dlss && !(PluginLoaded("UnityEngine.NVIDIA.NVUnityPlugin", "UnityEngine.NVIDIAModule") && SystemInfo.graphicsDeviceVendor.ToLowerInvariant().Contains("nvidia"))) continue;
                if (name == Fsr2 && !PluginLoaded("UnityEngine.AMD.AMDUnityPlugin", "UnityEngine.AMDModule")) continue;
                if (name == Stp && !STP.IsSupported()) continue;
                list.Add(name);
            }
#else
            if (STP.IsSupported()) list.Add(Stp);
            list.Add(Fsr1);
#endif
            if (SystemInfo.supportsMotionVectors) list.Add(Taa);
            return list;
        }

        // 外掛的 IsLoaded()：找一次就記著（值是 null＝這個專案沒有那個模組）。設定頁每次重畫都會問可用的方法，不要每次都重找
        static readonly Dictionary<string, MethodInfo> s_pluginIsLoaded = new Dictionary<string, MethodInfo>();

        /// <summary>
        /// NVIDIA／AMD 的外掛有沒有載入（URP 自己也是問這個：DLSSIUpscaler、FSR2IUpscaler）。型別在內建模組的組件裡
        /// （UnityEngine.NVIDIAModule、UnityEngine.AMDModule），用名稱找、不直接引用；沒有那個模組時回傳 false。
        /// </summary>
        static bool PluginLoaded(string typeName, string assemblyName)
        {
            if (!s_pluginIsLoaded.TryGetValue(typeName, out MethodInfo isLoaded))
            {
                Type type = Type.GetType(typeName + ", " + assemblyName, false);
                isLoaded = type != null ? type.GetMethod("IsLoaded", BindingFlags.Static | BindingFlags.Public) : null;
                s_pluginIsLoaded[typeName] = isLoaded;
            }
            return isLoaded != null && (bool)isLoaded.Invoke(null, null);
        }

        static bool Contains(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == value) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Restore();
            AvailableOverride = null;
            VrActiveOverride = null;
        }

#if UNITY_EDITOR
        /// <summary>Editor：離開 Play Mode 時還原，不留下被改過的 URP Asset、鏡頭。</summary>
        [UnityEditor.InitializeOnLoadMethod]
        static void HookPlayMode()
        {
            UnityEditor.EditorApplication.playModeStateChanged += state =>
            {
                if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode) Restore();
            };
        }
#endif
    }
}
