using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using AssetDatabase = UnityEditor.AssetDatabase;
using MenuItem = Homebound.Runtime.Menu.MenuItem;
using MenuCommand = Homebound.Runtime.Menu.MenuCommand;
using UnityEngine;
using Homebound.Runtime.Content;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Rendering;
using Homebound.Runtime.Save;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 選單的資料：字串表兩種語言的鍵完全一樣、沒有空的、畫面上用到的鍵都有；銘謝的每一筆都有名稱、授權、出處（而且查得到）；
    /// 場景選擇的清單＝內容清單裡的地點；選單的操作邏輯（上下、左右、確認、返回、對話框）。
    /// </summary>
    public class MenuDataTests
    {
        const string ContentPath = "Assets/Homebound/Content/ContentLibrary.asset";
        static readonly Regex Placeholder = new Regex(@"\{\d+\}");
        static readonly Regex KeyLike = new Regex(@"^[a-z_]+(\.[A-Za-z0-9_+\-]+)+$");

        bool _testModeBefore;
        string _folder;

        [SetUp]
        public void SetUp()
        {
            _testModeBefore = GameSettings.TestMode;
            GameSettings.TestMode = true;
            _folder = Path.Combine(Path.GetTempPath(), "hb-menu-data-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            // 標題畫面會讀存檔的摘要：指到暫存資料夾，不碰真正的存檔
            SaveSlot.PathOverride = Path.Combine(_folder, "save_slot1.json");
            MenuStrings.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlot.PathOverride = null;
            GameSettings.PathOverride = null;
            GameSettings.TestMode = _testModeBefore;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        // ================= 字串表 =================

        [Test]
        public void StringTables_BothLanguagesHaveExactlyTheSameKeys_AndNoEmptyValues()
        {
            var tables = Resources.LoadAll<TextAsset>(MenuStrings.ResourceFolder);
            Assert.GreaterOrEqual(tables.Length, 2, "至少有繁體中文和英文兩份");
            var parsed = new List<MenuStrings.Language>();
            foreach (TextAsset file in tables)
            {
                var problems = new List<string>();
                MenuStrings.Language language = MenuStrings.Parse(file.text, problems);
                CollectionAssert.IsEmpty(problems, $"{file.name}：格式有問題");
                parsed.Add(language);
            }
            CollectionAssert.Contains(parsed.Select(l => l.Code).ToList(), "zh-TW");
            CollectionAssert.Contains(parsed.Select(l => l.Code).ToList(), "en");
            MenuStrings.Language zh = parsed.First(l => l.Code == "zh-TW");
            foreach (MenuStrings.Language other in parsed)
            {
                var missing = zh.Table.Keys.Except(other.Table.Keys).ToList();
                var extra = other.Table.Keys.Except(zh.Table.Keys).ToList();
                CollectionAssert.IsEmpty(missing, $"{other.Code} 少了這些鍵");
                CollectionAssert.IsEmpty(extra, $"{other.Code} 多了這些鍵");
                foreach (var kv in other.Table)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(kv.Value), $"{other.Code}：{kv.Key} 是空的");
                    var a = Placeholder.Matches(zh.Table[kv.Key]).Cast<Match>().Select(m => m.Value).OrderBy(v => v);
                    var b = Placeholder.Matches(kv.Value).Cast<Match>().Select(m => m.Value).OrderBy(v => v);
                    CollectionAssert.AreEqual(a.ToList(), b.ToList(), $"{other.Code}：{kv.Key} 的 {{0}}、{{1}} 和繁體中文不一樣");
                }
            }
        }

        [Test]
        public void EveryScreen_UsesOnlyKeysThatExist_InBothLanguages()
        {
            var content = AssetDatabase.LoadAssetAtPath<ContentLibrary>(ContentPath);
            Assert.IsNotNull(content);
            foreach (string code in new[] { "zh-TW", "en" })
            {
                GameSettings.Edit(SettingsCategory.Language, s => s.language = code);
                var ctx = new MenuContext { Controller = new MenuController(), Locations = content.locations };
                var screens = new List<MenuScreen>
                {
                    MenuScreens.TitleMain(ctx),
                    MenuScreens.PauseMain(ctx),
                    MenuScreens.Tour(ctx),
                    MenuScreens.Credits(ctx),
                };
                MenuScreen settings = SettingsPages.Build(ctx);
                var texts = new List<string>();
                foreach (MenuScreen screen in screens) Collect(ctx.Controller, screen, texts);
                for (int i = 0; i < settings.Tabs.Count; i++)
                {
                    settings.TabIndex = i;
                    texts.Add(settings.Tabs[i].Label());
                    Collect(ctx.Controller, settings, texts);
                }
                foreach (string key in SettingsPages.KeyListStringKeys()) texts.Add(MenuStrings.Get(key));
                var missing = texts.Where(t => !string.IsNullOrEmpty(t) && KeyLike.IsMatch(t)).Distinct().ToList();
                CollectionAssert.IsEmpty(missing, $"{code}：畫面上出現字串表沒有的鍵");
            }
        }

        static void Collect(MenuController controller, MenuScreen screen, List<string> texts)
        {
            controller.SetRoot(screen);
            texts.Add(screen.Title != null ? screen.Title() : null);
            texts.Add(screen.Subtitle != null ? screen.Subtitle() : null);
            texts.Add(screen.Footer != null ? screen.Footer() : null);
            foreach (MenuItem item in screen.Items)
            {
                texts.Add(item.LabelText);
                texts.Add(item.DetailText);
                texts.Add(item.HelpText);
                texts.Add(item.NoteText);
                if (item.Kind != MenuItemKind.Header && item.Kind != MenuItemKind.Action) texts.Add(item.CurrentValueText);
                if (item.Options != null) texts.AddRange(item.Options());
                if (screen.Preview != null)
                {
                    MenuPreview preview = screen.Preview(item);
                    if (preview != null) texts.AddRange(new[] { preview.Title, preview.Tag, preview.Body });
                }
            }
        }

        [Test]
        public void Languages_ListsTraditionalChineseFirst_AndEnglishSaysMenusOnly()
        {
            IReadOnlyList<MenuStrings.Language> languages = MenuStrings.Languages;
            Assert.AreEqual("zh-TW", languages[0].Code, "預設語言排第一個");
            var ctx = new MenuContext { Controller = new MenuController() };
            MenuScreen settings = SettingsPages.Build(ctx);
            ctx.Controller.SetRoot(settings);
            Assert.IsTrue(ctx.Controller.SelectTab("language"));
            MenuItem english = settings.Find("lang:en");
            Assert.IsNotNull(english);
            StringAssert.Contains("選單", english.DetailText, "English 旁邊寫清楚目前只有選單翻譯");
        }

        // ================= 特效頁：抗鋸齒／放大的方法 =================

        [Test]
        public void Effects_MethodChoices_FollowTheSelectedTier_AndAutoSaysWhichOne()
        {
            // 【自動測試】假的可用清單：五種方法都有
            UpscalingSettings.AvailableOverride = () => new[]
                { UpscalingSettings.Fsr1, UpscalingSettings.Taa, UpscalingSettings.Fsr2, UpscalingSettings.Stp, UpscalingSettings.Dlss };
            try
            {
                var ctx = new MenuContext { Controller = new MenuController() };
                MenuScreen settings = SettingsPages.Build(ctx);
                ctx.Controller.SetRoot(settings);
                Assert.IsTrue(ctx.Controller.SelectTab("effects"));
                MenuItem method = settings.Find("upscaling_method");
                Assert.IsNotNull(method, "特效頁有「抗鋸齒／放大的方法」");
                string dlss = SettingsPages.MethodName(UpscalingSettings.Dlss), stp = SettingsPages.MethodName(UpscalingSettings.Stp);
                string fsr2 = SettingsPages.MethodName(UpscalingSettings.Fsr2), fsr1 = SettingsPages.MethodName(UpscalingSettings.Fsr1);
                string taa = SettingsPages.MethodName(UpscalingSettings.Taa);
                string dlaa = SettingsPages.MethodName(UpscalingSettings.Dlss, UpscalingMode.NativeAA);
                StringAssert.Contains("DLAA", dlaa, "原生抗鋸齒的 DLSS 寫成 DLAA");

                // 原生抗鋸齒（預設）：有 TAA、沒有 FSR 1.0
                GameSettings.Edit(SettingsCategory.Effects, s =>
                {
                    s.upscalingMode = nameof(UpscalingMode.NativeAA);
                    s.upscalingMethod = "";
                });
                IReadOnlyList<string> names = method.Options();
                CollectionAssert.AreEqual(new[] { dlaa, stp, fsr2, taa }, names.Skip(1).ToList(), "原生抗鋸齒可以選的");
                StringAssert.EndsWith(dlaa, names[0], "「自動」後面寫出這台電腦會用哪一個");
                Assert.AreEqual(0, method.GetIndex(), "預設是自動");
                Assert.IsTrue(method.IsEnabled);
                method.SetIndex(4);
                Assert.AreEqual(UpscalingSettings.Taa, GameSettings.Current.upscalingMethod, "選得到 TAA");
                Assert.AreEqual(4, method.GetIndex());

                // 換成放大的檔位：TAA 不能放大，顯示成自動；清單換成有 FSR 1.0 的
                GameSettings.Edit(SettingsCategory.Effects, s => s.upscalingMode = nameof(UpscalingMode.Quality));
                names = method.Options();
                CollectionAssert.AreEqual(new[] { dlss, stp, fsr2, fsr1 }, names.Skip(1).ToList(), "放大的檔位可以選的");
                StringAssert.EndsWith(dlss, names[0]);
                Assert.AreEqual(0, method.GetIndex(), "存的是 TAA、這一檔不能用：顯示成自動");
                method.SetIndex(3);
                Assert.AreEqual(UpscalingSettings.Fsr2, GameSettings.Current.upscalingMethod);
                method.SetIndex(0);
                Assert.AreEqual("", GameSettings.Current.upscalingMethod, "選回自動");

                // 關：這一列不能選
                GameSettings.Edit(SettingsCategory.Effects, s => s.upscalingMode = nameof(UpscalingMode.Off));
                Assert.IsFalse(method.IsEnabled, "抗鋸齒關著時不能選方法");
                Assert.AreEqual(1, method.Options().Count);
                Assert.AreEqual(0, method.GetIndex());

                // 「自動」這一檔（預設）：有 DLSS 的電腦是品質＋DLSS；方法那一列只顯示、不能選
                MenuItem tier = settings.Find("upscaling");
                Assert.IsNotNull(tier);
                GameSettings.Edit(SettingsCategory.Effects, s => s.upscalingMode = nameof(UpscalingMode.Auto));
                Assert.AreEqual(0, tier.GetIndex(), "「自動」排第一個");
                StringAssert.Contains(dlss, tier.Options()[0], "「自動」後面寫出這台電腦用的方法");
                StringAssert.Contains(MenuStrings.Get("settings.upscaling.mode.Quality"), tier.Options()[0], "有 DLSS：自動＝品質");
                Assert.IsFalse(method.IsEnabled, "自動的時候不能另外選方法");
                Assert.AreEqual(1, method.Options().Count);
                StringAssert.EndsWith(dlss, method.Options()[0]);
                tier.SetIndex(1);
                Assert.AreEqual(UpscalingMode.NativeAA, GameSettings.Current.UpscalingModeValue, "自動的下一個是原生抗鋸齒");
                tier.SetIndex(tier.Options().Count - 1);
                Assert.AreEqual(UpscalingMode.Off, GameSettings.Current.UpscalingModeValue, "最後一個是關（MSAA 4×）");

                // 沒有 DLSS 的電腦：自動是 STP
                UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1, UpscalingSettings.Stp, UpscalingSettings.Taa };
                GameSettings.Edit(SettingsCategory.Effects, s => s.upscalingMode = nameof(UpscalingMode.NativeAA));
                names = method.Options();
                StringAssert.EndsWith(stp, names[0], "沒有 DLSS 時自動是 STP");
                CollectionAssert.AreEqual(new[] { stp, taa }, names.Skip(1).ToList());
                GameSettings.Edit(SettingsCategory.Effects, s => s.upscalingMode = nameof(UpscalingMode.Auto));
                StringAssert.Contains(MenuStrings.Get("settings.upscaling.mode.NativeAA"), tier.Options()[0], "沒有 DLSS：自動＝原生抗鋸齒");
                StringAssert.Contains(stp, tier.Options()[0]);
            }
            finally
            {
                UpscalingSettings.AvailableOverride = null;
                GameSettings.Reload();
            }
        }

        // ================= 銘謝 =================

        [Test]
        public void Credits_EveryEntryHasNameLicenseAndSource_AndItsKeysExist()
        {
            CreditsData data = CreditsData.Load();
            Assert.Greater(data.sections.Count, 0);
            var ids = new HashSet<string>();
            var zh = MenuStrings.Find("zh-TW");
            var en = MenuStrings.Find("en");
            foreach (CreditsData.Section section in data.sections)
            {
                Assert.IsFalse(string.IsNullOrEmpty(section.id));
                Assert.IsTrue(zh.Table.ContainsKey(section.titleKey) && en.Table.ContainsKey(section.titleKey), $"區塊 {section.id} 的標題");
                foreach (CreditsData.Entry e in section.entries)
                {
                    Assert.IsTrue(ids.Add(e.id), $"{e.id} 重複了");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(e.name), $"{e.id}：沒有名稱");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(e.license), $"{e.id}：沒有授權");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(e.source), $"{e.id}：沒有出處");
                    if (!string.IsNullOrEmpty(e.roleKey))
                        Assert.IsTrue(zh.Table.ContainsKey(e.roleKey) && en.Table.ContainsKey(e.roleKey), $"{e.id}：{e.roleKey}");
                    if (!string.IsNullOrEmpty(e.licenseKey))
                        Assert.IsTrue(zh.Table.ContainsKey(e.licenseKey) && en.Table.ContainsKey(e.licenseKey), $"{e.id}：{e.licenseKey}");
                }
            }
        }

        [Test]
        public void Credits_ProjectFilesNamedAsSources_Exist()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            var file = new Regex(@"(Assets|ProjectSettings|Packages)/[^\s（）；，、,]+?\.(txt|md|json|asset)");
            int checkedFiles = 0;
            foreach (CreditsData.Entry e in CreditsData.Load().AllEntries())
            {
                foreach (Match m in file.Matches(e.source))
                {
                    Assert.IsTrue(File.Exists(Path.Combine(projectRoot, m.Value)), $"{e.id} 的出處 {m.Value} 不存在");
                    checkedFiles++;
                }
            }
            Assert.GreaterOrEqual(checkedFiles, 5, "有寫專案裡的檔案當出處");
        }

        [Test]
        public void Credits_VersionsMatchTheProject()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string manifest = File.ReadAllText(Path.Combine(projectRoot, "Packages/manifest.json"));
            string unity = File.ReadAllText(Path.Combine(projectRoot, "ProjectSettings/ProjectVersion.txt"));
            var names = CreditsData.Load().AllEntries().ToDictionary(e => e.id, e => e.name);
            string Version(string package) => Regex.Match(manifest, "\"" + Regex.Escape(package) + "\":\\s*\"[^\"]*?(\\d+\\.\\d+\\.\\d+)\"").Groups[1].Value;
            StringAssert.Contains(Regex.Match(unity, @"m_EditorVersion: (\S+)").Groups[1].Value, names["unity"]);
            StringAssert.Contains(Version("com.unity.render-pipelines.universal"), names["urp"]);
            StringAssert.Contains(Version("com.unity.inputsystem"), names["input_system"]);
            StringAssert.Contains(Version("com.unity.ugui"), names["ugui"]);
            StringAssert.Contains(Version("com.unity.xr.interaction.toolkit"), names["xr"]);
            StringAssert.Contains(Version("com.unity.xr.openxr"), names["xr"]);
            StringAssert.Contains(Version("com.vrmc.vrm"), names["univrm"]);
            StringAssert.Contains(Version("dev.yarnspinner.unity"), names["yarn_spinner"]);
        }

        [Test]
        public void Credits_UserDecisions_EquipmentAndAiAreShown_UnconfirmedLicenseStaysHidden()
        {
            var entries = CreditsData.Load().AllEntries().ToDictionary(e => e.id);
            // 2026-12-09 使用者的決定：器材寫出完整的型號；AI 協助寫 Claude Code、Codex、Qwen；授權沒確認的那一項維持不顯示
            Assert.IsFalse(entries["coffee_equipment"].hidden, "咖啡器材參考的機型：使用者決定寫出來");
            foreach (string model in new[] { "Strada X", "Leva X", "EK43", "E80S GbW" })
                StringAssert.Contains(model, entries["coffee_equipment"].name);
            Assert.IsFalse(entries["ai_assistance"].hidden, "開發過程有 AI 協助：使用者決定寫出來");
            foreach (string tool in new[] { "Claude Code", "Codex", "Qwen" })
                StringAssert.Contains(tool, entries["ai_assistance"].name);
            Assert.IsTrue(entries["vrm_addon"].hidden, "授權還沒確認的：維持不顯示");
            var ctx = new MenuContext { Controller = new MenuController() };
            MenuScreen credits = MenuScreens.Credits(ctx);
            ctx.Controller.SetRoot(credits);
            Assert.IsTrue(credits.Items.Any(i => i.Id == "credit:coffee_equipment"), "器材的型號在畫面上");
            Assert.IsTrue(credits.Items.Any(i => i.Id == "credit:ai_assistance"), "AI 協助在畫面上");
            Assert.IsFalse(credits.Items.Any(i => i.Id == "credit:vrm_addon"), "不顯示的不在畫面上");
            Assert.IsTrue(credits.Items.Any(i => i.Id == "credit:heroine_model"));
        }

        // ================= 場景選擇 =================

        [Test]
        public void TourList_IsExactlyTheLocationsInTheContentLibrary()
        {
            var content = AssetDatabase.LoadAssetAtPath<ContentLibrary>(ContentPath);
            var expected = content.locations.Where(l => l != null).Select(l => l.id).ToList();
            Assert.Greater(expected.Count, 0);
            CollectionAssert.AreEqual(expected, MenuScreens.TourLocations(content.locations).Select(l => l.id).ToList());

            var ctx = new MenuContext { Controller = new MenuController(), Locations = content.locations };
            MenuScreen tour = MenuScreens.Tour(ctx);
            ctx.Controller.SetRoot(tour);
            var shown = tour.Items.Where(i => !i.Id.EndsWith(MenuScreens.BarSuffix)).Select(i => i.Id.Substring("loc:".Length)).ToList();
            CollectionAssert.AreEqual(expected, shown, "畫面上的清單＝內容清單（加分項：咖啡廳多一個「吧台開放」）");
            Assert.AreEqual(1, tour.Items.Count(i => i.Id.EndsWith(MenuScreens.BarSuffix)));
        }

        [Test]
        public void TourList_PrivatePlacesAreMarkedPrivate()
        {
            var content = AssetDatabase.LoadAssetAtPath<ContentLibrary>(ContentPath);
            var ctx = new MenuContext { Controller = new MenuController(), Locations = content.locations };
            MenuScreen tour = MenuScreens.Tour(ctx);
            ctx.Controller.SetRoot(tour);
            foreach (LocationDefinition d in MenuScreens.TourLocations(content.locations))
            {
                MenuPreview preview = tour.Preview(tour.Find("loc:" + d.id));
                Assert.AreEqual(d.privacy == Homebound.Core.LocationPrivacy.Private, preview.Private, d.id);
            }
        }

        // ================= 選單的操作邏輯 =================

        static MenuScreen Sample(out List<string> log)
        {
            var l = new List<string>();
            log = l;
            int volume = 50;
            int choice = 0;
            bool toggle = false;
            var screen = new MenuScreen
            {
                Id = "sample",
                Build = () => new List<MenuItem>
                {
                    MenuItem.Button("disabled", () => "灰的", () => l.Add("disabled"), () => false),
                    MenuItem.Button("a", () => "A", () => l.Add("a")),
                    MenuItem.Header("h", () => "小標題"),
                    MenuItem.Slider("volume", () => "音量", () => volume, v => volume = v, 0, 100, 5),
                    MenuItem.Choice("choice", () => "選項", () => new[] { "一", "二", "三" }, () => choice, i => choice = i),
                    MenuItem.Toggle("toggle", () => "開關", () => toggle, v => toggle = v),
                },
            };
            return screen;
        }

        [Test]
        public void Controller_MovesSkippingDisabledAndHeaders_WrapsAround_AndAdjusts()
        {
            var c = new MenuController();
            MenuScreen screen = Sample(out List<string> log);
            c.SetRoot(screen);
            Assert.AreEqual("a", screen.FocusedItem.Id, "灰的那一行不能選：焦點從下一行開始");
            c.Execute(MenuCommand.Down);
            Assert.AreEqual("volume", screen.FocusedItem.Id, "小標題跳過");
            c.Execute(MenuCommand.Right);
            Assert.AreEqual(55, screen.FocusedItem.GetInt());
            for (int i = 0; i < 30; i++) c.Execute(MenuCommand.Right);
            Assert.AreEqual(100, screen.FocusedItem.GetInt(), "不會超過範圍");
            Assert.IsTrue(c.SetSliderFraction(screen.Focus, 0.21f));
            Assert.AreEqual(20, screen.FocusedItem.GetInt(), "滑鼠點數值條：照一格 5 對齊");
            c.Execute(MenuCommand.Down);
            c.Execute(MenuCommand.Left);
            Assert.AreEqual(2, screen.FocusedItem.GetIndex(), "選項往左繞到最後一個");
            c.Execute(MenuCommand.Confirm);
            Assert.AreEqual(0, screen.FocusedItem.GetIndex(), "確認＝下一個");
            c.Execute(MenuCommand.Down);
            c.Execute(MenuCommand.Confirm);
            Assert.IsTrue(screen.FocusedItem.GetBool());
            c.Execute(MenuCommand.Down);
            Assert.AreEqual("a", screen.FocusedItem.Id, "最後一行往下繞回第一個能選的");
            c.Execute(MenuCommand.Up);
            Assert.AreEqual("toggle", screen.FocusedItem.Id, "第一個往上繞到最後一行");
            Assert.IsFalse(c.Activate("disabled"));
            CollectionAssert.DoesNotContain(log, "disabled", "灰的那一行按了也不做事");
        }

        [Test]
        public void Controller_BackPopsScreens_DialogsCatchInputFirst_AndRootCallsTheHandler()
        {
            var c = new MenuController();
            int rootBacks = 0;
            int left = 0;
            c.OnBackAtRoot = () => rootBacks++;
            c.SetRoot(new MenuScreen { Id = "root", Build = () => new List<MenuItem> { MenuItem.Button("x", () => "X", null) } });
            c.Push(new MenuScreen { Id = "child", OnLeave = () => left++, Build = () => new List<MenuItem> { MenuItem.Button("y", () => "Y", null) } });
            Assert.AreEqual(2, c.Depth);

            bool confirmed = false;
            bool cancelled = false;
            var dialog = new MenuDialog { Id = "d", Title = () => "?", Message = () => "!", OnCancel = () => cancelled = true };
            dialog.Buttons.Add(MenuItem.Button("cancel", () => "取消", null));
            dialog.Buttons.Add(MenuItem.Button("ok", () => "好", () => confirmed = true));
            c.ShowDialog(dialog);
            Assert.AreEqual(0, c.Dialog.Focus, "預設的焦點在第一個（取消）");
            c.Execute(MenuCommand.Down);
            Assert.AreEqual(2, c.Depth, "對話框開著：方向鍵在對話框裡移動，不會動到後面的畫面");
            c.Execute(MenuCommand.Back);
            Assert.IsNull(c.Dialog);
            Assert.IsTrue(cancelled);
            Assert.IsFalse(confirmed);
            dialog.Focus = 0;
            c.ShowDialog(dialog);
            c.Execute(MenuCommand.Right);
            c.Execute(MenuCommand.Confirm);
            Assert.IsTrue(confirmed);

            c.Execute(MenuCommand.Back);
            Assert.AreEqual(1, c.Depth);
            Assert.AreEqual(1, left, "離開畫面時呼叫 OnLeave（設定頁在這裡存檔）");
            c.Execute(MenuCommand.Back);
            Assert.AreEqual(1, rootBacks, "最底層按返回交給 OnBackAtRoot（暫停選單：回到遊戲）");
        }

        [Test]
        public void TitleMenu_HasTheSixItemsInTheUsersOrder()
        {
            var ctx = new MenuContext { Controller = new MenuController() };
            MenuScreen title = MenuScreens.TitleMain(ctx);
            ctx.Controller.SetRoot(title);
            CollectionAssert.AreEqual(MenuScreens.TitleItemIds, title.Items.Select(i => i.Id).ToList());
            CollectionAssert.AreEqual(new[] { "continue", "start", "tour", "settings", "credits", "quit" }, MenuScreens.TitleItemIds);
        }
    }
}
