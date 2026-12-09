using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Homebound.Runtime.Rendering;

namespace Homebound.Runtime.Settings
{
    /// <summary>設定的六大類：設定頁的六頁，也是 <see cref="GameSettings.Changed"/> 帶的參數（各系統只看自己關心的那一類）。</summary>
    public enum SettingsCategory
    {
        Audio,
        Display,
        Resolution,
        Effects,
        Language,
        Controls,
    }

    /// <summary>視窗模式。預設「無邊框視窗」：和專案 Player 設定的 fullscreenMode（FullScreenWindow）一樣。</summary>
    public enum WindowModeSetting
    {
        Fullscreen = 0,
        Borderless = 1,
        Windowed = 2,
    }

    /// <summary>陰影的距離。預設「中」＝桌面畫質（PC_RPAsset）原本的 50 公尺，不改設定時畫面和現在一樣。</summary>
    public enum ShadowDistanceSetting
    {
        Near = 0,
        Medium = 1,
        Far = 2,
    }

    /// <summary>
    /// 音量的五條。總音量（和靜音）直接作用在 AudioListener.volume（<see cref="SettingsRuntime"/>）；
    /// 環境聲、音效、介面聲、音樂由聲音系統（AudioService）照 <see cref="GameSettings.Volume01"/> 套用到各自的群組。
    /// </summary>
    public enum AudioChannel
    {
        Master,
        Ambience,
        Effects,
        Interface,
        Music,
    }

    /// <summary>實驗功能存下來的開關（id 對應 <see cref="ExperimentalFeatures"/> 的登記）。</summary>
    [Serializable]
    public sealed class ExperimentalSetting
    {
        public string id;
        public bool on;
    }

    /// <summary>
    /// 遊戲設定（選單的「遊戲設定」六頁）：一份可以序列化的資料＋預設值＋範圍檢查，存成
    /// <c>Application.persistentDataPath/settings.json</c>（和存檔分開）。
    /// <list type="bullet">
    /// <item>有版本號（<see cref="CurrentVersion"/>）。讀到不認識的欄位會略過；檔案壞掉、讀不懂時用預設值，不會當掉。</item>
    /// <item>改設定用 <see cref="Edit"/>：改完做範圍檢查、發 <see cref="Changed"/>（帶哪一類變了），各系統自己訂閱。離開設定頁時存檔（<see cref="Save"/>）。</item>
    /// <item><b>測試模式</b>（<see cref="TestMode"/>）：不讀寫真正的設定檔（只在記憶體裡用預設值；指定了 <see cref="PathOverride"/> 時讀寫那個暫存檔），
    /// 套用時也不改螢幕解析度、視窗模式、<c>AudioListener.volume</c> 和任何資產（見 <see cref="SettingsRuntime"/>）。
    /// PlayMode 測試的組件在跑測試前打開它（<c>GlobalTestSetup</c>）。</item>
    /// </list>
    /// 預設值都和現在的遊戲一樣（總音量 100、不限幀率、無邊框視窗、超解析度關、陰影 50 公尺…），不改設定時遊戲的行為不變。
    /// </summary>
    [Serializable]
    public sealed class GameSettings
    {
        /// <summary>
        /// 第 2 版（2026-12-09，多了音樂的音量 <see cref="musicVolume"/>）。第 1 版：第一版的設定。沒有版本號的檔當作第 0 版，一版一版升上來。
        /// </summary>
        public const int CurrentVersion = 2;
        public const string FileName = "settings.json";

        public const int VolumeMin = 0;
        public const int VolumeMax = 100;
        public const int VolumeStep = 5;
        public const int SensitivityMin = 20;
        public const int SensitivityMax = 300;
        public const int SensitivityStep = 10;
        public const int MaxResolution = 16384;
        public const string DefaultLanguage = "zh-TW";

        /// <summary>幀率上限的選項（0 ＝ 不限）。</summary>
        public static readonly int[] FrameRateChoices = { 0, 60, 90, 120, 144 };
        /// <summary>介面大小的選項（百分比）。</summary>
        public static readonly int[] UiScaleChoices = { 100, 125, 150 };
        /// <summary>VR 每次轉向的角度（度）。30 是 VR 玩家原本的固定值（VrPlayerRig.SnapTurnDegrees）。</summary>
        public static readonly int[] SnapTurnChoices = { 15, 30, 45, 60, 90 };
        /// <summary>陰影距離（公尺）：近、中、遠。中＝PC_RPAsset 原本的 50 公尺。</summary>
        public static readonly float[] ShadowDistanceMeters = { 25f, 50f, 100f };

        public int version = CurrentVersion;

        // ---- 音效（0–100）----
        /// <summary>
        /// 總音量預設 100：和現在一樣（AudioListener.volume 1）。另外四條是預設值的時候，聲音系統用的就是程式調好的混音
        /// （AudioService.Default*Volume），數字照比例放大縮小。音樂預設 60：背景音樂是襯底，不能蓋過環境聲和提示音。
        /// </summary>
        public int masterVolume = 100;
        public int ambienceVolume = 80;
        public int effectsVolume = 100;
        public int interfaceVolume = 80;
        public int musicVolume = DefaultMusicVolume;
        public bool muted;

        /// <summary>音樂的預設音量（第 2 版新加的；第 1 版的檔讀進來時補這個值）。</summary>
        public const int DefaultMusicVolume = 60;

        // ---- 顯示（只在建置版套用）----
        public WindowModeSetting windowMode = WindowModeSetting.Borderless;
        /// <summary>預設關：PC 畫質等級原本的 vSyncCount 是 0。</summary>
        public bool vSync;
        /// <summary>0 ＝ 不限（Application.targetFrameRate = -1，和現在一樣）。</summary>
        public int frameRateLimit;
        public int uiScalePercent = 100;

        // ---- 解析度（0 ＝ 照螢幕原本的解析度，不設定）----
        public int resolutionWidth;
        public int resolutionHeight;
        public int refreshNumerator;
        public int refreshDenominator;

        // ---- 特效 ----
        /// <summary>超解析度的檔位，用 <see cref="UpscalingMode"/> 的名稱存：之後多了檔位，舊的檔照樣讀得懂。</summary>
        // 2026-12-09 使用者決定：桌面的預設從 MSAA 4× 改成「原生解析度的抗鋸齒」（方法照優先順序自動挑，主線是 STP）；其他檔位都保留。
        // VR 時不套用（UpscalingSettings 自己擋，VR 維持 MSAA）；自動測試在測試模式，不會套用。
        public string upscalingMode = nameof(UpscalingMode.NativeAA);
        /// <summary>放大的方法（<see cref="UpscalingSettings.AvailableMethods"/> 的名稱）；空字串＝自動（照優先順序）。</summary>
        public string upscalingMethod = "";
        public bool postProcessing = true;
        public ShadowDistanceSetting shadowDistance = ShadowDistanceSetting.Medium;
        public List<ExperimentalSetting> experimental = new List<ExperimentalSetting>();

        // ---- 語言 ----
        public string language = DefaultLanguage;

        // ---- 操作 ----
        /// <summary>滑鼠靈敏度（百分比；100 ＝ DesktopInput 原本寫死的 0.12）。</summary>
        public int mouseSensitivity = 100;
        public bool invertY;
        /// <summary>VR 的平滑轉向（原本存在 VrComfort 的 PlayerPrefs，第一次讀設定時接過來，見 <see cref="VrComfortBridge"/>）。</summary>
        public bool vrSmoothTurn;
        public int vrSnapTurnDegrees = 30;
        /// <summary>VR 進場時走路速度用「快」（原本每次都從一般速度開始；左搖桿按下照樣可以切換）。</summary>
        public bool vrFastWalk;
        /// <summary>VR 的舊設定（VrComfort）已經接過來了。</summary>
        public bool vrComfortImported;

        // ================= 目前的設定、讀寫 =================

        static GameSettings s_current;
        static bool s_testMode;
        static string s_pathOverride;

        /// <summary>設定改了（帶哪一類）。各系統自己訂閱；遊戲開機時（不管從哪個場景）由 <see cref="SettingsRuntime"/> 全部套用一次。</summary>
        public static event Action<SettingsCategory> Changed;

        /// <summary>
        /// 測試模式：不讀寫真正的設定檔（只在記憶體裡用預設值，或讀寫 <see cref="PathOverride"/> 的暫存檔）；
        /// 不改螢幕解析度、視窗模式、AudioListener.volume、任何資產（只記錄，見 <see cref="SettingsRuntime.TestLog"/>）。
        /// 切換時丟掉目前的設定，下次用到時重新決定。
        /// </summary>
        public static bool TestMode
        {
            get => s_testMode;
            set
            {
                if (s_testMode == value) return;
                s_testMode = value;
                s_current = null;
                Dirty = false;
            }
        }

        /// <summary>測試用：設定之後讀寫這個路徑（暫存資料夾）。改了就丟掉目前的設定，下次用到時從這個路徑讀。</summary>
        public static string PathOverride
        {
            get => s_pathOverride;
            set
            {
                s_pathOverride = value;
                s_current = null;
                Dirty = false;
            }
        }

        /// <summary>真正的設定檔的位置（測試用來確認它沒有被建立或修改）。</summary>
        public static string RealFilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static string FilePath => !string.IsNullOrEmpty(s_pathOverride) ? s_pathOverride : RealFilePath;

        /// <summary>這次會不會讀寫檔案：平常會；測試模式時只有指定了 PathOverride 才會（暫存檔）。</summary>
        public static bool UsesFile => !s_testMode || !string.IsNullOrEmpty(s_pathOverride);

        /// <summary>有改過、還沒存檔（離開設定頁時存）。</summary>
        public static bool Dirty { get; private set; }

        /// <summary>最近一次讀檔遇到的問題（沒有問題是空字串）。</summary>
        public static string LastProblem { get; private set; } = string.Empty;

        /// <summary>這一份是從檔案讀來的（不是預設值）。</summary>
        public static bool LoadedFromFile { get; private set; }

        /// <summary>目前的設定（第一次用到時讀檔；測試模式沒有 PathOverride 時是記憶體裡的預設值）。</summary>
        public static GameSettings Current
        {
            get
            {
                if (s_current == null) s_current = LoadFromDisk();
                return s_current;
            }
        }

        /// <summary>丟掉記憶體裡的設定，重新讀一次（測試「重新載入後還在」用）。</summary>
        public static GameSettings Reload()
        {
            s_current = null;
            Dirty = false;
            return Current;
        }

        /// <summary>改目前的設定：改完做範圍檢查、記下「還沒存」、發 <see cref="Changed"/>。</summary>
        public static void Edit(SettingsCategory category, Action<GameSettings> change)
        {
            GameSettings settings = Current;
            change?.Invoke(settings);
            settings.Validate();
            Dirty = true;
            Notify(category);
        }

        /// <summary>這一類恢復預設值（設定頁的「恢復預設值」）。</summary>
        public static void ResetToDefaults(SettingsCategory category)
        {
            Edit(category, s => s.ResetCategory(category));
        }

        /// <summary>通知各系統某一類變了（不改值；例如開機時全部套用一次）。</summary>
        public static void Notify(SettingsCategory category)
        {
            Changed?.Invoke(category);
        }

        /// <summary>存檔（離開設定頁時）。測試模式沒有 PathOverride 時不寫任何檔案，回傳 true。寫入失敗回傳 false，原因在 Console。</summary>
        public static bool Save()
        {
            Dirty = false;
            if (!UsesFile) return true;
            string path = FilePath;
            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                // 先寫暫存檔再換名字：寫到一半當機也不會弄壞原本的設定檔
                string temp = path + ".tmp";
                File.WriteAllText(temp, Current.ToJson());
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"設定沒有存起來（{path}）：{e.Message}");
                return false;
            }
        }

        /// <summary>有改過才存。</summary>
        public static bool SaveIfDirty() => !Dirty || Save();

        static GameSettings LoadFromDisk()
        {
            LastProblem = string.Empty;
            LoadedFromFile = false;
            Dirty = false;
            if (!UsesFile) return new GameSettings();
            string path = FilePath;
            try
            {
                if (!File.Exists(path)) return new GameSettings();
                GameSettings loaded = FromJson(File.ReadAllText(path), out string problem);
                if (!string.IsNullOrEmpty(problem))
                {
                    LastProblem = problem;
                    Debug.LogWarning($"設定檔（{path}）{problem}：改用預設值");
                }
                else LoadedFromFile = true;
                return loaded;
            }
            catch (Exception e)
            {
                LastProblem = e.Message;
                Debug.LogWarning($"設定檔（{path}）讀不到：{e.Message}。改用預設值");
                return new GameSettings();
            }
        }

        /// <summary>
        /// 從 JSON 讀設定（純函式，EditMode 測試用）。不認識的欄位略過；缺的欄位用預設值；
        /// 讀不懂（不是 JSON、空的）時回傳預設值，problem 說明原因（沒有問題是 null）。之後做版本升級和範圍檢查。
        /// </summary>
        public static GameSettings FromJson(string json, out string problem)
        {
            problem = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                problem = "是空的";
                return new GameSettings();
            }
            // 檔案裡沒有版本號時維持 0（第 0 版）；音樂的音量先放一個不可能的值：讀完還是它，就是舊的檔沒有這個欄位（升級時補預設值）
            var settings = new GameSettings { version = 0, musicVolume = MissingValue };
            try
            {
                JsonUtility.FromJsonOverwrite(json, settings);
            }
            catch (Exception e)
            {
                problem = "讀不懂（" + e.Message + "）";
                return new GameSettings();
            }
            Upgrade(settings);
            settings.Validate();
            return settings;
        }

        public string ToJson() => JsonUtility.ToJson(this, true);

        /// <summary>
        /// 版本升級：一版一版往上升。比遊戲新的版本：認得的欄位照用（其他的 JsonUtility 本來就會略過），版本號改成目前的。
        /// </summary>
        /// <summary>讀檔時用來認出「檔案裡沒有這個欄位」的值。</summary>
        const int MissingValue = int.MinValue;

        static void Upgrade(GameSettings settings)
        {
            if (settings.version > CurrentVersion)
            {
                // 比遊戲新的檔：認得的欄位照用；沒有的欄位（不應該發生）用預設值
                if (settings.musicVolume == MissingValue) settings.musicVolume = DefaultMusicVolume;
                settings.version = CurrentVersion;
                return;
            }
            if (settings.version < 1)
            {
                // 第 0 版（沒有版本號的檔，開發途中的格式）：欄位和第 1 版相同，補上版本號；
                // 那時候還沒有「已經接過 VR 的舊設定」這個欄位，讓它照第一次讀設定時的規則接一次。
                settings.vrComfortImported = false;
                settings.version = 1;
            }
            if (settings.version == 1)
            {
                // 第 1 版 → 第 2 版：多了音樂的音量。舊的檔沒有這個欄位 → 用預設值（有的話照用：開發途中寫過的檔）
                if (settings.musicVolume == MissingValue) settings.musicVolume = DefaultMusicVolume;
                settings.version = 2;
            }
            if (settings.musicVolume == MissingValue) settings.musicVolume = DefaultMusicVolume;
            // 之後改格式時在這裡加：if (settings.version == 2) { ……; settings.version = 3; }
        }

        public GameSettings Clone()
        {
            GameSettings copy = FromJson(ToJson(), out _);
            return copy;
        }

        // ================= 範圍檢查、預設值 =================

        /// <summary>把每個值拉回合法的範圍（選項型的值改成最接近的選項）。有改到東西回傳 true。</summary>
        public bool Validate()
        {
            bool changed = false;
            masterVolume = Clamp(masterVolume, VolumeMin, VolumeMax, ref changed);
            ambienceVolume = Clamp(ambienceVolume, VolumeMin, VolumeMax, ref changed);
            effectsVolume = Clamp(effectsVolume, VolumeMin, VolumeMax, ref changed);
            interfaceVolume = Clamp(interfaceVolume, VolumeMin, VolumeMax, ref changed);
            musicVolume = Clamp(musicVolume, VolumeMin, VolumeMax, ref changed);

            if (!Enum.IsDefined(typeof(WindowModeSetting), windowMode))
            {
                windowMode = WindowModeSetting.Borderless;
                changed = true;
            }
            frameRateLimit = Nearest(FrameRateChoices, frameRateLimit, ref changed);
            uiScalePercent = Nearest(UiScaleChoices, uiScalePercent, ref changed);

            bool badResolution = resolutionWidth < 0 || resolutionHeight < 0 || (resolutionWidth == 0) != (resolutionHeight == 0)
                || resolutionWidth > MaxResolution || resolutionHeight > MaxResolution;
            if (badResolution)
            {
                resolutionWidth = resolutionHeight = 0;
                changed = true;
            }
            if (refreshNumerator < 0 || refreshDenominator < 0 || (refreshNumerator > 0 && refreshDenominator == 0) || resolutionWidth == 0)
            {
                if (refreshNumerator != 0 || refreshDenominator != 0) changed = true;
                refreshNumerator = refreshDenominator = 0;
            }

            if (string.IsNullOrEmpty(upscalingMode) || !Enum.TryParse(upscalingMode, false, out UpscalingMode parsed)
                || !Enum.IsDefined(typeof(UpscalingMode), parsed) || int.TryParse(upscalingMode, out _))
            {
                upscalingMode = nameof(UpscalingMode.Off);
                changed = true;
            }
            if (upscalingMethod == null)
            {
                upscalingMethod = "";
                changed = true;
            }
            if (!Enum.IsDefined(typeof(ShadowDistanceSetting), shadowDistance))
            {
                shadowDistance = ShadowDistanceSetting.Medium;
                changed = true;
            }
            if (experimental == null)
            {
                experimental = new List<ExperimentalSetting>();
                changed = true;
            }
            // 沒有 id 的、重複的（留最後一個）拿掉
            var seen = new HashSet<string>();
            for (int i = experimental.Count - 1; i >= 0; i--)
            {
                ExperimentalSetting e = experimental[i];
                if (e == null || string.IsNullOrEmpty(e.id) || !seen.Add(e.id))
                {
                    experimental.RemoveAt(i);
                    changed = true;
                }
            }

            if (string.IsNullOrEmpty(language) || !Menu.MenuStrings.HasLanguage(language))
            {
                language = DefaultLanguage;
                changed = true;
            }

            int sensitivity = Mathf.Clamp(mouseSensitivity, SensitivityMin, SensitivityMax);
            sensitivity = Mathf.RoundToInt(sensitivity / (float)SensitivityStep) * SensitivityStep;
            if (sensitivity != mouseSensitivity)
            {
                mouseSensitivity = sensitivity;
                changed = true;
            }
            vrSnapTurnDegrees = Nearest(SnapTurnChoices, vrSnapTurnDegrees, ref changed);
            if (version != CurrentVersion)
            {
                version = CurrentVersion;
                changed = true;
            }
            return changed;
        }

        /// <summary>某一類恢復預設值（不發事件；用 <see cref="ResetToDefaults"/>）。</summary>
        public void ResetCategory(SettingsCategory category)
        {
            var d = new GameSettings();
            switch (category)
            {
                case SettingsCategory.Audio:
                    masterVolume = d.masterVolume;
                    ambienceVolume = d.ambienceVolume;
                    effectsVolume = d.effectsVolume;
                    interfaceVolume = d.interfaceVolume;
                    musicVolume = d.musicVolume;
                    muted = d.muted;
                    break;
                case SettingsCategory.Display:
                    windowMode = d.windowMode;
                    vSync = d.vSync;
                    frameRateLimit = d.frameRateLimit;
                    uiScalePercent = d.uiScalePercent;
                    break;
                case SettingsCategory.Resolution:
                    resolutionWidth = resolutionHeight = 0;
                    refreshNumerator = refreshDenominator = 0;
                    break;
                case SettingsCategory.Effects:
                    upscalingMode = d.upscalingMode;
                    upscalingMethod = d.upscalingMethod;
                    postProcessing = d.postProcessing;
                    shadowDistance = d.shadowDistance;
                    // 實驗功能全部關掉（之後登記的功能照這份值套用）
                    foreach (ExperimentalSetting e in experimental) e.on = false;
                    break;
                case SettingsCategory.Language:
                    language = d.language;
                    break;
                case SettingsCategory.Controls:
                    mouseSensitivity = d.mouseSensitivity;
                    invertY = d.invertY;
                    vrSmoothTurn = d.vrSmoothTurn;
                    vrSnapTurnDegrees = d.vrSnapTurnDegrees;
                    vrFastWalk = d.vrFastWalk;
                    break;
            }
        }

        static int Clamp(int value, int min, int max, ref bool changed)
        {
            int clamped = Mathf.Clamp(value, min, max);
            if (clamped != value) changed = true;
            return clamped;
        }

        static int Nearest(int[] choices, int value, ref bool changed)
        {
            int best = choices[0];
            foreach (int c in choices)
                if (Math.Abs(c - value) < Math.Abs(best - value)) best = c;
            if (best != value) changed = true;
            return best;
        }

        // ================= 給各系統讀的值 =================

        /// <summary>
        /// 某一條音量的大小（0–1；靜音時 0）。總音量由 <see cref="SettingsRuntime"/> 直接放在 AudioListener.volume 上，
        /// 所以另外三條<b>不再乘總音量</b>：聲音系統給各音源用這個值就好，不要自己再乘一次總音量（會變成平方）。
        /// </summary>
        public float Volume01(AudioChannel channel)
        {
            if (muted) return 0f;
            return VolumeOf(channel) / 100f;
        }

        public int VolumeOf(AudioChannel channel)
        {
            switch (channel)
            {
                case AudioChannel.Ambience: return ambienceVolume;
                case AudioChannel.Effects: return effectsVolume;
                case AudioChannel.Interface: return interfaceVolume;
                case AudioChannel.Music: return musicVolume;
                default: return masterVolume;
            }
        }

        /// <summary>某一條音量的預設值（0–100）。</summary>
        public static int DefaultVolume(AudioChannel channel) => s_defaults.VolumeOf(channel);

        static readonly GameSettings s_defaults = new GameSettings();

        public void SetVolume(AudioChannel channel, int value)
        {
            switch (channel)
            {
                case AudioChannel.Ambience: ambienceVolume = value; break;
                case AudioChannel.Effects: effectsVolume = value; break;
                case AudioChannel.Interface: interfaceVolume = value; break;
                case AudioChannel.Music: musicVolume = value; break;
                default: masterVolume = value; break;
            }
        }

        /// <summary>滑鼠轉頭的倍率（1 ＝ 原本的靈敏度）。</summary>
        public float MouseSensitivityScale => mouseSensitivity / 100f;

        /// <summary>介面大小的倍率（1、1.25、1.5）。</summary>
        public float UiScale => uiScalePercent / 100f;

        public float ShadowDistanceInMeters => ShadowDistanceMeters[Mathf.Clamp((int)shadowDistance, 0, ShadowDistanceMeters.Length - 1)];

        public UpscalingMode UpscalingModeValue =>
            Enum.TryParse(upscalingMode, false, out UpscalingMode mode) && Enum.IsDefined(typeof(UpscalingMode), mode) ? mode : UpscalingMode.Off;

        public FullScreenMode FullScreenModeValue
        {
            get
            {
                switch (windowMode)
                {
                    case WindowModeSetting.Fullscreen: return FullScreenMode.ExclusiveFullScreen;
                    case WindowModeSetting.Windowed: return FullScreenMode.Windowed;
                    default: return FullScreenMode.FullScreenWindow;
                }
            }
        }

        /// <summary>有指定解析度（不是「照螢幕原本的」）。</summary>
        public bool HasResolution => resolutionWidth > 0 && resolutionHeight > 0;

        /// <summary>某個實驗功能存下來的開關；沒存過回傳 null。</summary>
        public bool? ExperimentalValue(string id)
        {
            if (experimental == null) return null;
            foreach (ExperimentalSetting e in experimental)
                if (e != null && e.id == id) return e.on;
            return null;
        }

        public void SetExperimental(string id, bool on)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (experimental == null) experimental = new List<ExperimentalSetting>();
            foreach (ExperimentalSetting e in experimental)
            {
                if (e == null || e.id != id) continue;
                e.on = on;
                return;
            }
            experimental.Add(new ExperimentalSetting { id = id, on = on });
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // 每次進 Play Mode 都清掉（關掉「重新載入程式」時靜態欄位會留著）
            s_current = null;
            s_testMode = false;
            s_pathOverride = null;
            Dirty = false;
            LastProblem = string.Empty;
            LoadedFromFile = false;
            Changed = null;
        }
    }
}
