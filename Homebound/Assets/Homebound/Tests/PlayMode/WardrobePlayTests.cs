using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.DevMode;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Look;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 她的衣櫃（第八批 W4-G）：乘客模型複製到暫存資料夾（Application.temporaryCachePath 底下、名稱帶【自動測試】）當成「採用的服裝」，寫一份假的採用清單。
    /// 套用的那一套換地點、重新載入 Boot、重新讀小檔都還在；檔案不見了穿原本的＋提示一次；平日、假日各自的那一套（星期五 → 星期六 → 星期一）；
    /// 假日三套輪替；同一天換三次地點只生成一次；開發者模式試穿優先、換回原本的回到衣櫃選的；自動換的時候每一套自己的配色；換上的都經過遊戲生成她的那條路。
    /// 存檔的路徑指到暫存資料夾（造型的小檔跟著走），不碰真正的存檔；不寫進 StreamingAssets/Characters/Outfits/。
    /// </summary>
    public class WardrobePlayTests
    {
        const float LoadTimeout = 60f;
        GameRoot _root;
        string _tmp;
        string _outfits;
        PassengerDensity? _densityBefore;
        int _heroineLoads;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _densityBefore = PassengerCrowd.DensityOverride;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _tmp = Path.Combine(Path.GetTempPath(), "hb-wardrobe-play-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
            _outfits = Path.Combine(Application.temporaryCachePath, "【自動測試】衣櫃-" + Guid.NewGuid().ToString("N"));
            SaveSlot.PathOverride = Path.Combine(_tmp, "save.json");
            DevModePrefs.PathOverride = Path.Combine(_tmp, "prefs.json");
            DevModelViewer.OutfitsFolderOverride = _outfits;
            LookScreen.OutfitsFolderOverride = _outfits;
            LookService.Reload();
            LookWardrobe.ForgetSessionState();
            CharacterLoader.ModelLoaded += CountLoads;
            yield return LoadBoot();
            Assert.IsNotNull(LookWardrobe.Instance, "開機時衣櫃自己掛上");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            CharacterLoader.ModelLoaded -= CountLoads;
            LookScreen screen = LookService.ScreenUi;
            if (screen != null && (screen.IsOpen || screen.Previewing)) screen.Close(false);
            HeroineTryOn.Forget();
            LookService.AllowDuringAutomatedTests = false;
            // 先回到預設（只有原本的套裝、測試模式的記憶體），再放掉還在準備的那一套：衣櫃不會再照這個測試的資料準備
            SaveSlot.PathOverride = null;
            DevModePrefs.PathOverride = null;
            DevModelViewer.OutfitsFolderOverride = null;
            LookScreen.OutfitsFolderOverride = null;
            LookService.Reload();
            LookWardrobe.ForgetSessionState();
            LookWardrobe.CancelPending();
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (LookWardrobe.Busy && Time.realtimeSinceStartup < deadline) yield return null;
            if (_root != null && _root.Locations != null) _root.Locations.HideHeroine = false;
            yield return null;
            PassengerCrowd.DensityOverride = _densityBefore;
            foreach (string folder in new[] { _tmp, _outfits })
                try
                {
                    if (Directory.Exists(folder)) Directory.Delete(folder, true);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
        }

        void CountLoads(CharacterActor actor)
        {
            if (actor != null && actor.CharacterId == CharacterIds.Heroine && !actor.IsPlaceholder) _heroineLoads++;
        }

        // ================================================================ 工具

        static string Passenger(string name)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Characters", "Passengers", name);
            if (!File.Exists(path)) Assert.Inconclusive("這台電腦沒有乘客的模型檔（StreamingAssets/Characters/Passengers，不進版本控制），這個測試沒有執行");
            return path;
        }

        /// <summary>【自動測試】假的採用清單：乘客模型複製到暫存資料夾，當成採用的服裝（outfit_001、outfit_002…）。回傳代號 → 複製出來的檔。</summary>
        Dictionary<string, string> Adopt(params (string passenger, string name, string use)[] outfits)
        {
            Directory.CreateDirectory(_outfits);
            var data = new OutfitCatalogData { format = OutfitCatalog.FormatName, version = OutfitCatalog.CurrentVersion };
            var map = new Dictionary<string, string>();
            int n = 0;
            foreach ((string passenger, string name, string use) in outfits)
            {
                string source = Passenger(passenger);
                n++;
                string id = $"outfit_{n:000}";
                string copy = Path.Combine(_outfits, id + ".vrm");
                File.Copy(source, copy, true);
                var checklist = new OutfitChecklist { looksAdult = true, notSchoolUniform = true, noNudity = true };
                checklist.Set(use, true);
                data.outfits.Add(new OutfitEntry
                {
                    id = id, file = id + ".vrm", displayName = name, originalFileName = Path.GetFileName(source),
                    sha256 = OutfitCatalog.Sha256Of(copy), sizeBytes = new FileInfo(copy).Length, checklist = checklist,
                });
                map[id] = Path.GetFullPath(copy);
            }
            data.lastNumber = n;
            File.WriteAllText(Path.Combine(_outfits, "approved.json"), JsonUtility.ToJson(data, true));
            LookWardrobe.ForgetSessionState(); // 重新讀清單
            return map;
        }

        /// <summary>衣櫃的勾選（直接改資料、存檔；畫面的「最後一個勾不能取消」另外測）。</summary>
        static void Wardrobe(string[] weekday, string[] holiday)
        {
            var data = new WardrobeData();
            foreach (string id in weekday) data.Set(id, WardrobeOccasion.Weekday, true);
            foreach (string id in holiday) data.Set(id, WardrobeOccasion.Holiday, true);
            if (!weekday.Contains(WardrobeData.Original)) data.Set(WardrobeData.Original, WardrobeOccasion.Weekday, false);
            if (!holiday.Contains(WardrobeData.Original)) data.Set(WardrobeData.Original, WardrobeOccasion.Holiday, false);
            Assert.IsTrue(LookWardrobe.Commit(data, null, out string why), why);
        }

        IEnumerator LoadBoot()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Her() == null && Time.realtimeSinceStartup < deadline) yield return null;
            _root = UnityEngine.Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(_root);
            Assert.IsNotNull(Her(), "她生成了");
            yield return null;
        }

        static CharacterActor Her() => CharacterActor.FindIncludingInactive(CharacterIds.Heroine);

        static string Worn() => CharacterLoader.ModelPathOf(Her());

        static bool Same(string a, string b) => LookWardrobe.SamePath(a, b);

        /// <summary>時鐘設到第 day 天的傍晚（第 0 天是星期一）。</summary>
        void SetDay(int day) => _root.State.Clock.Set(day, 18 * 60);

        /// <summary>她不在場（不在畫面上）／回到這個地點。</summary>
        void Hide(bool hidden)
        {
            _root.Locations.HideHeroine = hidden;
            _root.Locations.RefreshHeroine();
        }

        IEnumerator WaitSettled(string because)
        {
            yield return null;
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (!LookWardrobe.Settled && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(LookWardrobe.Settled, $"{because}：衣櫃換好了（{LookWardrobe.Today()}；她身上 {Path.GetFileName(Worn() ?? "")}）");
            yield return null; // 換掉的那一個在這一幀結束時才真的刪掉
        }

        IEnumerator Enter(string locationId)
        {
            LocationDefinition definition = _root.Content.FindLocation(locationId);
            Assert.IsNotNull(definition, "內容清單裡有 " + locationId);
            Assert.IsTrue(_root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
            yield return null;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (_root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(_root.Locations.IsTransitioning, "換地點完成");
            yield return null;
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        /// <summary>換上的這一套經過遊戲生成她的那條路：原本會掛的東西都在（和開發者模式試穿的測試同樣的檢查）。</summary>
        void AssertSpawnedThroughTheGamePath(CharacterActor her, string label)
        {
            Assert.IsNotNull(her, label);
            Assert.IsFalse(her.IsPlaceholder, label + "：是那一套的模型（不是膠囊）");
            Assert.IsNotNull(her.GetComponent<CharacterFade>(), label + "：虛化");
            Assert.IsNotNull(her.Body, label + "：坐姿");
            Assert.IsTrue(her.Body.PublicModesty, label + "：公共場合的端莊模式（R16）");
            Assert.IsNotNull(her.Face, label + "：表情");
            Assert.IsNotNull(her.Blink, label + "：眨眼");
            Assert.IsNotNull(her.Gaze, label + "：視線");
            Assert.AreSame(_root.Rig.Camera.transform, her.Gaze.Viewer, label + "：視線看玩家的鏡頭");
            Assert.IsNotNull(her.GetComponent<CharacterPresence>(), label + "：個人空間（R13）");
            Assert.IsNotNull(her.License, label + "：授權照樣讀");
            bool skirt = ModelInspector.Inspect(her.Vrm, measureHeight: false).SkirtMaterial != null;
            Assert.AreEqual(skirt, her.GetComponent<SkirtHemCap>() != null, label + "：有裙子的模型掛上裙襬封口（R16）");
            Assert.AreEqual(1, Resources.FindObjectsOfTypeAll<CharacterActor>().Count(a => a != null && a.gameObject.scene.IsValid() && a.CharacterId == CharacterIds.Heroine),
                label + "：場景裡只有一個她（換掉的、背景準備的都沒有留下）");
        }

        // ================================================================ 選了的會記住

        [UnityTest]
        public IEnumerator Applied_StaysThroughLocationChange_BootReload_LookFileReload_AndAMissingFileFallsBackWithOneHint()
        {
            Dictionary<string, string> ids = Adopt(("HB_F_01_Aoi.vrm", "【自動測試】海軍藍套裝", OutfitChecklist.UseWork));
            string a = ids["outfit_001"];

            // 造型畫面的服裝頁：「今天改穿這一套」→「套用」（在畫面後面換好才關）
            LookService.AllowDuringAutomatedTests = true;
            Assert.IsNull(LookService.OpenScreen(), "打得開");
            LookScreen screen = LookService.ScreenUi;
            screen.CurrentTab = LookScreen.Tab.Outfits;
            Assert.AreEqual(WardrobeData.Original, screen.TodayDraftId, "一開始今天穿原本的套裝");
            screen.WearToday("outfit_001");
            Assert.AreEqual("outfit_001", screen.TodayDraftId);
            screen.ApplyDraft();
            Assert.IsTrue(screen.IsOpen, "要換模型：畫面先留著，在畫面後面換好才關（看不到她換衣服）");
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while ((screen.Busy || screen.IsOpen) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(screen.IsOpen, "換好就關");
            yield return Frames(2);
            Assert.IsTrue(Same(a, Worn()), "她換成那一套：" + Worn());
            AssertSpawnedThroughTheGamePath(Her(), "套用的那一套");
            Assert.IsFalse(HeroineTryOn.IsActive, "不是開發者模式的暫時試穿，是衣櫃記住的");
            Assert.AreEqual("outfit_001", LookService.Book.wardrobe.today.outfitId, "衣櫃記下今天穿這一套");
            Assert.IsTrue(LookService.Book.wardrobe.today.chosen);
            Assert.IsTrue(File.Exists(LookStore.FilePath), "記在存檔旁邊的小檔");
            StringAssert.Contains("outfit_001", File.ReadAllText(LookStore.FilePath));

            // 換地點：同一個她，沒有重新生成
            CharacterActor her = Her();
            int loads = _heroineLoads;
            yield return Enter("station_platform");
            Assert.AreSame(her, Her(), "換地點：同一個她");
            Assert.AreEqual(loads, _heroineLoads, "換地點：沒有重新載入");

            // 重新載入 Boot 場景：她一生成就是那一套（不是先穿原本的再換）
            int swaps = LookWardrobe.SwapCount;
            yield return LoadBoot();
            Assert.IsTrue(Same(a, Worn()), "重新載入之後還是那一套：" + Worn());
            Assert.AreEqual(swaps, LookWardrobe.SwapCount, "直接生成那一套，不用再換一次");
            AssertSpawnedThroughTheGamePath(Her(), "重新載入之後");

            // 重新讀造型的小檔：還是那一套，沒有換
            her = Her();
            LookService.Reload();
            Assert.AreEqual("outfit_001", LookWardrobe.Today().OutfitId, "重新讀小檔：今天還是那一套");
            yield return Frames(10);
            Assert.AreSame(her, Her(), "重新讀小檔之後沒有重新生成");
            Assert.AreEqual(swaps, LookWardrobe.SwapCount);

            // 檔案不見了：重新載入之後是原本的套裝，畫面上提示一次，沒有例外
            File.Delete(a);
            int hints = LookWardrobe.HintCount;
            yield return LoadBoot();
            Assert.IsTrue(Same(LookWardrobe.DefaultPath(_root), Worn()), "檔案不見了：原本的套裝（" + Worn() + "）");
            Assert.AreEqual(!File.Exists(LookWardrobe.DefaultPath(_root)), Her().IsPlaceholder, "這個副本沒有她原本的模型檔：膠囊");
            deadline = Time.realtimeSinceStartup + 10f;
            while (LookWardrobe.HintCount == hints && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(hints + 1, LookWardrobe.HintCount, "畫面上提示了");
            StringAssert.Contains("【自動測試】海軍藍套裝", LookWardrobe.LastHint);
            StringAssert.Contains("不在這台電腦上", LookWardrobe.LastHint);
            StringAssert.Contains("原本的套裝", LookWardrobe.LastHint);
            TestContext.WriteLine("提示：" + LookWardrobe.LastHint);
            yield return Frames(30);
            Assert.AreEqual(hints + 1, LookWardrobe.HintCount, "只提示一次");
            Assert.AreEqual(WardrobePickSource.Fallback, LookWardrobe.Today().Source);
        }

        [UnityTest]
        public IEnumerator SceneReload_WhileTheNextOutfitIsLoadingOrWaiting_TheNewSceneSpawnsTodaysOutfit_VisibleAndAlone()
        {
            Dictionary<string, string> ids = Adopt(("HB_F_02_Ritsu.vrm", "【自動測試】平日的外套", OutfitChecklist.UseWork));
            string a = ids["outfit_001"];
            for (int round = 0; round < 2; round++)
            {
                bool waitForReady = round == 1;
                // 她在畫面上（原本的套裝）→ 衣櫃在背景準備 A；第一輪在載入途中、第二輪在載好等時機的時候重新載入場景。
                // 每一輪用不同的一天（同一天她出現過之後就固定那一套，改勾選要到下一天才算）
                SetDay(round);
                Wardrobe(new[] { WardrobeData.Original }, new[] { WardrobeData.Original });
                Hide(true);
                yield return WaitSettled("先回到原本的套裝");
                Hide(false);
                yield return null;
                Wardrobe(new[] { "outfit_001" }, new[] { "outfit_001" });
                float deadline = Time.realtimeSinceStartup + LoadTimeout;
                while (!(waitForReady ? LookWardrobe.WaitingForAChance : LookWardrobe.Busy) && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(waitForReady ? LookWardrobe.WaitingForAChance : LookWardrobe.Busy, "衣櫃在背景準備 A");
                yield return LoadBoot();
                deadline = Time.realtimeSinceStartup + LoadTimeout;
                while (LookWardrobe.Busy && Time.realtimeSinceStartup < deadline) yield return null;
                yield return Frames(3);
                CharacterActor her = Her();
                Assert.IsTrue(her.gameObject.activeSelf, $"第 {round + 1} 輪：新場景的她在場（沒有被當成衣櫃準備的那一套藏起來）");
                Assert.IsTrue(Same(a, Worn()), $"第 {round + 1} 輪：新場景直接生成今天的那一套");
                AssertSpawnedThroughTheGamePath(her, $"第 {round + 1} 輪");
            }
        }

        // ================================================================ 平日、假日

        [UnityTest]
        public IEnumerator WeekdayA_HolidayB_FridayToSaturday_SheFirstAppearsInB_SwappedOnlyWhileTheScreenIsBlack_MondayBackToA()
        {
            Dictionary<string, string> ids = Adopt(("HB_F_01_Aoi.vrm", "【自動測試】上班的套裝", OutfitChecklist.UseWork),
                ("HB_F_02_Ritsu.vrm", "【自動測試】假日的便服", OutfitChecklist.UseCasual));
            string a = ids["outfit_001"], b = ids["outfit_002"];
            Wardrobe(new[] { "outfit_001" }, new[] { "outfit_002" });

            // 星期五：她不在畫面上的時候換成 A，回來時就是 A
            SetDay(4);
            Hide(true);
            yield return WaitSettled("星期五");
            Assert.IsTrue(Same(a, Worn()), "星期五（平日）是 A");
            Assert.AreEqual("她不在畫面上", LookWardrobe.LastSwap?.When);
            Hide(false);
            yield return null;
            CharacterActor friday = Her();
            Assert.IsTrue(friday.gameObject.activeInHierarchy, "她回到車廂");
            AssertSpawnedThroughTheGamePath(friday, "星期五的 A");
            yield return Frames(2);
            Assert.AreEqual(4, LookService.Book.wardrobe.today.day, "她今天第一次出現：星期五固定穿 A");

            // 推到星期六：她還在畫面上 → 先在背景載入 B（藏著），看得到的一直是 A；載好之後再看兩秒，也不換
            SetDay(5);
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            float readySince = -1f;
            while (Time.realtimeSinceStartup < deadline)
            {
                CharacterActor visible = CharacterActor.Find(CharacterIds.Heroine);
                Assert.AreSame(friday, visible, "她在畫面上的時候不換（看得到的一直是同一個）");
                Assert.IsTrue(Same(a, CharacterLoader.ModelPathOf(visible)));
                Assert.AreEqual(1, CharacterActor.Active.Count(x => x.CharacterId == CharacterIds.Heroine), "背景載入的那一套是藏著的");
                if (LookWardrobe.WaitingForAChance && readySince < 0f) readySince = Time.realtimeSinceStartup;
                if (readySince >= 0f && Time.realtimeSinceStartup - readySince > 2f) break;
                yield return null;
            }
            Assert.IsTrue(LookWardrobe.WaitingForAChance, "B 在背景載好了，等她不在畫面上或換地點");
            Assert.AreSame(friday, Her());

            // 換地點：畫面全黑的那一刻換上 B；淡入之後她第一次出現就是 B
            float started = Time.realtimeSinceStartup;
            yield return Enter("station_platform");
            float withSwap = Time.realtimeSinceStartup - started;
            CharacterActor saturday = Her();
            Assert.AreNotSame(friday, saturday);
            Assert.IsTrue(saturday.gameObject.activeInHierarchy, "她在月台上");
            Assert.IsTrue(Same(b, Worn()), "星期六（假日）是 B：" + Worn());
            Assert.AreEqual("換地點的淡出中", LookWardrobe.LastSwap?.When, "在畫面全黑時換的");
            AssertSpawnedThroughTheGamePath(saturday, "星期六的 B");
            yield return Frames(2);
            Assert.AreEqual(5, LookService.Book.wardrobe.today.day);
            Assert.AreEqual("outfit_002", LookService.Book.wardrobe.today.outfitId, "星期六固定穿 B");

            // 量時間：換衣服的那一次換地點 vs 沒有換衣服的換地點
            started = Time.realtimeSinceStartup;
            yield return Enter("train_car");
            float plain = Time.realtimeSinceStartup - started;
            string timing = $"換衣服的那一次換地點 {withSwap * 1000f:F0} 毫秒，一般的換地點 {plain * 1000f:F0} 毫秒（多 {(withSwap - plain) * 1000f:F0} 毫秒）；{LookWardrobe.LastSwap}";
            TestContext.WriteLine(timing);
            Debug.Log("[衣櫃的測試] " + timing);
            Assert.Less(LookWardrobe.LastSwap.Value.SwapMs, 200d, "換上的那一下很快（載入在背景先做好了）");

            // 星期一：她不在畫面上時換回 A
            Hide(true);
            SetDay(7);
            yield return WaitSettled("星期一");
            Hide(false);
            yield return null;
            Assert.IsTrue(Same(a, Worn()), "星期一（平日）回到 A");
            AssertSpawnedThroughTheGamePath(Her(), "星期一的 A");
        }

        [UnityTest]
        public IEnumerator ThreeHolidayOutfits_EightSaturdays_NoNeighboursRepeat_AllAppear_SameAsTheRules_AndSheWearsTheLastOne()
        {
            Dictionary<string, string> ids = Adopt(("HB_F_01_Aoi.vrm", "【自動測試】風衣", OutfitChecklist.UseCasual),
                ("HB_F_02_Ritsu.vrm", "【自動測試】毛衣", OutfitChecklist.UseCasual),
                ("HB_F_03_Sumi.vrm", "【自動測試】外套", OutfitChecklist.UseDate));
            string[] three = { "outfit_001", "outfit_002", "outfit_003" };
            Wardrobe(new[] { WardrobeData.Original }, three);
            Hide(true);

            List<string> Run()
            {
                var list = new List<string>();
                for (int week = 0; week < 8; week++)
                {
                    SetDay(week * 7 + 5);
                    WardrobePick pick = LookWardrobe.Today();
                    Assert.AreEqual(WardrobeOccasion.Holiday, pick.Occasion);
                    Assert.AreEqual(WardrobePickSource.Rotation, pick.Source);
                    Assert.AreEqual(3, pick.Candidates);
                    list.Add(pick.OutfitId);
                }
                return list;
            }

            List<string> first = Run();
            TestContext.WriteLine("八個星期六：" + string.Join("、", first));
            for (int i = 1; i < first.Count; i++) Assert.AreNotEqual(first[i - 1], first[i], $"第 {i} 和第 {i + 1} 個星期六不同一套");
            CollectionAssert.IsSubsetOf(three, first, "三套都出現過");
            CollectionAssert.AreEqual(WardrobeRules.Sequence(_root.State.Seed, WardrobeOccasion.Holiday, 0, 8, three), first, "和衣櫃的規則（存檔的種子）一樣");
            LookWardrobe.ForgetSessionState();
            LookService.Reload();
            CollectionAssert.AreEqual(first, Run(), "同一個存檔重新算：結果一樣");

            // 第八個星期六：她不在畫面上時換成輪到的那一套
            yield return WaitSettled("第八個星期六");
            Assert.IsTrue(Same(ids[first[7]], Worn()), "她穿輪到的那一套");
            AssertSpawnedThroughTheGamePath(Her(), "輪到的那一套");
        }

        [UnityTest]
        public IEnumerator HiddenSwap_StillHappensWhileAMenuIsUp_LikeChoosingTheTrainAtTheStartOfTheDay()
        {
            Dictionary<string, string> ids = Adopt(("HB_F_01_Aoi.vrm", "【自動測試】平日的", OutfitChecklist.UseWork));
            Hide(true);
            // 一天開始時她不在場、對話框擺著選班次的選單：這時候正是換衣服的時候（只是選單，不是對話）
            var cancel = new System.Threading.CancellationTokenSource();
            System.Threading.Tasks.Task<int> menu = _root.Dialogue.View.ChooseAsync(new List<string> { "【自動測試】18:40 的車", "【自動測試】19:40 的車" }, cancel.Token);
            yield return null;
            Assert.IsTrue(_root.Dialogue.View.IsChoosing, "選單開著");
            Wardrobe(new[] { "outfit_001" }, new[] { "outfit_001" });
            yield return WaitSettled("選單開著、她不在畫面上");
            Assert.IsTrue(_root.Dialogue.View.IsChoosing, "換好的時候選單還開著（沒有等選單關掉）");
            Assert.IsTrue(Same(ids["outfit_001"], Worn()));
            Assert.AreEqual("她不在畫面上", LookWardrobe.LastSwap?.When);
            Assert.IsTrue(_root.Dialogue.View.TryChoose(0, out string why), why);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!menu.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(0, menu.Result, "選單照常選得到");
            cancel.Dispose();
        }

        // ================================================================ 不重複載入

        [UnityTest]
        public IEnumerator SameDay_ThreeLocationChanges_SheIsLoadedOnlyOnce()
        {
            Dictionary<string, string> ids = Adopt(("HB_F_02_Ritsu.vrm", "【自動測試】通勤的外套", OutfitChecklist.UseWork));
            Wardrobe(new[] { "outfit_001" }, new[] { "outfit_001" });
            int loads = _heroineLoads;
            Hide(true);
            yield return WaitSettled("今天的那一套");
            Hide(false);
            yield return null;
            Assert.AreEqual(loads + 1, _heroineLoads, "今天第一次出現之前換了一次");
            CharacterActor her = Her();
            int swaps = LookWardrobe.SwapCount;
            var times = new StringBuilder();
            foreach (string id in new[] { "station_platform", "train_car", "station_platform" })
            {
                float t = Time.realtimeSinceStartup;
                yield return Enter(id);
                times.Append($"{id} {(Time.realtimeSinceStartup - t) * 1000f:F0} 毫秒；");
                Assert.AreSame(her, Her(), "換地點：同一個她");
            }
            Assert.AreEqual(loads + 1, _heroineLoads, "同一天換了三次地點：只生成一次");
            Assert.AreEqual(swaps, LookWardrobe.SwapCount, "沒有再換");
            Assert.IsTrue(Same(ids["outfit_001"], Worn()));
            TestContext.WriteLine("三次換地點：" + times);
            Debug.Log("[衣櫃的測試] 沒有換衣服的三次換地點：" + times);
        }

        // ================================================================ 開發者模式的試穿優先

        [UnityTest]
        public IEnumerator DevTryOn_IsNeverReplacedByTheWardrobe_AndRevertGoesBackToTheWardrobeChoice()
        {
            Dictionary<string, string> ids = Adopt(("HB_F_01_Aoi.vrm", "【自動測試】平日的", OutfitChecklist.UseWork),
                ("HB_F_02_Ritsu.vrm", "【自動測試】假日的", OutfitChecklist.UseCasual));
            Wardrobe(new[] { "outfit_001" }, new[] { "outfit_002" });
            SetDay(0);
            Hide(true);
            yield return WaitSettled("星期一");
            Hide(false);
            yield return null;

            // 開發者模式試穿一個沒有採用的檔
            string tryFile = Passenger("HB_F_03_Sumi.vrm");
            var tryOn = new HeroineTryOn();
            yield return tryOn.Swap(_root, tryFile);
            yield return null;
            Assert.IsTrue(HeroineTryOn.IsActive, tryOn.LastMessage);
            Assert.IsTrue(Same(tryFile, Worn()));
            CharacterActor tried = Her();

            // 推到星期六、她不在畫面上、換地點：衣櫃都不換
            SetDay(5);
            Hide(true);
            yield return WaitSeconds(3f);
            Assert.IsFalse(LookWardrobe.Busy, "試穿中衣櫃不準備");
            Assert.AreSame(tried, Her(), "試穿中衣櫃不換");
            Hide(false);
            yield return Enter("station_platform");
            Assert.AreSame(tried, Her(), "換地點也還是試穿的");
            Assert.IsTrue(Same(tryFile, Worn()));

            // 換回原本的：回到衣櫃今天的那一套（星期六＝B），走的還是生成她的那條路
            yield return tryOn.Swap(_root, null);
            yield return null;
            Assert.IsFalse(HeroineTryOn.IsActive, "覆寫清掉了");
            Assert.IsTrue(Same(ids["outfit_002"], Worn()), "換回衣櫃選的那一套：" + Worn());
            StringAssert.Contains("衣櫃", tryOn.LastMessage);
            AssertSpawnedThroughTheGamePath(Her(), "換回之後");
            yield return Frames(5);
            Assert.IsTrue(LookWardrobe.Settled, "衣櫃不用再換");
        }

        // ================================================================ 每一套自己的配色

        [UnityTest]
        public IEnumerator AutoSwap_PutsOnThatOutfitsOwnColors_AndHairCarriesOver()
        {
            Dictionary<string, string> ids = Adopt(("HB_F_01_Aoi.vrm", "【自動測試】平日的", OutfitChecklist.UseWork),
                ("HB_F_02_Ritsu.vrm", "【自動測試】假日的", OutfitChecklist.UseCasual));
            string a = ids["outfit_001"], b = ids["outfit_002"];
            Wardrobe(new[] { "outfit_001" }, new[] { "outfit_002" });
            var sel = new LookSelection();
            sel.Set(LookPart.Hair, "mint_ash");
            sel.Set(LookPart.Outer, "olive");
            Assert.IsTrue(LookService.Commit(sel, LookService.Fingerprint(b), Path.GetFileName(b), out string why), why);

            SetDay(5);
            Hide(true);
            yield return WaitSettled("星期六");
            CharacterActor her = Her();
            Assert.IsTrue(Same(b, Worn()));
            LookApplier applier = her.GetComponent<LookApplier>();
            Assert.IsNotNull(applier, "自動換上的那一套也套上配色");
            Assert.AreEqual("olive", applier.Current.Get(LookPart.Outer).color, "B 自己的配色");
            Assert.AreEqual("mint_ash", applier.Current.Get(LookPart.Hair).color, "髮色跟著她走");
            Texture outer = applier.Info.ReferenceOf(LookPart.Outer).Material.GetTexture("_MainTex");
            Assert.IsTrue(outer != null && outer.name.StartsWith(LookBaker.BakedPrefix, StringComparison.Ordinal), "外套換了顏色");

            SetDay(7);
            yield return WaitSettled("星期一");
            applier = Her().GetComponent<LookApplier>();
            Assert.IsTrue(Same(a, Worn()));
            Assert.IsNotNull(applier);
            Assert.AreEqual("mint_ash", applier.Current.Get(LookPart.Hair).color, "換回 A：髮色延續");
            Assert.IsTrue(applier.Current.Get(LookPart.Outer).IsOriginal, "A 的衣服沒有記過配色：原本的顏色");
        }

        // ================================================================ 測試模式不寫檔、畫面的勾選

        [UnityTest]
        public IEnumerator TestModeWithoutASaveOverride_WardrobeWritesNoFile()
        {
            SaveSlot.PathOverride = null;
            LookService.Reload();
            Assert.IsFalse(LookStore.UsesFile, "測試模式、沒換存檔路徑：只在記憶體");
            int writes = LookStore.FileWrites;
            Dictionary<string, string> ids = Adopt(("HB_F_01_Aoi.vrm", "【自動測試】平日的", OutfitChecklist.UseWork));
            Wardrobe(new[] { "outfit_001" }, new[] { WardrobeData.Original });
            Hide(true);
            yield return WaitSettled("記憶體裡的衣櫃照樣運作");
            Hide(false);
            yield return Frames(3);
            Assert.IsTrue(LookWardrobe.WearToday(WardrobeData.Original, out string why), why);
            Assert.AreEqual(writes, LookStore.FileWrites, "怎麼改都沒有寫檔（不碰真正的存檔資料夾）");
            Assert.IsTrue(Same(ids["outfit_001"], Worn()));
        }

        [UnityTest]
        public IEnumerator Screen_OutfitPage_ChecksAndTodayMark_LastCheckCannotGo_ApplyKeepsTheChecks()
        {
            Adopt(("HB_F_01_Aoi.vrm", "【自動測試】上班的套裝", OutfitChecklist.UseWork), ("HB_F_02_Ritsu.vrm", "【自動測試】假日的便服", OutfitChecklist.UseCasual));
            LookService.AllowDuringAutomatedTests = true;
            Assert.IsNull(LookService.OpenScreen());
            LookScreen screen = LookService.ScreenUi;
            screen.CurrentTab = LookScreen.Tab.Outfits;
            yield return Frames(3);
            Assert.IsNotNull(screen.TodayAtOpen, "知道今天是哪一天");
            Assert.AreEqual(WardrobeData.Original, screen.TodayDraftId, "今天穿原本的套裝");
            Assert.IsFalse(screen.SetOccasion(WardrobeData.Original, WardrobeOccasion.Weekday, false), "平日只有一套：最後一個勾不能取消");
            StringAssert.Contains("至少要有一套", screen.Notice);
            Assert.IsTrue(screen.SetOccasion("outfit_001", WardrobeOccasion.Weekday, true));
            Assert.IsTrue(screen.SetOccasion(WardrobeData.Original, WardrobeOccasion.Weekday, false), "多勾了一套之後可以取消原本的");
            Assert.IsTrue(screen.SetOccasion("outfit_002", WardrobeOccasion.Holiday, true));
            Assert.IsTrue(screen.SetOccasion(WardrobeData.Original, WardrobeOccasion.Holiday, false));
            screen.ViewOutfit("outfit_002");
            Assert.AreEqual("outfit_002", screen.DraftOutfitId, "點名稱：在展示台上看那一套");
            Assert.AreEqual(WardrobeData.Original, screen.TodayDraftId, "只是看，今天穿的不變");
            screen.ApplyDraft();
            yield return Frames(2);
            Assert.IsFalse(screen.IsOpen, "沒有要換模型：馬上關");
            WardrobeData saved = LookService.Book.wardrobe;
            Assert.IsTrue(saved.Wears("outfit_001", WardrobeOccasion.Weekday));
            Assert.IsFalse(saved.Wears(WardrobeData.Original, WardrobeOccasion.Weekday));
            Assert.IsTrue(saved.Wears("outfit_002", WardrobeOccasion.Holiday));
            Assert.IsFalse(saved.Today_IsChosen(), "沒有按「今天改穿」：今天沒有被選");
            StringAssert.Contains("outfit_002", File.ReadAllText(LookStore.FilePath), "勾選記在小檔");
        }
    }

    static class WardrobeTestExtensions
    {
        public static bool Today_IsChosen(this WardrobeData data) => data.today != null && data.today.chosen && data.today.day >= 0;
    }
}
