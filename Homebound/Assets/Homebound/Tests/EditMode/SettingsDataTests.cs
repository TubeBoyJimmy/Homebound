using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Rendering;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 遊戲設定的資料（GameSettings）：預設值和現在的遊戲一樣、範圍檢查、存檔再讀回來一樣、壞掉的檔和不認識的欄位不會當掉、版本升級、
    /// 恢復預設值只動那一類、測試模式不碰真正的設定檔。
    /// 每個測試都在測試模式、讀寫暫存資料夾的檔案（【自動測試】）。
    /// </summary>
    public class SettingsDataTests
    {
        string _folder;
        string _path;
        bool _testModeBefore;

        [SetUp]
        public void SetUp()
        {
            _testModeBefore = GameSettings.TestMode;
            GameSettings.TestMode = true;
            _folder = Path.Combine(Path.GetTempPath(), "hb-settings-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, GameSettings.FileName);
            GameSettings.PathOverride = _path;
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.PathOverride = null;
            GameSettings.TestMode = _testModeBefore;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public void Defaults_KeepTheGameAsItIsToday()
        {
            var d = new GameSettings();
            Assert.AreEqual(GameSettings.CurrentVersion, d.version);
            Assert.AreEqual(WindowModeSetting.Borderless, d.windowMode, "Player 設定的 fullscreenMode 是無邊框視窗");
            Assert.AreEqual(FullScreenMode.FullScreenWindow, d.FullScreenModeValue);
            Assert.IsFalse(d.vSync, "PC 畫質等級原本的 vSyncCount 是 0");
            Assert.AreEqual(0, d.frameRateLimit, "幀率不限（targetFrameRate -1）");
            Assert.AreEqual(100, d.uiScalePercent);
            Assert.IsFalse(d.HasResolution, "照螢幕原本的解析度");
            Assert.AreEqual(UpscalingMode.NativeAA, d.UpscalingModeValue, "預設是原生解析度的抗鋸齒（2026-12-09 使用者決定；UpscalingSettings 本身沒有人呼叫時仍然是關）");
            Assert.AreEqual("", d.upscalingMethod);
            Assert.IsTrue(d.postProcessing, "鏡頭原本就開著後製");
            Assert.AreEqual(ShadowDistanceSetting.Medium, d.shadowDistance);
            Assert.AreEqual(50f, d.ShadowDistanceInMeters, 1e-4f, "中＝PC_RPAsset 原本的 50 公尺");
            Assert.AreEqual("zh-TW", d.language);
            Assert.AreEqual(100, d.mouseSensitivity);
            Assert.AreEqual(1f, d.MouseSensitivityScale, 1e-6f, "靈敏度 100% ＝ DesktopInput 原本的 0.12");
            Assert.IsFalse(d.invertY);
            Assert.AreEqual(30, d.vrSnapTurnDegrees, "VR 原本每次轉 30 度（VrPlayerRig.SnapTurnDegrees）");
            Assert.IsFalse(d.vrSmoothTurn);
            Assert.IsFalse(d.vrFastWalk, "VR 原本每次都從一般速度開始");
            Assert.IsFalse(d.muted);
            Assert.AreEqual(100, d.masterVolume, "總音量 100：和現在一樣（AudioListener.volume 1）");
            Assert.IsFalse(d.Validate(), "預設值本身就在範圍裡");
        }

        [Test]
        public void Validate_PullsEveryValueBackIntoRange()
        {
            var s = new GameSettings
            {
                masterVolume = -5,
                ambienceVolume = 150,
                effectsVolume = 101,
                interfaceVolume = -1,
                windowMode = (WindowModeSetting)9,
                frameRateLimit = 100,
                uiScalePercent = 130,
                resolutionWidth = 1920,
                resolutionHeight = 0,
                refreshNumerator = -3,
                upscalingMode = "Ultra",
                upscalingMethod = null,
                shadowDistance = (ShadowDistanceSetting)7,
                language = "xx",
                mouseSensitivity = 999,
                vrSnapTurnDegrees = 40,
                experimental = null,
            };
            Assert.IsTrue(s.Validate());
            Assert.AreEqual(0, s.masterVolume);
            Assert.AreEqual(100, s.ambienceVolume);
            Assert.AreEqual(100, s.effectsVolume);
            Assert.AreEqual(0, s.interfaceVolume);
            Assert.AreEqual(WindowModeSetting.Borderless, s.windowMode);
            Assert.AreEqual(90, s.frameRateLimit, "選項裡最接近的");
            Assert.AreEqual(125, s.uiScalePercent);
            Assert.IsFalse(s.HasResolution, "只有寬沒有高：改回照螢幕原本的");
            Assert.AreEqual(0, s.refreshNumerator);
            Assert.AreEqual("Off", s.upscalingMode);
            Assert.AreEqual("", s.upscalingMethod);
            Assert.AreEqual(ShadowDistanceSetting.Medium, s.shadowDistance);
            Assert.AreEqual("zh-TW", s.language, "沒有字串表的語言改回預設");
            Assert.AreEqual(GameSettings.SensitivityMax, s.mouseSensitivity);
            Assert.AreEqual(45, s.vrSnapTurnDegrees);
            Assert.IsNotNull(s.experimental);

            s.mouseSensitivity = 3;
            s.upscalingMode = "2";
            s.Validate();
            Assert.AreEqual(GameSettings.SensitivityMin, s.mouseSensitivity);
            Assert.AreEqual("Off", s.upscalingMode, "數字寫的檔位不算（用名稱存）");
            s.mouseSensitivity = 104;
            s.Validate();
            Assert.AreEqual(100, s.mouseSensitivity, "靈敏度照 10 一格");
        }

        [Test]
        public void Validate_DropsBrokenAndDuplicateExperimentalEntries()
        {
            var s = new GameSettings();
            s.experimental.Add(new ExperimentalSetting { id = "rt", on = false });
            s.experimental.Add(null);
            s.experimental.Add(new ExperimentalSetting { id = "", on = true });
            s.experimental.Add(new ExperimentalSetting { id = "rt", on = true });
            s.Validate();
            Assert.AreEqual(1, s.experimental.Count);
            Assert.AreEqual(true, s.ExperimentalValue("rt"), "重複的留最後一個");
        }

        [Test]
        public void SaveThenReload_KeepsEveryValue()
        {
            GameSettings.Edit(SettingsCategory.Audio, s =>
            {
                s.masterVolume = 35;
                s.ambienceVolume = 60;
                s.effectsVolume = 45;
                s.interfaceVolume = 20;
                s.muted = true;
            });
            GameSettings.Edit(SettingsCategory.Display, s =>
            {
                s.windowMode = WindowModeSetting.Windowed;
                s.vSync = true;
                s.frameRateLimit = 144;
                s.uiScalePercent = 150;
            });
            GameSettings.Edit(SettingsCategory.Resolution, s =>
            {
                s.resolutionWidth = 2560;
                s.resolutionHeight = 1440;
                s.refreshNumerator = 143970;
                s.refreshDenominator = 1000;
            });
            GameSettings.Edit(SettingsCategory.Effects, s =>
            {
                s.upscalingMode = "Balanced";
                s.upscalingMethod = UpscalingSettings.Stp;
                s.postProcessing = false;
                s.shadowDistance = ShadowDistanceSetting.Far;
                s.SetExperimental("rt", true);
            });
            GameSettings.Edit(SettingsCategory.Language, s => s.language = "en");
            GameSettings.Edit(SettingsCategory.Controls, s =>
            {
                s.mouseSensitivity = 170;
                s.invertY = true;
                s.vrSmoothTurn = true;
                s.vrSnapTurnDegrees = 60;
                s.vrFastWalk = true;
            });
            Assert.IsTrue(GameSettings.Dirty);
            Assert.IsTrue(GameSettings.Save());
            Assert.IsTrue(File.Exists(_path), "存到暫存的路徑");
            Assert.IsFalse(GameSettings.Dirty);

            GameSettings r = GameSettings.Reload();
            Assert.IsTrue(GameSettings.LoadedFromFile);
            Assert.AreEqual(35, r.masterVolume);
            Assert.AreEqual(60, r.ambienceVolume);
            Assert.AreEqual(45, r.effectsVolume);
            Assert.AreEqual(20, r.interfaceVolume);
            Assert.IsTrue(r.muted);
            Assert.AreEqual(WindowModeSetting.Windowed, r.windowMode);
            Assert.IsTrue(r.vSync);
            Assert.AreEqual(144, r.frameRateLimit);
            Assert.AreEqual(150, r.uiScalePercent);
            Assert.AreEqual(2560, r.resolutionWidth);
            Assert.AreEqual(1440, r.resolutionHeight);
            Assert.AreEqual(143970, r.refreshNumerator);
            Assert.AreEqual(1000, r.refreshDenominator);
            Assert.AreEqual(UpscalingMode.Balanced, r.UpscalingModeValue);
            Assert.AreEqual(UpscalingSettings.Stp, r.upscalingMethod);
            Assert.IsFalse(r.postProcessing);
            Assert.AreEqual(ShadowDistanceSetting.Far, r.shadowDistance);
            Assert.AreEqual(true, r.ExperimentalValue("rt"));
            Assert.AreEqual("en", r.language);
            Assert.AreEqual(170, r.mouseSensitivity);
            Assert.IsTrue(r.invertY);
            Assert.IsTrue(r.vrSmoothTurn);
            Assert.AreEqual(60, r.vrSnapTurnDegrees);
            Assert.IsTrue(r.vrFastWalk);
        }

        [Test]
        public void BrokenOrEmptyFile_UsesDefaults_WithoutThrowing()
        {
            foreach (string content in new[] { "[1, 2, 3]", "", "   ", "\u0000\u0001\u0002", "{ 這不是 JSON" })
            {
                File.WriteAllText(_path, content);
                GameSettings loaded = null;
                Assert.DoesNotThrow(() => loaded = GameSettings.Reload(), $"內容「{content}」");
                Assert.IsNotNull(loaded);
                Assert.AreEqual(new GameSettings().ToJson(), loaded.ToJson(), $"內容「{content}」：用預設值");
            }
            Assert.IsNotEmpty(GameSettings.LastProblem, "讀不懂的原因有記下來");

            GameSettings fromNull = GameSettings.FromJson(null, out string problem);
            Assert.IsNotNull(fromNull);
            Assert.IsNotNull(problem);
        }

        [Test]
        public void UnknownFieldsAndWrongTypes_AreSkipped()
        {
            File.WriteAllText(_path, "{\"version\":1,\"masterVolume\":40,\"futureFeature\":{\"a\":[1,2]},\"invertY\":true,\"language\":\"en\",\"brandNew\":\"x\"}");
            GameSettings s = GameSettings.Reload();
            Assert.AreEqual(40, s.masterVolume);
            Assert.IsTrue(s.invertY);
            Assert.AreEqual("en", s.language);
            Assert.AreEqual(new GameSettings().effectsVolume, s.effectsVolume, "檔案裡沒有的欄位用預設值");
        }

        [Test]
        public void OldFileWithoutVersion_IsUpgraded_AndNewerFile_IsStillRead()
        {
            GameSettings old = GameSettings.FromJson("{\"masterVolume\":55,\"vrSmoothTurn\":true,\"vrComfortImported\":true}", out string problem);
            Assert.IsNull(problem);
            Assert.AreEqual(GameSettings.CurrentVersion, old.version, "第 0 版（沒有版本號）升級成目前的版本");
            Assert.AreEqual(55, old.masterVolume, "升級時值保留");
            Assert.IsTrue(old.vrSmoothTurn);
            Assert.IsFalse(old.vrComfortImported, "第 0 版還沒有這個欄位：讓它照規則重新接一次 VR 的舊設定");

            GameSettings newer = GameSettings.FromJson("{\"version\":99,\"masterVolume\":12,\"somethingFromTheFuture\":5}", out problem);
            Assert.IsNull(problem);
            Assert.AreEqual(GameSettings.CurrentVersion, newer.version, "比遊戲新的檔：認得的欄位照用");
            Assert.AreEqual(12, newer.masterVolume);
        }

        [Test]
        public void ResetToDefaults_OnlyTouchesThatCategory()
        {
            GameSettings.Edit(SettingsCategory.Audio, s => s.masterVolume = 10);
            GameSettings.Edit(SettingsCategory.Controls, s => s.mouseSensitivity = 200);
            GameSettings.Edit(SettingsCategory.Display, s => s.uiScalePercent = 125);
            GameSettings.ResetToDefaults(SettingsCategory.Audio);
            Assert.AreEqual(100, GameSettings.Current.masterVolume, "音效恢復預設值");
            Assert.AreEqual(200, GameSettings.Current.mouseSensitivity, "操作沒有被動到");
            Assert.AreEqual(125, GameSettings.Current.uiScalePercent, "顯示沒有被動到");
            GameSettings.ResetToDefaults(SettingsCategory.Controls);
            Assert.AreEqual(100, GameSettings.Current.mouseSensitivity);
        }

        [Test]
        public void ChangedEvent_TellsWhichCategoryChanged()
        {
            SettingsCategory? got = null;
            void Handler(SettingsCategory c) => got = c;
            GameSettings.Changed += Handler;
            try
            {
                GameSettings.Edit(SettingsCategory.Effects, s => s.postProcessing = false);
                Assert.AreEqual(SettingsCategory.Effects, got);
                GameSettings.Edit(SettingsCategory.Language, s => s.language = "en");
                Assert.AreEqual(SettingsCategory.Language, got);
            }
            finally
            {
                GameSettings.Changed -= Handler;
            }
        }

        [Test]
        public void TestModeWithoutOverride_NeverReadsOrWritesTheRealFile()
        {
            GameSettings.PathOverride = null;
            string real = GameSettings.RealFilePath;
            bool existed = File.Exists(real);
            DateTime before = existed ? File.GetLastWriteTimeUtc(real) : default;
            Assert.IsFalse(GameSettings.UsesFile);
            GameSettings.Edit(SettingsCategory.Audio, s => s.masterVolume = 5);
            Assert.IsTrue(GameSettings.Save(), "測試模式：存檔是空動作");
            Assert.AreEqual(existed, File.Exists(real), "真正的設定檔沒有被建立或刪除");
            if (existed) Assert.AreEqual(before, File.GetLastWriteTimeUtc(real), "真正的設定檔沒有被修改");
            Assert.AreEqual(5, GameSettings.Current.masterVolume, "只在記憶體裡");
            Assert.AreEqual(100, GameSettings.Reload().masterVolume, "重新讀：記憶體裡的預設值（沒有讀真正的檔）");
        }

        [Test]
        public void Volume01_IsEachChannelsOwnLevel_AndMuteSilencesEverything()
        {
            var s = new GameSettings { masterVolume = 50, effectsVolume = 40 };
            Assert.AreEqual(0.5f, s.Volume01(AudioChannel.Master), 1e-6f);
            Assert.AreEqual(0.4f, s.Volume01(AudioChannel.Effects), 1e-6f, "總音量已經放在 AudioListener.volume 上：這裡不再乘一次");
            s.muted = true;
            Assert.AreEqual(0f, s.Volume01(AudioChannel.Master));
            Assert.AreEqual(0f, s.Volume01(AudioChannel.Effects));
        }
    }

    /// <summary>解析度清單：去掉重複的（寬、高、更新率一樣）、大的在前。</summary>
    public class SettingsResolutionTests
    {
        [Test]
        public void Distinct_RemovesDuplicates_AndSortsLargestFirst()
        {
            var input = new[]
            {
                new ResolutionChoice(1920, 1080, 60, 1),
                new ResolutionChoice(2560, 1440, 144, 1),
                new ResolutionChoice(1920, 1080, 60000, 1000), // 同一個 60 Hz、另一種寫法
                new ResolutionChoice(1920, 1080, 59940, 1000),
                new ResolutionChoice(2560, 1440, 144, 1),
                new ResolutionChoice(1280, 720, 60, 1),
                new ResolutionChoice(0, 0, 60, 1),
                new ResolutionChoice(2560, 1440, 60, 1),
            };
            var list = ResolutionChoices.Distinct(input);
            CollectionAssert.AreEqual(new[]
            {
                "2560 × 1440 @ 144 Hz",
                "2560 × 1440 @ 60 Hz",
                "1920 × 1080 @ 60 Hz",
                "1920 × 1080 @ 59.94 Hz",
                "1280 × 720 @ 60 Hz",
            }, list.ConvertAll(r => r.Label));
        }

        [Test]
        public void IndexOf_FindsTheSavedResolution()
        {
            var list = ResolutionChoices.Distinct(new[] { new ResolutionChoice(2560, 1440, 144, 1), new ResolutionChoice(1920, 1080, 60, 1) });
            var s = new GameSettings();
            Assert.AreEqual(-1, ResolutionChoices.IndexOf(list, s), "照螢幕原本的：沒有選中的");
            s.resolutionWidth = 1920;
            s.resolutionHeight = 1080;
            s.refreshNumerator = 60;
            s.refreshDenominator = 1;
            Assert.AreEqual(1, ResolutionChoices.IndexOf(list, s));
        }
    }
}
