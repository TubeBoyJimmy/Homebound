using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Homebound.Runtime.Rendering;

namespace Homebound.Runtime.Settings
{
    /// <summary>設定實際作用的地方：引擎、螢幕、喇叭、URP 資產。測試模式時換成只記錄的版本（<see cref="RecordingSettingsTarget"/>）。</summary>
    public interface ISettingsTarget
    {
        void SetMasterVolume(float volume01);
        void SetWindowMode(FullScreenMode mode);
        void SetResolution(int width, int height, FullScreenMode mode, RefreshRate refresh);
        void SetVSync(bool on);
        void SetTargetFrameRate(int framesPerSecond);
        void SetShadowDistance(float meters);
        /// <summary>超解析度（<see cref="UpscalingSettings.Apply"/>；VR 時它自己會擋）。回傳有沒有套用。</summary>
        bool SetUpscaling(UpscalingMode mode, string method);
        void SetPostProcessing(Camera camera, bool on);
    }

    /// <summary>
    /// 測試模式用：不碰引擎，只把「本來會做什麼」記下來（<see cref="Log"/>）。
    /// 測試看這份紀錄確認設定有被套用、套用了什麼值。
    /// </summary>
    public sealed class RecordingSettingsTarget : ISettingsTarget
    {
        public readonly List<string> Log = new List<string>();

        public void SetMasterVolume(float volume01) => Log.Add($"volume={volume01:0.00}");
        public void SetWindowMode(FullScreenMode mode) => Log.Add($"window={mode}");
        public void SetResolution(int width, int height, FullScreenMode mode, RefreshRate refresh) =>
            Log.Add($"resolution={width}x{height}@{refresh.value:0.##}/{mode}");
        public void SetVSync(bool on) => Log.Add($"vsync={(on ? 1 : 0)}");
        public void SetTargetFrameRate(int framesPerSecond) => Log.Add($"fps={framesPerSecond}");
        public void SetShadowDistance(float meters) => Log.Add($"shadow={meters:0}");

        public bool SetUpscaling(UpscalingMode mode, string method)
        {
            Log.Add($"upscaling={mode}/{(string.IsNullOrEmpty(method) ? "auto" : method)}");
            return true;
        }

        // 鏡頭的後製開關不是資產、也不會動到這台電腦：測試模式照樣真的套用（才看得到效果），另外記一筆
        public void SetPostProcessing(Camera camera, bool on)
        {
            if (camera == null) return;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = on;
            Log.Add($"post={(on ? 1 : 0)}");
        }

        /// <summary>最後一筆以 prefix 開頭的紀錄（沒有就是 null）。</summary>
        public string Last(string prefix)
        {
            for (int i = Log.Count - 1; i >= 0; i--)
                if (Log[i].StartsWith(prefix)) return Log[i];
            return null;
        }
    }

    /// <summary>真的套用到引擎。Editor 裡改到的全域值（音量、URP 資產的陰影距離）離開 Play Mode 時還原。</summary>
    sealed class EngineSettingsTarget : ISettingsTarget
    {
        public void SetMasterVolume(float volume01)
        {
            SettingsRuntime.RememberOriginalVolume();
            AudioListener.volume = volume01;
        }

        public void SetWindowMode(FullScreenMode mode)
        {
            if (Screen.fullScreenMode != mode) Screen.fullScreenMode = mode;
        }

        public void SetResolution(int width, int height, FullScreenMode mode, RefreshRate refresh)
        {
            // 每個場景開機都會全部套用一次：已經是這個解析度就不重設（全螢幕時重設會閃一下）
            bool sameSize = Screen.width == width && Screen.height == height && Screen.fullScreenMode == mode;
            bool sameRefresh = refresh.denominator == 0 || System.Math.Abs(Screen.currentResolution.refreshRateRatio.value - refresh.value) < 0.01;
            if (sameSize && sameRefresh) return;
            Screen.SetResolution(width, height, mode, refresh);
        }

        public void SetVSync(bool on) => QualitySettings.vSyncCount = on ? 1 : 0;

        public void SetTargetFrameRate(int framesPerSecond) => Application.targetFrameRate = framesPerSecond;

        public void SetShadowDistance(float meters)
        {
            UniversalRenderPipelineAsset asset = SettingsRuntime.PcAsset();
            if (asset == null) return;
            SettingsRuntime.RememberOriginalShadow(asset);
            if (!Mathf.Approximately(asset.shadowDistance, meters)) asset.shadowDistance = meters;
        }

        public bool SetUpscaling(UpscalingMode mode, string method)
        {
            if (mode == UpscalingMode.Off)
            {
                if (UpscalingSettings.Current != UpscalingMode.Off) UpscalingSettings.Restore();
                return true;
            }
            if (UpscalingSettings.Current == mode && (string.IsNullOrEmpty(method) || UpscalingSettings.ActiveMethod == method)) return true;
            // 指定的方法這台機器沒有時，改用自動（照優先順序）
            if (!string.IsNullOrEmpty(method) && !UpscalingSettings.AvailableMethods().Contains(method)) method = "";
            return UpscalingSettings.Apply(mode, method);
        }

        public void SetPostProcessing(Camera camera, bool on)
        {
            if (camera == null) return;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            if (data.renderPostProcessing != on) data.renderPostProcessing = on;
        }
    }

    /// <summary>
    /// 把 <see cref="GameSettings"/> 套用到遊戲：每個場景的根物件（GameRoot、標題的 TitleRoot）開機時加上這個元件，全部套用一次，
    /// 之後訂閱 <see cref="GameSettings.Changed"/>，改了哪一類就套用哪一類。
    /// <list type="bullet">
    /// <item>音效：總音量、靜音 → AudioListener.volume。環境聲、音效、介面聲只存值、發事件（聲音系統合併時接）。</item>
    /// <item>顯示、解析度：<b>只在建置版套用</b>（Editor 裡可以操作、會存，但不改 Editor 的視窗）。</item>
    /// <item>特效：超解析度（<see cref="UpscalingSettings"/>，VR 時它自己會擋）、鏡頭的後製開關（換了鏡頭會再套用一次）、
    /// 陰影距離（只動桌面畫質 PC_RPAsset；Editor 離開 Play Mode 時還原，不會把 .asset 存成改過的樣子）。</item>
    /// <item>語言、操作：各系統用到時直接讀（選單的字串表、DesktopInput 的靈敏度、VR 選單的轉向）。</item>
    /// <item><b>測試模式</b>：換成 <see cref="RecordingSettingsTarget"/>，只記錄、不改螢幕、喇叭和資產。</item>
    /// </list>
    /// </summary>
    public sealed class SettingsRuntime : MonoBehaviour
    {
        static readonly SettingsCategory[] AllCategories =
        {
            SettingsCategory.Audio, SettingsCategory.Display, SettingsCategory.Resolution,
            SettingsCategory.Effects, SettingsCategory.Language, SettingsCategory.Controls,
        };

        static RecordingSettingsTarget s_testLog = new RecordingSettingsTarget();
        static readonly EngineSettingsTarget s_engine = new EngineSettingsTarget();

        /// <summary>測試模式的紀錄（每次打開測試模式不會自動清；測試自己 Clear）。</summary>
        public static RecordingSettingsTarget TestLog => s_testLog;

        /// <summary>【可注入】測試用的目標；null 時：測試模式用 <see cref="TestLog"/>，平常用真的引擎。</summary>
        public static ISettingsTarget TargetOverride;

        /// <summary>現在用哪一個目標。</summary>
        public static ISettingsTarget Target => TargetOverride ?? (GameSettings.TestMode ? s_testLog : (ISettingsTarget)s_engine);

        /// <summary>顯示、解析度這兩頁現在會不會真的套用：建置版會；Editor 不會（測試模式只記錄，照樣算「會」）。</summary>
        public static bool AppliesDisplay => !Application.isEditor || GameSettings.TestMode || TargetOverride != null;

        /// <summary>目前場景裡的實例（GameRoot 或標題的根物件上）。</summary>
        public static SettingsRuntime Instance { get; private set; }

        Camera _camera;
        // 超解析度套不上去時再試幾次（開機的頭幾幀管線還沒建好、放大器的清單還是空的：有放大器架構時 DLSS、FSR2 要等管線建好才列得出來）
        const int UpscalingRetries = 20;
        const float UpscalingRetryInterval = 0.5f;
        int _upscalingRetriesLeft;
        float _nextUpscalingRetry;

        /// <summary>在場景的根物件上加這個元件（已經有就不加），全部套用一次。</summary>
        public static SettingsRuntime EnsureOn(GameObject host)
        {
            SettingsRuntime runtime = host.GetComponent<SettingsRuntime>();
            if (runtime == null) runtime = host.AddComponent<SettingsRuntime>();
            return runtime;
        }

        void OnEnable()
        {
            Instance = this;
            GameSettings.Changed += Apply;
            VrComfortBridge.ImportOnce();
            foreach (SettingsCategory category in AllCategories) Apply(category);
        }

        void OnDisable()
        {
            GameSettings.Changed -= Apply;
            if (Instance == this) Instance = null;
        }

        void LateUpdate()
        {
            // 換了鏡頭（桌面 ⇄ VR）：特效那一類再套用一次（後製開關套到新的鏡頭；超解析度在 VR 時不作用，回到桌面要補回來）
            Camera main = Camera.main;
            if (main != _camera)
            {
                _camera = main;
                if (main != null) Apply(SettingsCategory.Effects);
            }
            if (_upscalingRetriesLeft > 0 && Time.unscaledTime >= _nextUpscalingRetry)
            {
                _nextUpscalingRetry = Time.unscaledTime + UpscalingRetryInterval;
                GameSettings s = GameSettings.Current;
                if (s.UpscalingModeValue == UpscalingMode.Off || UpscalingSettings.IsVrActive) _upscalingRetriesLeft = 0;
                else _upscalingRetriesLeft = Target.SetUpscaling(s.UpscalingModeValue, s.upscalingMethod) ? 0 : _upscalingRetriesLeft - 1;
            }
        }

        /// <summary>套用某一類。</summary>
        public void Apply(SettingsCategory category)
        {
            GameSettings s = GameSettings.Current;
            ISettingsTarget target = Target;
            switch (category)
            {
                case SettingsCategory.Audio:
                    target.SetMasterVolume(s.Volume01(AudioChannel.Master));
                    break;
                case SettingsCategory.Display:
                    if (!AppliesDisplay) break;
                    target.SetWindowMode(s.FullScreenModeValue);
                    target.SetVSync(s.vSync);
                    target.SetTargetFrameRate(s.frameRateLimit > 0 ? s.frameRateLimit : -1);
                    break;
                case SettingsCategory.Resolution:
                    if (!AppliesDisplay) break;
                    if (s.HasResolution)
                    {
                        var refresh = new RefreshRate { numerator = (uint)s.refreshNumerator, denominator = (uint)s.refreshDenominator };
                        target.SetResolution(s.resolutionWidth, s.resolutionHeight, s.FullScreenModeValue, refresh);
                        s_explicitResolution = true;
                    }
                    else if (s_explicitResolution)
                    {
                        // 改回「照螢幕原本的解析度」（恢復預設值、15 秒沒確認而還原）：換回這個螢幕的原生解析度
                        target.SetResolution(Display.main.systemWidth, Display.main.systemHeight, s.FullScreenModeValue, default);
                        s_explicitResolution = false;
                    }
                    break;
                case SettingsCategory.Effects:
                    // 套不上去就過一會兒再試（LateUpdate）；設定是「關」時不用
                    _upscalingRetriesLeft = target.SetUpscaling(s.UpscalingModeValue, s.upscalingMethod) || s.UpscalingModeValue == UpscalingMode.Off
                        ? 0 : UpscalingRetries;
                    _nextUpscalingRetry = Time.unscaledTime + UpscalingRetryInterval;
                    target.SetShadowDistance(s.ShadowDistanceInMeters);
                    Camera main = Camera.main;
                    if (main != null) target.SetPostProcessing(main, s.postProcessing);
                    ExperimentalFeatures.ApplySaved();
                    break;
            }
        }

        /// <summary>桌面畫質的 URP 資產（和 UpscalingSettings 動的是同一份）；現在用的不是它時回傳 null（VR、低畫質不動）。</summary>
        internal static UniversalRenderPipelineAsset PcAsset()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            return asset != null && asset.name == UpscalingSettings.PcAssetName ? asset : null;
        }

        // ---- Editor 裡改到的全域值：記下原值，離開 Play Mode 時還原 ----

        /// <summary>這次開遊戲有套用過指定的解析度（改回「照螢幕原本的」時才需要換回原生解析度）。</summary>
        static bool s_explicitResolution;
        static bool s_volumeSaved;
        static float s_originalVolume = 1f;
        static UniversalRenderPipelineAsset s_shadowAsset;
        static float s_originalShadow;

        internal static void RememberOriginalVolume()
        {
            if (s_volumeSaved) return;
            s_volumeSaved = true;
            s_originalVolume = AudioListener.volume;
        }

        internal static void RememberOriginalShadow(UniversalRenderPipelineAsset asset)
        {
            if (s_shadowAsset != null) return;
            s_shadowAsset = asset;
            s_originalShadow = asset.shadowDistance;
        }

        /// <summary>還原改過的全域值（音量、陰影距離）。Editor 離開 Play Mode 時自動呼叫。</summary>
        public static void RestoreGlobals()
        {
            if (s_volumeSaved) AudioListener.volume = s_originalVolume;
            s_volumeSaved = false;
            if (s_shadowAsset != null) s_shadowAsset.shadowDistance = s_originalShadow;
            s_shadowAsset = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            TargetOverride = null;
            Instance = null;
            s_testLog = new RecordingSettingsTarget();
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void HookPlayMode()
        {
            UnityEditor.EditorApplication.playModeStateChanged += state =>
            {
                if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode) RestoreGlobals();
            };
        }
#endif
    }
}
