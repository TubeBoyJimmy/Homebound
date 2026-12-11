using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 從標題進遊戲、遊戲中的暫停選單、參觀模式：
    /// 「開始遊戲」進到通勤的第一步（有存檔時先確認、舊存檔留備份）；「繼續」讀存檔；
    /// 參觀公開的地點她在、有乘客，私人的地點她不在、沒有乘客；兩邊都沒有寫存檔、關係的數值沒變、沒有事件開始；
    /// 暫停時時間停住、關掉後還原成原本的值；事件進行中也可以暫停；「回主選單」先問、回到標題後沒有留下上一場的物件。
    /// </summary>
    public class MenuGamePlayTests
    {
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        PassengerDensity? _densityBefore;

        [SetUp]
        public void SetUp()
        {
            _densityBefore = PassengerCrowd.DensityOverride;
        }

        [TearDown]
        public void TearDown()
        {
            PassengerCrowd.DensityOverride = _densityBefore;
            MenuTestUtil.Cleanup();
        }

        // ================= 開始、繼續 =================

        [UnityTest]
        public IEnumerator StartGame_FromTheTitle_ReachesTheFirstCommuteStep()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            yield return MenuTestUtil.LoadTitle();
            Assert.IsTrue(TitleRoot.Current.Controller.Activate("start"));
            Assert.IsNull(TitleRoot.Current != null ? TitleRoot.Current.Controller.Dialog : null, "沒有存檔：直接開始，不用確認");
            yield return MenuTestUtil.WaitForGame(GameLaunch.CommuteScene, waitForHeroine: false);
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Root.Commute.Phase != CommutePhase.ChooseDeparture && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(CommutePhase.ChooseDeparture, Root.Commute.Phase, "通勤的第一步：選下班時間");
            Assert.AreEqual(GameStartMode.Commute, Root.StartMode);
            Assert.IsFalse(Root.LoadedFromSave);
            Assert.IsNotNull(GameLaunch.Active);
            Assert.IsTrue(GameLaunch.Active.NewGame);
            Assert.IsFalse(GameLaunch.IsTour);
            Assert.AreEqual(0, Root.State.Clock.Day, "從第 1 天開始");
        }

        [UnityTest]
        public IEnumerator StartGame_WithASave_ConfirmReplacesIt_AndKeepsABackup()
        {
            MenuTestUtil.UseTempFiles(withSave: true);
            yield return MenuTestUtil.LoadTitle();
            TitleRoot.Current.Controller.Activate("start");
            Assert.AreEqual("new_game", TitleRoot.Current.Controller.Dialog.Id);
            TitleRoot.Current.Controller.ActivateDialogButton(1);
            yield return MenuTestUtil.WaitForGame(GameLaunch.CommuteScene, waitForHeroine: false);
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Root.Commute.Phase != CommutePhase.ChooseDeparture && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(CommutePhase.ChooseDeparture, Root.Commute.Phase);
            Assert.IsFalse(SaveSlot.Exists, "舊的存檔改名成備份了");
            Assert.IsTrue(File.Exists(SaveSlot.FilePath + GameLaunch.BackupSuffix), "舊的進度留了一份備份");
            Assert.IsFalse(Root.Dialogue.View.Options.Any(o => o.Contains("繼續上次的進度")), "新遊戲不會再問要不要繼續上次的進度");
            Assert.AreEqual(0, Root.State.Clock.Day);
        }

        [UnityTest]
        public IEnumerator Continue_LoadsTheSave_IntoTheCommute()
        {
            MenuTestUtil.UseTempFiles(withSave: true);
            yield return MenuTestUtil.LoadTitle();
            Assert.IsTrue(TitleRoot.Current.Controller.Activate("continue"));
            yield return MenuTestUtil.WaitForGame(GameLaunch.CommuteScene, waitForHeroine: false);
            Assert.IsTrue(Root.LoadedFromSave, "用存檔的狀態開機");
            Assert.AreEqual(3, Root.State.Clock.Day, "從存檔的那一天開始");
            Assert.AreEqual(RelationshipStage.Friends, Root.State.Relationships.StageOf(CharacterIds.Heroine));
            Assert.IsTrue(SaveSlot.Exists, "繼續不會動到存檔");
        }

        // ================= 參觀模式 =================

        [UnityTest]
        public IEnumerator Tour_PublicPlace_SheIsAtHerSpot_WithPassengers_ButNothingIsSavedChangedOrStarted()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            PassengerCrowd.DensityOverride = PassengerDensity.Some;
            GameLaunch.StartTour(CommuteLoop.PlatformId);
            yield return MenuTestUtil.WaitForGame(GameLaunch.TourScene);
            Assert.IsTrue(GameLaunch.IsTour, "參觀模式");
            Assert.AreEqual(GameStartMode.Sandbox, Root.StartMode, "參觀＝沙盒");
            Assert.AreEqual(CommuteLoop.PlatformId, Root.Location.Id, "從選的地點開始");
            Assert.AreEqual(CommutePhase.Off, Root.Commute.Phase, "通勤不會開始（存檔只在通勤的一天結束時寫）");
            Assert.IsFalse(Root.Overlay.enabled, "除錯面板停用（F 鍵不能開始事件、開始通勤、加數值）");
            Assert.IsNotNull(GameObject.Find("參觀模式的小字"), "畫面上有「參觀模式」");

            // 有角色模型時（主專案）：她的物件剛建好的那幾幀還沒照地點的規則放好（模型載入完成 → 才 RefreshHeroine）；副本的膠囊佔位是馬上就在。等到她出現為止。
            float showDeadline = Time.realtimeSinceStartup + 10f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < showDeadline) yield return null;
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            Assert.IsNotNull(her, "公開的地點：她在");
            LocationSpawnPoint spot = LocationSwitcher.HeroineSpotFor(Root.Location);
            Assert.IsNotNull(spot);
            Assert.Less(Vector3.Distance(her.transform.position, spot.Position), 0.05f, "她在預設的位置");
            Assert.Greater(Root.Passengers.Count, 0, "有背景乘客");

            string before = JsonUtility.ToJson(Root.State.Capture());
            yield return WaitRealSeconds(3f);
            Assert.IsNull(Root.State.ActiveEvent, "沒有事件開始");
            Assert.IsNull(Root.Events.ActiveScript);
            Assert.AreEqual(before, JsonUtility.ToJson(Root.State.Capture()), "關係的數值、事件的紀錄都沒變");
            Assert.IsFalse(SaveSlot.Exists, "沒有寫存檔");
        }

        [UnityTest]
        public IEnumerator Tour_PrivatePlace_SheIsNotThere_NoPassengers_NothingSavedOrStarted()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            PassengerCrowd.DensityOverride = PassengerDensity.Crowded;
            yield return MenuTestUtil.LoadTitle();
            // 從選單走：場景選擇 → 他的住處
            TitleRoot.Current.Controller.Activate("tour");
            Assert.AreEqual("tour", TitleRoot.Current.Controller.Current.Id);
            Assert.IsTrue(TitleRoot.Current.Controller.Activate("loc:" + CommuteLoop.RoomId));
            yield return MenuTestUtil.WaitForGame(GameLaunch.TourScene);
            Assert.AreEqual(CommuteLoop.RoomId, Root.Location.Id);
            Assert.AreEqual(LocationPrivacy.Private, Root.Location.Definition.privacy);
            Assert.IsNotNull(CharacterActor.FindIncludingInactive(CharacterIds.Heroine), "她的模型（或膠囊）有生成");
            // 她剛生成的那一刻（現有的開機流程：先生成、載入完成時再照地點的規則放好或藏起來）可能還在場一兩幀：等一下
            float hideDeadline = Time.realtimeSinceStartup + 2f;
            int frames = 0;
            while (CharacterActor.Find(CharacterIds.Heroine) != null && Time.realtimeSinceStartup < hideDeadline)
            {
                frames++;
                yield return null;
            }
            Assert.IsNull(CharacterActor.Find(CharacterIds.Heroine), "私人的地點：她不在場（R17）");
            if (frames > 0) Debug.Log($"【自動測試】私人的地點：她生成之後過了 {frames} 幀才藏起來（現有的開機流程）");
            Assert.AreEqual(0, Root.Passengers.Count, "私人的地點：沒有乘客（R18），人數設成擁擠也一樣");

            string before = JsonUtility.ToJson(Root.State.Capture());
            yield return WaitRealSeconds(3f);
            Assert.IsNull(Root.State.ActiveEvent, "沒有事件開始");
            Assert.AreEqual(before, JsonUtility.ToJson(Root.State.Capture()), "關係的數值沒變");
            Assert.IsFalse(SaveSlot.Exists, "沒有寫存檔");
        }

        [UnityTest]
        public IEnumerator Tour_PauseMenu_CanChangeLocation_AndTheRulesStillApply()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            PassengerCrowd.DensityOverride = PassengerDensity.Some;
            GameLaunch.StartTour(CommuteLoop.CafeId);
            yield return MenuTestUtil.WaitForGame(GameLaunch.TourScene);
            Assert.IsTrue(GamePause.Request(), "Esc：打開暫停選單");
            yield return null;
            MenuController menu = PauseMenu.Current.Controller;
            CollectionAssert.AreEqual(new[] { "resume", "settings", "tour", "title", "quit" }, menu.Current.Items.Select(i => i.Id).ToList(),
                "參觀模式的暫停選單多一個「換地點」");
            Assert.IsTrue(menu.Activate("tour"));
            Assert.IsTrue(menu.Activate("loc:" + CommuteLoop.RoomId));
            Assert.IsFalse(GamePause.IsPaused, "選了地點就回到遊戲");
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(CommuteLoop.RoomId, Root.Location.Id);
            Assert.IsNull(CharacterActor.Find(CharacterIds.Heroine), "換到私人的地點：她不在場");
            Assert.AreEqual(0, Root.Passengers.Count, "沒有乘客");
            Assert.IsFalse(SaveSlot.Exists);
        }

        [UnityTest]
        public IEnumerator Tour_CafeWithTheBarOpen_OpensTheHalfDoor_WithoutStartingAnything()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            GameLaunch.StartTour(CommuteLoop.CafeId, openBar: true);
            yield return MenuTestUtil.WaitForGame(GameLaunch.TourScene);
            yield return MenuTestUtil.Frames(5);
            Assert.IsNotNull(CafeBar.Current, "在咖啡廳");
            Assert.IsTrue(CafeBar.Current.IsOpen, "吧台開放（矮門打開）");
            Assert.IsNull(Root.State.ActiveEvent, "沒有開始任何事件（一日店長的事件沒有開始）");
        }

        // ================= 暫停 =================

        [UnityTest]
        public IEnumerator Pause_StopsTime_HidesTheGameScreens_AndRestoresTheOriginalScale()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return MenuTestUtil.WaitForGame("Boot");
            Assert.IsNull(GameLaunch.Active, "直接開 Boot（沒有經過標題）：和以前一樣");
            Time.timeScale = 0.5f; // 原本的值不是 1 時，也要還原成原本的值
            try
            {
                Assert.IsTrue(GamePause.Request(), "桌面按 Esc 時呼叫的是這個");
                yield return null;
                Assert.IsTrue(GamePause.IsPaused);
                Assert.AreEqual(0f, Time.timeScale, "時間停住");
                Assert.IsTrue(PauseMenu.Current.IsOpen);
                MenuController menu = PauseMenu.Current.Controller;
                CollectionAssert.AreEqual(new[] { "resume", "settings", "look", "you_look", "title", "quit" }, menu.Current.Items.Select(i => i.Id).ToList());
                Assert.IsFalse(Root.Dialogue.View.enabled, "對話框先藏起來（IMGUI 會畫在選單上面）");
                Assert.IsFalse(Root.Phone.enabled);
                Assert.IsFalse(Root.Overlay.enabled, "除錯面板的 F 鍵暫停時也不能用");
                Assert.IsFalse(Root.Commute.enabled);
                Assert.IsTrue(GamePause.BlocksGameplayInput, "遊戲收不到輸入");
                Assert.IsFalse(GamePause.Request(), "已經開著：不會再開一次");
                yield return MenuTestUtil.Frames(2);
                Assert.AreEqual("回到遊戲", PauseMenu.Current.View.FocusedText, "看得出選到哪一項");

                yield return MenuTestUtil.Press(MenuCommand.Back);
                Assert.IsFalse(GamePause.IsPaused, "Esc：回到遊戲");
                Assert.AreEqual(0.5f, Time.timeScale, 1e-6f, "還原成原本的值");
                Assert.IsTrue(Root.Dialogue.View.enabled, "藏起來的畫面放回來");
                Assert.IsTrue(Root.Phone.enabled);
                Assert.IsTrue(Root.Overlay.enabled);
                Assert.IsTrue(Root.Commute.enabled);
                yield return null;
                Assert.IsFalse(GamePause.BlocksGameplayInput);
            }
            finally
            {
                Time.timeScale = 1f;
            }
        }

        [UnityTest]
        public IEnumerator Pause_DuringAnEvent_Works_AndTheEventContinues()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return MenuTestUtil.WaitForGame("Boot");
            if (!Root.Events.TryStartIgnoringChance(E1DroppedBadge.EventId, out string why))
                Assert.Inconclusive("E1 開始不了（沒有角色模型的副本會這樣）：" + why);
            yield return MenuTestUtil.Frames(3);
            Assert.IsNotNull(Root.Events.ActiveScript, "事件進行中");
            Assert.IsTrue(GamePause.Request(), "事件進行中也可以暫停");
            yield return null;
            Assert.AreEqual(0f, Time.timeScale);
            yield return MenuTestUtil.Press(MenuCommand.Back);
            Assert.IsFalse(GamePause.IsPaused);
            Assert.IsNotNull(Root.Events.ActiveScript, "回到遊戲：事件還在");
        }

        [UnityTest]
        public IEnumerator ReturnToTitle_FromACommute_AsksFirst_AndLeavesNothingFromTheLastGame()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            PassengerCrowd.DensityOverride = PassengerDensity.Some;
            yield return MenuTestUtil.LoadTitle();
            TitleRoot.Current.Controller.Activate("start");
            yield return MenuTestUtil.WaitForGame(GameLaunch.CommuteScene);
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Root.Commute.Phase != CommutePhase.ChooseDeparture && Time.realtimeSinceStartup < deadline) yield return null;
            Root.Commute.StartDay(Root.Commute.Timetable.Departures[0].id);
            yield return null;
            Assert.IsTrue(Root.Locations.IsTransitioning, "換到月台（淡出淡入）");
            // 換地點的淡出淡入中按 Esc：先記著，淡入結束才打開
            Assert.IsFalse(GamePause.Request());
            Assert.IsFalse(GamePause.IsPaused);
            deadline = Time.realtimeSinceStartup + 10f;
            while (!GamePause.IsPaused && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(GamePause.IsPaused, "淡入結束就打開暫停選單");
            Assert.IsFalse(Root.Locations.IsTransitioning);
            Assert.Greater(Root.Passengers.Count, 0, "月台上有乘客");
            yield return null;
            MenuController menu = PauseMenu.Current.Controller;
            Assert.IsTrue(menu.Activate("title"));
            Assert.IsNotNull(menu.Dialog, "有進行中的通勤：先問一次");
            Assert.AreEqual("to_title", menu.Dialog.Id);
            StringAssert.Contains("上一次存檔", menu.Dialog.Message());
            Assert.IsTrue(menu.ActivateDialogButton(1));
            yield return MenuTestUtil.LoadTitleAlreadyLoading();

            Assert.AreEqual(0, Object.FindObjectsByType<GameRoot>().Length, "沒有留下 GameRoot");
            var locations = Object.FindObjectsByType<LocationRoot>();
            Assert.AreEqual(1, locations.Length, "只有標題的背景（上一場的地點不見了）");
            Assert.AreSame(TitleRoot.Current.Background, locations[0]);
            Assert.AreEqual(0, Resources.FindObjectsOfTypeAll<CharacterActor>().Count(a => InLoadedScene(a.gameObject)), "沒有留下角色");
            Assert.AreEqual(0, Object.FindObjectsByType<PassengerCrowd>().Length, "沒有留下乘客");
            Assert.AreEqual(0, Resources.FindObjectsOfTypeAll<CharacterBody>().Count(b => InLoadedScene(b.gameObject)), "乘客的身體也都不見了");
            Assert.IsNull(PauseMenu.Current);
            Assert.IsFalse(GamePause.IsPaused);
            Assert.AreEqual(1f, Time.timeScale, "時間恢復");
            Assert.IsNull(GameLaunch.Active, "這一場結束了");
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "標題的游標是放開的");
        }

        /// <summary>在場景裡（不算資產、不算 DontDestroyOnLoad 裡共用的母版）。</summary>
        static bool InLoadedScene(GameObject go) => go.scene.IsValid() && go.scene.name != "DontDestroyOnLoad";

        static IEnumerator WaitRealSeconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }
    }
}
