using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Rendering;
using Homebound.Runtime.Save;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 標題場景：六個項目照順序；沒有存檔時「繼續」不能選、有存檔時可以而且有摘要；「開始」在有存檔時先確認；
    /// 鍵盤（和鍵盤同一條路送操作）從頭走到尾、每一頁設定改值、存到暫存的路徑、重新讀回來還在、恢復預設值；
    /// 語言切到 English 再切回來；「遊戲退出」呼叫替換過的委派；測試模式不碰螢幕、喇叭、真正的設定檔。
    /// </summary>
    public class MenuTitlePlayTests
    {
        MenuController Menu => TitleRoot.Current.Controller;
        IMenuView View => TitleRoot.Current.View;

        [TearDown]
        public void TearDown()
        {
            MenuTestUtil.Cleanup();
        }

        [UnityTest]
        public IEnumerator Title_Loads_WithTheSixItemsInOrder_AndContinueIsGreyWithoutASave()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            yield return MenuTestUtil.LoadTitle();
            Assert.AreEqual("title", Menu.Current.Id);
            CollectionAssert.AreEqual(new[] { "continue", "start", "tour", "settings", "credits", "quit" }, Menu.Current.Items.Select(i => i.Id).ToList());
            MenuItem cont = Menu.Current.Find("continue");
            Assert.IsFalse(cont.IsEnabled, "沒有存檔：「繼續」是灰的");
            Assert.IsFalse(cont.Selectable, "沒有存檔：「繼續」選不到");
            Assert.AreEqual("start", Menu.Current.FocusedItem.Id, "焦點從「開始遊戲」開始");
            Assert.IsFalse(Menu.Activate("continue"), "按了也不做事");
            Assert.IsNotNull(TitleRoot.Current.Background, "背景是活的場景（現有的地點）");
            Assert.GreaterOrEqual(TitleRoot.Current.Camera.transform.position.y, 1.2f, "鏡頭高度至少 1.2 公尺");
            var texts = View.VisibleTexts();
            foreach (string label in new[] { "Homebound", "繼續遊戲", "開始遊戲", "場景選擇", "遊戲設定", "銘謝", "遊戲退出" })
                CollectionAssert.Contains(texts, label, $"畫面上看得到「{label}」");
            Assert.AreEqual("開始遊戲", View.FocusedText, "看得出現在選到哪一項");
        }

        [UnityTest]
        public IEnumerator WithASave_ContinueIsAvailable_AndShowsTheDayAndStage()
        {
            MenuTestUtil.UseTempFiles(withSave: true);
            yield return MenuTestUtil.LoadTitle();
            MenuItem cont = Menu.Current.Find("continue");
            Assert.IsTrue(cont.IsEnabled, "有存檔：可以繼續");
            Assert.AreEqual("continue", Menu.Current.FocusedItem.Id, "有存檔時焦點在「繼續遊戲」");
            StringAssert.Contains("第 4 天", cont.DetailText, "存檔的 day 從 0 開始：3 是第 4 天");
            StringAssert.Contains("朋友", cont.DetailText);
            CollectionAssert.Contains(View.VisibleTexts(), cont.DetailText);
        }

        [UnityTest]
        public IEnumerator StartWithASave_AsksFirst_AndCancelKeepsEverything()
        {
            MenuTestUtil.UseTempFiles(withSave: true);
            yield return MenuTestUtil.LoadTitle();
            Assert.IsTrue(Menu.Activate("start"));
            Assert.IsNotNull(Menu.Dialog, "有存檔時「開始遊戲」先確認");
            Assert.AreEqual("new_game", Menu.Dialog.Id);
            Assert.AreEqual(0, Menu.Dialog.Focus, "預設的焦點在「取消」");
            StringAssert.Contains("第 4 天", Menu.Dialog.Message(), "說清楚會蓋掉哪一份進度");
            yield return MenuTestUtil.Press(MenuCommand.Back);
            Assert.IsNull(Menu.Dialog, "Esc：取消");
            Assert.IsNotNull(TitleRoot.Current, "還在標題");
            Assert.IsTrue(SaveSlot.Exists, "存檔沒有被動到");
            Assert.IsFalse(File.Exists(SaveSlot.FilePath + GameLaunch.BackupSuffix));
        }

        [UnityTest]
        public IEnumerator Keyboard_WalksThroughEverySettingsPage_SavesToTheTempFile_AndRestoresDefaults()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            ResolutionChoices.ScreenOverride = () => new[]
            {
                new ResolutionChoice(2560, 1440, 144, 1),
                new ResolutionChoice(1920, 1080, 60, 1),
            };
            yield return MenuTestUtil.LoadTitle();
            int moved = MenuEvents.MovedCount, confirmed = MenuEvents.ConfirmedCount, backed = MenuEvents.BackedCount;

            // 標題：開始遊戲 → 場景選擇 → 遊戲設定，Enter
            Assert.AreEqual("start", Menu.Current.FocusedItem.Id);
            yield return MenuTestUtil.Press(MenuCommand.Down);
            Assert.AreEqual("tour", Menu.Current.FocusedItem.Id, "↓");
            yield return MenuTestUtil.Press(MenuCommand.Down);
            Assert.AreEqual("settings", Menu.Current.FocusedItem.Id);
            yield return MenuTestUtil.Press(MenuCommand.Up);
            Assert.AreEqual("tour", Menu.Current.FocusedItem.Id, "↑");
            yield return MenuTestUtil.Press(MenuCommand.Down);
            yield return MenuTestUtil.Press(MenuCommand.Confirm);
            Assert.AreEqual("settings", Menu.Current.Id, "Enter：進入遊戲設定");
            Assert.AreEqual("audio", Menu.Current.CurrentTab.Id);

            // 音效：總音量 ←（預設 100）
            Assert.AreEqual("master", Menu.Current.FocusedItem.Id);
            yield return MenuTestUtil.Press(MenuCommand.Left);
            Assert.AreEqual(95, GameSettings.Current.masterVolume, "← 減一格");
            // 顯示：視窗模式 →
            yield return MenuTestUtil.Press(MenuCommand.NextTab);
            Assert.AreEqual("display", Menu.Current.CurrentTab.Id, "換分頁（Q／E、LB／RB）");
            yield return MenuTestUtil.Press(MenuCommand.Right);
            Assert.AreEqual(WindowModeSetting.Windowed, GameSettings.Current.windowMode);
            // 解析度：選一個 → 套用 → 保留
            yield return MenuTestUtil.Press(MenuCommand.NextTab);
            Assert.AreEqual("resolution", Menu.Current.CurrentTab.Id);
            Assert.AreEqual("resolution", Menu.Current.FocusedItem.Id);
            string chosen = Menu.Current.FocusedItem.CurrentValueText;
            yield return MenuTestUtil.Press(MenuCommand.Right);
            Assert.AreNotEqual(chosen, Menu.Current.FocusedItem.CurrentValueText, "→ 換一個解析度");
            chosen = Menu.Current.FocusedItem.CurrentValueText;
            yield return MenuTestUtil.Press(MenuCommand.Down);
            Assert.AreEqual("resolution_apply", Menu.Current.FocusedItem.Id, "「現在」那一行只是顯示，跳過");
            yield return MenuTestUtil.Press(MenuCommand.Confirm);
            Assert.IsNotNull(Menu.Dialog, "套用之後跳出確認");
            Assert.AreEqual("resolution_confirm", Menu.Dialog.Id);
            Assert.Greater(Menu.Dialog.SecondsLeft, 14f, "15 秒內確認");
            yield return MenuTestUtil.Press(MenuCommand.Confirm);
            Assert.IsNull(Menu.Dialog, "選了「保留」");
            Assert.IsTrue(GameSettings.Current.HasResolution);
            Assert.AreEqual(chosen, new ResolutionChoice(GameSettings.Current.resolutionWidth, GameSettings.Current.resolutionHeight,
                (uint)GameSettings.Current.refreshNumerator, (uint)GameSettings.Current.refreshDenominator).Label);
            // 特效：超解析度 →
            yield return MenuTestUtil.Press(MenuCommand.NextTab);
            Assert.AreEqual("effects", Menu.Current.CurrentTab.Id);
            yield return MenuTestUtil.Press(MenuCommand.Right);
            Assert.AreEqual(UpscalingMode.NativeAA, GameSettings.Current.UpscalingModeValue, "預設是「自動」，往右一格是原生抗鋸齒");
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current, "測試模式：超解析度只記錄，不改 URP 資產");
            // 語言：English → 繁體中文
            yield return MenuTestUtil.Press(MenuCommand.NextTab);
            Assert.AreEqual("language", Menu.Current.CurrentTab.Id);
            yield return MenuTestUtil.Press(MenuCommand.Down);
            yield return MenuTestUtil.Press(MenuCommand.Confirm);
            Assert.AreEqual("en", GameSettings.Current.language);
            yield return MenuTestUtil.Press(MenuCommand.Up);
            yield return MenuTestUtil.Press(MenuCommand.Confirm);
            Assert.AreEqual("zh-TW", GameSettings.Current.language);
            // 操作：滑鼠靈敏度 →
            yield return MenuTestUtil.Press(MenuCommand.NextTab);
            Assert.AreEqual("controls", Menu.Current.CurrentTab.Id);
            yield return MenuTestUtil.Press(MenuCommand.Right);
            Assert.AreEqual(110, GameSettings.Current.mouseSensitivity);
            // Esc：離開設定（存檔）
            yield return MenuTestUtil.Press(MenuCommand.Back);
            Assert.AreEqual("title", Menu.Current.Id, "Esc：回到標題");
            Assert.IsTrue(File.Exists(MenuTestUtil.SettingsPath), "離開設定頁就存到暫存的路徑");
            Assert.Greater(MenuEvents.MovedCount, moved, "發出「移動」事件");
            Assert.Greater(MenuEvents.ConfirmedCount, confirmed, "發出「確認」事件");
            Assert.Greater(MenuEvents.BackedCount, backed, "發出「返回」事件");

            // 重新讀回來：值都還在
            GameSettings loaded = GameSettings.Reload();
            Assert.AreEqual(95, loaded.masterVolume);
            Assert.AreEqual(WindowModeSetting.Windowed, loaded.windowMode);
            Assert.IsTrue(loaded.HasResolution);
            Assert.AreEqual(UpscalingMode.NativeAA, loaded.UpscalingModeValue, "剛才往右選的那一檔存下來了");
            Assert.AreEqual("zh-TW", loaded.language);
            Assert.AreEqual(110, loaded.mouseSensitivity);

            // 每一頁「恢復預設值」（↑ 從第一行繞到最後一行的「恢復預設值」；操作頁的最後面是按鍵一覽，直接選）
            yield return MenuTestUtil.Press(MenuCommand.Confirm);
            Assert.AreEqual("settings", Menu.Current.Id);
            foreach (string tab in SettingsPages.TabIds)
            {
                Assert.AreEqual(tab, Menu.Current.CurrentTab.Id);
                if (tab == "controls") Menu.SetFocus("reset");
                else yield return MenuTestUtil.Press(MenuCommand.Up);
                Assert.AreEqual("reset", Menu.Current.FocusedItem.Id, $"{tab}：恢復預設值");
                yield return MenuTestUtil.Press(MenuCommand.Confirm);
                if (tab != "controls") yield return MenuTestUtil.Press(MenuCommand.NextTab);
            }
            Assert.AreEqual(new GameSettings().ToJson(), GameSettings.Current.Clone().ToJson(), "六頁都恢復預設值之後，和預設一模一樣");
            yield return MenuTestUtil.Press(MenuCommand.Back);
            Assert.AreEqual(100, GameSettings.Reload().masterVolume, "恢復預設值也存檔了");
        }

        [UnityTest]
        public IEnumerator Language_SwitchToEnglishAndBack_TheTextsOnScreenFollow()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            yield return MenuTestUtil.LoadTitle();
            CollectionAssert.Contains(View.VisibleTexts(), "開始遊戲");
            GameSettings.Edit(SettingsCategory.Language, s => s.language = "en");
            Menu.Refresh();
            yield return MenuTestUtil.Frames(3);
            var english = View.VisibleTexts();
            CollectionAssert.Contains(english, "New Game");
            CollectionAssert.Contains(english, "Scene Select");
            CollectionAssert.Contains(english, "Quit");
            CollectionAssert.DoesNotContain(english, "開始遊戲", "中文的標籤都換掉了");
            GameSettings.Edit(SettingsCategory.Language, s => s.language = "zh-TW");
            Menu.Refresh();
            yield return MenuTestUtil.Frames(3);
            var chinese = View.VisibleTexts();
            CollectionAssert.Contains(chinese, "開始遊戲");
            CollectionAssert.DoesNotContain(chinese, "New Game");
        }

        [UnityTest]
        public IEnumerator Quit_AsksFirst_ThenCallsTheReplaceableHandler_NotTheRealQuit()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            int calls = 0;
            GameLaunch.QuitHandler = () => calls++;
            yield return MenuTestUtil.LoadTitle();
            Assert.IsTrue(Menu.Activate("quit"));
            Assert.AreEqual("quit", Menu.Dialog.Id, "先確認");
            Assert.AreEqual(0, calls);
            Assert.IsTrue(Menu.ActivateDialogButton(1));
            Assert.AreEqual(1, calls, "呼叫到替換過的委派");
            yield return null;
            Assert.IsTrue(Application.isPlaying, "沒有真的退出");
        }

        [UnityTest]
        public IEnumerator TestMode_LeavesTheScreenSpeakersAndRealSettingsFileAlone()
        {
            // 這個測試不指定設定檔的暫存路徑：測試模式只在記憶體裡
            MenuTestUtil.UseTempFiles(withSave: false, settingsFile: false);
            ResolutionChoices.ScreenOverride = () => new[] { new ResolutionChoice(1280, 720, 60, 1), new ResolutionChoice(800, 600, 60, 1) };
            string real = GameSettings.RealFilePath;
            bool existed = File.Exists(real);
            DateTime stamp = existed ? File.GetLastWriteTimeUtc(real) : default;
            int width = Screen.width, height = Screen.height;
            FullScreenMode mode = Screen.fullScreenMode;
            float volume = AudioListener.volume;
            int vsync = QualitySettings.vSyncCount;
            int fps = Application.targetFrameRate;
            float shadow = ShadowDistance();
            yield return MenuTestUtil.LoadTitle();
            SettingsRuntime.TestLog.Log.Clear();

            Assert.IsTrue(GameSettings.TestMode, "PlayMode 測試的組件打開了測試模式（GlobalTestSetup）");
            GameSettings.Edit(SettingsCategory.Audio, s =>
            {
                s.masterVolume = 10;
                s.muted = true;
            });
            GameSettings.Edit(SettingsCategory.Display, s =>
            {
                s.windowMode = WindowModeSetting.Fullscreen;
                s.vSync = true;
                s.frameRateLimit = 60;
                s.uiScalePercent = 150;
            });
            Menu.Push(SettingsPages.Build(TitleRoot.Current.Context));
            Menu.SelectTab("resolution");
            Menu.Adjust("resolution", 1);
            Assert.IsTrue(Menu.Activate("resolution_apply"));
            Assert.IsTrue(Menu.ActivateDialogButton(1), "保留");
            GameSettings.Edit(SettingsCategory.Effects, s =>
            {
                s.upscalingMode = "Performance";
                s.shadowDistance = ShadowDistanceSetting.Far;
            });
            Assert.IsTrue(GameSettings.Save());
            yield return MenuTestUtil.Frames(3);

            Assert.AreEqual(width, Screen.width, "螢幕的寬沒變");
            Assert.AreEqual(height, Screen.height, "螢幕的高沒變");
            Assert.AreEqual(mode, Screen.fullScreenMode, "視窗模式沒變");
            Assert.AreEqual(volume, AudioListener.volume, "AudioListener.volume 沒被改");
            Assert.AreEqual(vsync, QualitySettings.vSyncCount, "垂直同步沒被改");
            Assert.AreEqual(fps, Application.targetFrameRate, "幀率上限沒被改");
            Assert.AreEqual(shadow, ShadowDistance(), "URP 資產的陰影距離沒被改");
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current, "超解析度沒有真的打開");
            Assert.AreEqual(existed, File.Exists(real), "真正的 settings.json 沒有被建立（或刪掉）");
            if (existed) Assert.AreEqual(stamp, File.GetLastWriteTimeUtc(real), "真正的 settings.json 沒有被修改");
            // 設定照樣「被套用」了：只是記錄下來
            var log = SettingsRuntime.TestLog;
            Assert.AreEqual("volume=0.00", log.Last("volume="), "靜音：音量 0（記錄）");
            Assert.AreEqual("window=ExclusiveFullScreen", log.Last("window="));
            Assert.AreEqual("vsync=1", log.Last("vsync="));
            Assert.AreEqual("fps=60", log.Last("fps="));
            StringAssert.StartsWith("resolution=800x600", log.Last("resolution="));
            Assert.AreEqual("upscaling=Performance/auto", log.Last("upscaling="));
            Assert.AreEqual("shadow=100", log.Last("shadow="));
        }

        /// <summary>現在的 URP 資產的陰影距離（測試的組件沒有引用 URP，用反射讀）。</summary>
        static float ShadowDistance()
        {
            RenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline;
            if (asset == null) return -1f;
            var property = asset.GetType().GetProperty("shadowDistance");
            return property != null ? (float)property.GetValue(asset) : -1f;
        }
    }
}
