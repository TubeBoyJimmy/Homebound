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
    /// 超解析度（用比較低的解析度算圖、再放大成畫面的大小）的開關：只動桌面那一組設定（<see cref="PcAssetName"/>），VR 時不動作。
    /// <para>
    /// 預設是「關」：沒有呼叫 <see cref="Apply"/> 的時候，畫面和現在完全一樣（原生解析度、MSAA 4×）。
    /// 打開時：照優先順序（<see cref="Priority"/>：DLSS → FSR2 → STP → FSR 1.0）選這台機器可用的第一個，設定算圖比例（<see cref="RenderScaleFor"/>）、
    /// 放大的方法；時間累積的方法（DLSS、FSR2、STP）要關掉 MSAA（URP 的 TAA 架構要求 msaaSamples == 1），所以一起關，<see cref="Restore"/> 時還原。
    /// </para>
    /// <para>
    /// DLSS、FSR2 要專案加上 NVIDIA／AMD 的內建模組（Packages/manifest.json 的 com.unity.modules.nvidia、com.unity.modules.amd）和
    /// Player 的 Scripting Define Symbols <c>ENABLE_UPSCALER_FRAMEWORK</c>；沒有的時候這裡只會選到 STP、FSR 1.0（URP 本來就有）。
    /// 這個檔案不直接引用 NVIDIA／AMD 的型別（用字串名稱和反射），有沒有那些模組都編得過。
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

        /// <summary>選放大方法的優先順序：DLSS → FSR2 → STP → FSR 1.0（沒有就略過）。</summary>
        public static readonly string[] Priority = { Dlss, Fsr2, Stp, Fsr1 };

        /// <summary>只作用在這個 URP Asset（桌面的畫質）；VR／低畫質用的 Mobile_RPAsset 不動。</summary>
        public const string PcAssetName = "PC_RPAsset";

        /// <summary>【可注入】這台機器可用的放大方法（測試用假的清單）。null 時用實際的（<see cref="DetectAvailable"/>）。</summary>
        public static Func<IReadOnlyList<string>> AvailableOverride;
        /// <summary>【可注入】現在是不是在 VR（測試用）。null 時看 <see cref="XRSettings.isDeviceActive"/>。</summary>
        public static Func<bool> VrActiveOverride;

        /// <summary>現在的模式（沒呼叫過 Apply 是 Off）。</summary>
        public static UpscalingMode Current { get; private set; } = UpscalingMode.Off;
        /// <summary>現在用的放大方法（Off 時是空字串）。</summary>
        public static string ActiveMethod { get; private set; } = "";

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

        /// <summary>每個模式的算圖比例（寬、高各乘這個數）：品質 0.77、平衡 0.67、效能 0.5。</summary>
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
        public static bool IsTemporal(string method) => method == Dlss || method == Fsr2 || method == Stp;

        public static bool IsVrActive => VrActiveOverride != null ? VrActiveOverride() : XRSettings.isDeviceActive;

        /// <summary>這台機器可用的方法，照 <see cref="Priority"/> 排好。</summary>
        public static List<string> AvailableMethods()
        {
            IReadOnlyList<string> available = AvailableOverride != null ? AvailableOverride() : DetectAvailable();
            var list = new List<string>();
            foreach (string method in Priority)
                if (available != null && Contains(available, method)) list.Add(method);
            return list;
        }

        /// <summary>依模式選方法：可用清單的第一個（Off 或沒有可用的方法時回傳空字串）。</summary>
        public static string ChooseMethod(UpscalingMode mode)
        {
            if (mode == UpscalingMode.Off) return "";
            List<string> methods = AvailableMethods();
            return methods.Count > 0 ? methods[0] : "";
        }

        /// <summary>
        /// 套用一個模式；Off 等於 <see cref="Restore"/>。VR 時、目前的 URP Asset 不是桌面那一組時不動作（回傳 false）。
        /// method 不是空字串時指定方法（量測、比較用；不在可用清單裡就回傳 false）。
        /// </summary>
        public static bool Apply(UpscalingMode mode, string method = "")
        {
            if (mode == UpscalingMode.Off)
            {
                Restore();
                return true;
            }
            if (IsVrActive) return false;
            UniversalRenderPipelineAsset asset = PcAsset();
            if (asset == null) return false;
            if (string.IsNullOrEmpty(method)) method = ChooseMethod(mode);
            else if (!AvailableMethods().Contains(method)) return false;
            if (string.IsNullOrEmpty(method)) return false;

            Save(asset);
            asset.renderScale = RenderScaleFor(mode);
            // 時間累積的方法關 MSAA；只在空間上放大的（FSR 1.0）用原本的 MSAA（之前套用過別的方法也一樣）
            asset.msaaSampleCount = IsTemporal(method) ? 1 : s_msaa;
            SetMethod(asset, method, mode);
            Current = mode;
            ActiveMethod = method;
            return true;
        }

        /// <summary>還原成打開之前的設定（沒打開過就什麼都不做）。</summary>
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
            asset.upscalerName = method;
            // DLSS、FSR2 用它們自己的品質模式（算圖解析度由放大器決定：DLSS 的品質／平衡／效能約 0.67／0.58／0.5、FSR2 約 0.67／0.59／0.5）。
            // 設定存在 PC_RPAsset 的子資產（UpscalerOptions）裡：要先在 Inspector 打開一次 PC_RPAsset（URP 會自動建），沒有時用預設的品質模式。
            UpscalerOptions options = asset.GetUpscalerOptions(method);
            if (options != null && (method == Dlss || method == Fsr2))
            {
                if (!s_savedOptions.ContainsKey(options)) s_savedOptions[options] = (options.resolutionMode, GetQuality(options));
                options.resolutionMode = UpscalerResolutionMode.QualityMode;
                SetQualityByReflection(options, mode);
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

        /// <summary>DLSS 的 dlssQualityMode、FSR2 的 fsr2QualityMode（列舉，用名稱設；型別在 NVIDIA／AMD 的模組裡，不直接引用）。</summary>
        static void SetQualityByReflection(UpscalerOptions options, UpscalingMode mode)
        {
            if (options == null) return;
            foreach (string property in QualityProperties)
            {
                PropertyInfo info = options.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public);
                if (info == null || !info.PropertyType.IsEnum || !info.CanWrite) continue;
                string[] wanted = mode == UpscalingMode.Quality ? new[] { "MaximumQuality", "MaxQuality", "Quality" }
                    : mode == UpscalingMode.Balanced ? new[] { "Balanced" }
                    : new[] { "MaximumPerformance", "MaxPerformance", "Performance" };
                foreach (string name in wanted)
                {
                    if (!Enum.IsDefined(info.PropertyType, name)) continue;
                    info.SetValue(options, Enum.Parse(info.PropertyType, name));
                    break;
                }
            }
        }
#endif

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

        /// <summary>目前的管線是桌面那一組（名稱是 <see cref="PcAssetName"/>）才回傳。</summary>
        static UniversalRenderPipelineAsset PcAsset()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            return asset != null && asset.name == PcAssetName ? asset : null;
        }

        /// <summary>
        /// 實際可用的方法：URP 註冊了這個名稱，而且（DLSS）NVIDIA 的外掛載入了、顯示卡是 NVIDIA；（FSR2）AMD 的外掛載入了。
        /// 沒有放大器架構（ENABLE_UPSCALER_FRAMEWORK）時只有 URP 本來就有的 STP、FSR 1.0。
        /// </summary>
        public static IReadOnlyList<string> DetectAvailable()
        {
            var list = new List<string>();
#if ENABLE_UPSCALER_FRAMEWORK
            var pipeline = RenderPipelineManager.currentPipeline as UniversalRenderPipeline;
            IReadOnlyList<string> registered = pipeline != null ? pipeline.availableUpscalerNames : Array.Empty<string>();
            foreach (string name in registered)
            {
                if (name == Dlss && !(PluginLoaded("UnityEngine.NVIDIA.NVUnityPlugin") && SystemInfo.graphicsDeviceVendor.ToLowerInvariant().Contains("nvidia"))) continue;
                if (name == Fsr2 && !PluginLoaded("UnityEngine.AMD.AMDUnityPlugin")) continue;
                list.Add(name);
            }
#else
            list.Add(Stp);
            list.Add(Fsr1);
#endif
            return list;
        }

        /// <summary>NVIDIA／AMD 的外掛有沒有載入（型別在內建模組裡，用反射找，沒有那個模組時回傳 false）。</summary>
        static bool PluginLoaded(string typeName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(typeName, false);
                if (type == null) continue;
                MethodInfo isLoaded = type.GetMethod("IsLoaded", BindingFlags.Static | BindingFlags.Public);
                return isLoaded != null && (bool)isLoaded.Invoke(null, null);
            }
            return false;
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
        /// <summary>Editor：離開 Play Mode 時還原，不留下被改過的 URP Asset。</summary>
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
