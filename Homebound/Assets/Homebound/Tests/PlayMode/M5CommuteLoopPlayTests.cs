using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// M5 第二批：通勤的一天。從月台上車、搭到住家站、下車、出站、回家、搭電梯、睡覺、存檔、進入隔天；
    /// 她只在她搭的那一班；末班車過了午夜日期不會錯；到站時事件還沒結束不會卡死；出入口擁擠時也對得到準心；讀檔繼續。
    /// 測試直接推進時鐘和流程，不等真實時間；存檔寫到暫存資料夾。
    /// </summary>
    public class M5CommuteLoopPlayTests
    {
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】commute_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            // 等她出現（模型載入要幾秒；沒有模型時是膠囊佔位），之後換地點才找得到她
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
        }

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        /// <summary>
        /// 測試不看事件時：把進行中的事件收掉，等它的對話真的停下來（對話停了，通勤的時間才會繼續走）。
        /// 沒有事件時什麼都不做。
        /// </summary>
        IEnumerator DismissEvent()
        {
            if (Root.Events.ActiveScript != null) Object.Destroy(Root.Events.ActiveScript.gameObject);
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((Root.State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(Root.State.ActiveEvent, "事件收得掉");
            Assert.IsFalse(Root.Dialogue.IsRunning, "事件收掉之後，它的對話也停了");
        }

        /// <summary>對準出入口按 E（經過意圖路由器的「按壓」），然後等換地點。</summary>
        IEnumerator Press(string label)
        {
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == label);
            Assert.IsNotNull(exit, $"找不到出入口「{label}」（{Loop.Phase}）：{string.Join("、", Loop.Exits.Where(e => e != null).Select(e => e.InteractableName))}");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, exit)).Accepted);
            yield return WaitForSwitch();
        }

        string OtherDepartureThanHers()
        {
            DepartureData hers = Loop.HeroineSchedule.DepartureOn(Root.State.Seed, Root.State.Clock.Day);
            return Loop.Timetable.Departures.First(d => hers == null || d.id != hers.id && d.period == DeparturePeriod.OnTime).id;
        }

        /// <summary>找一天她會搭這條線（從今天往後找），把時鐘設到那天的傍晚；回傳她搭的班次。</summary>
        DepartureData MoveToADaySheRides()
        {
            for (int day = Root.State.Clock.Day; day < Root.State.Clock.Day + 14; day++)
            {
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(Root.State.Seed, day);
                if (hers == null) continue;
                Root.State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail("兩週內找不到她搭車的日子");
            return null;
        }

        bool HeroinePresent => CharacterActor.Find(CharacterIds.Heroine) != null;

        [UnityTest]
        public IEnumerator FullDay_FromPlatformToBed_SavesAndMovesToTheNextDay()
        {
            int day = Root.State.Clock.Day;
            Loop.Begin();
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            Loop.StartDay(OtherDepartureThanHers());
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase);
            Assert.AreEqual(CommuteLoop.PlatformId, Root.Location.Id);
            Assert.IsFalse(HeroinePresent, "她今天不搭這一班");

            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.IsTrue(Loop.TrainArrived);
            yield return Press("上車");
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase);
            Assert.AreEqual(CommuteLoop.CarId, Root.Location.Id);
            Assert.AreEqual(PassengerDensity.Crowded, Root.Passengers.Density, "準時下班的電車很擠");

            Loop.AdvanceMinutes(120);
            Assert.IsTrue(Loop.AtStation);
            Assert.AreEqual(Loop.Plan.HomeStation, Loop.Station, "到住家站");
            Assert.AreEqual(Loop.Plan.ToClock(Loop.Plan.ArrivalMinute(Loop.Plan.HomeStation)), (Root.State.Clock.Day, Root.State.Clock.MinuteOfDay), "時鐘照班表走");

            yield return Press("下車");
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase);
            yield return Press("出站");
            Assert.AreEqual(CommutePhase.Street, Loop.Phase);
            Assert.AreEqual(CommuteLoop.StreetId, Root.Location.Id);
            yield return Press("回家");
            Assert.AreEqual(CommutePhase.Elevator, Loop.Phase);
            PressButton five = Object.FindObjectsByType<PressButton>().FirstOrDefault(b => b.InteractableName == CommuteLoop.HomeFloorButton);
            Assert.IsNotNull(five, "電梯裡要有 5 樓按鈕");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, five)).Accepted);
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < deadline) yield return null;
            yield return WaitForSwitch();
            Assert.AreEqual(CommuteLoop.RoomId, Root.Location.Id);
            yield return Press("睡覺");

            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase);
            Assert.IsTrue(Loop.LastSaveSucceeded);
            Assert.AreEqual(day + 1, Root.State.Clock.Day, "進入隔天");
            SaveData saved = SaveSlot.Read(out string error);
            Assert.IsNotNull(saved, error);
            Assert.AreEqual(day + 1, saved.day, "存檔是隔天開始的時候");
            Loop.ContinueToNextDay();
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
        }

        [UnityTest]
        public IEnumerator Heroine_IsOnlyOnHerOwnTrain_AndGoesHomeSeparately()
        {
            DepartureData hers = MoveToADaySheRides();
            Loop.Begin();
            Loop.AutoEventsEnabled = false; // 這個測試只看她在哪裡，不讓事件跳出來
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            Assert.IsTrue(Loop.Plan.HeroineRides);
            Assert.IsTrue(HeroinePresent, "她在出發的月台等同一班車");
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Assert.IsTrue(HeroinePresent, "車上也有她");
            Loop.AdvanceMinutes(120);
            yield return Press("下車");
            Assert.IsFalse(HeroinePresent, "下車之後各自回家");
            yield return Press("出站");
            Assert.IsFalse(HeroinePresent, "街上沒有她");
            yield return Press("回家");
            Assert.IsFalse(HeroinePresent, "電梯裡沒有她");
        }

        [UnityTest]
        public IEnumerator LastTrain_CrossesMidnight_ButKeepsTheDepartureDay()
        {
            int day = Root.State.Clock.Day;
            Loop.Begin();
            Loop.AutoEventsEnabled = false; // 這個測試只看日期
            string last = Loop.Timetable.DeparturesIn(DeparturePeriod.LastTrain)[0].id;
            Loop.StartDay(last);
            yield return WaitForSwitch();
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Assert.AreEqual(PassengerDensity.Few, Root.Passengers.Density, "末班車人很少");
            Loop.AdvanceMinutes(240);
            Assert.AreEqual(Loop.Plan.HomeStation, Loop.Station);
            Assert.AreEqual(day + 1, Root.State.Clock.Day, "到站時已經過了午夜");
            Assert.AreEqual(day, Loop.Plan.Day, "但今天還是出發那天");
            Assert.AreEqual(day, Root.Locations.PassengerSeedDay, "乘客也照出發那天安排");
            Loop.SkipPhase(); // 下車
            yield return WaitForSwitch();
            Loop.SkipPhase(); // 出站
            yield return WaitForSwitch();
            Loop.SkipPhase(); // 回家
            yield return WaitForSwitch();
            Loop.SkipPhase(); // 5 樓
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < deadline) yield return null;
            yield return WaitForSwitch();
            Loop.SkipPhase(); // 睡覺
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase);
            Assert.AreEqual(day + 1, Root.State.Clock.Day, "隔天是出發那天的下一天，不會跳過一天");
        }

        [UnityTest]
        public IEnumerator EventAtTheHomeStation_HoldsTheTrain_UntilItEndsAndHandsAreFree()
        {
            DepartureData hers = MoveToADaySheRides();
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Loop.AdvanceMinutes(240);
            Assert.AreEqual(Loop.Plan.HomeStation, Loop.Station);

            // 到站之後才開始 E1（除錯觸發）：員工證掉在地上，你撿起來。
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E1DroppedBadge.EventId, out string why), why);
            yield return null;
            var e1 = (E1DroppedBadge)Root.Events.ActiveScript;
            Assert.IsTrue(Root.Router.Submit(Intent.Grab(HandSide.Right, e1.Badge)).Accepted);

            LocationExit exit = Loop.Exits.First(e => e.InteractableName == "下車");
            Root.Router.Submit(Intent.Press(HandSide.Right, exit));
            yield return null;
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase, "事件還沒結束，下不了車（電車在站上等）");
            StringAssert.Contains("事件", Loop.LastMessage);

            Object.Destroy(Root.Events.ActiveScript.gameObject); // 事件結束
            yield return null;
            Root.Router.Submit(Intent.Press(HandSide.Right, exit));
            yield return null;
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase, "手上還拿著員工證，下不了車");
            StringAssert.Contains("拿著", Loop.LastMessage);

            Assert.IsTrue(Root.Router.Submit(Intent.Release(HandSide.Right)).Accepted);
            yield return Press("下車");
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase, "放下東西之後就下得了車，不會卡死");
        }

        [UnityTest]
        public IEnumerator Exits_CanBeAimedAt_EvenInACrowdedTrain()
        {
            Loop.Begin();
            Loop.AutoEventsEnabled = false; // 這個測試只看出入口
            Loop.StartDay(Loop.Timetable.DeparturesIn(DeparturePeriod.OnTime)[0].id);
            yield return WaitForSwitch();
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return null;
            AssertAimable("上車");
            yield return Press("上車");
            Assert.AreEqual(PassengerDensity.Crowded, Root.Passengers.Density);
            Loop.AdvanceMinutes(240);
            Assert.AreEqual(Loop.Plan.HomeStation, Loop.Station);
            yield return null;
            Assert.IsTrue(Loop.Exits.Any(e => e.InteractableName == "下車" && LocationAudit.CanAimAt(Root.Location.Walkable, e)),
                "擁擠的車廂裡，至少有一道車門的「下車」對得到準心");
            yield return Press("下車");
            yield return null;
            AssertAimable("出站");
            yield return Press("出站");
            yield return null;
            AssertAimable("回家");
            yield return Press("回家");
            Loop.SkipPhase();
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < deadline) yield return null;
            yield return WaitForSwitch();
            yield return null;
            AssertAimable("睡覺");
        }

        void AssertAimable(string label)
        {
            Physics.SyncTransforms();
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == label);
            Assert.IsNotNull(exit, $"找不到出入口「{label}」");
            Assert.IsTrue(LocationAudit.CanAimAt(Root.Location.Walkable, exit), $"「{label}」從走得到的位置對不到準心");
        }

        /// <summary>
        /// 和她搭同一班、擁擠的車廂裡發生 E1（E1 改成看機率之後，測試用除錯觸發開始）：員工證對得到準心、撿得起來、還得了，
        /// 對話走完之後電車繼續開，到得了住家站。
        /// </summary>
        [UnityTest]
        public IEnumerator SharedRide_E1InACrowdedCar_CanBeFinished_AndTheTrainGoesOn()
        {
            DepartureData hers = MoveToADaySheRides();
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            Root.State.Relationships.SetMood(CharacterIds.Heroine, Mood.Neutral); // StartDay 會擲當天的心情，要在之後設
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Assert.AreEqual(PassengerDensity.Crowded, Root.Passengers.Density, "準時下班的電車很擠");
            Loop.AdvanceMinutes(1);
            Assert.IsFalse(Loop.AtStation, "開車了，在兩站之間");
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E1DroppedBadge.EventId, out string why), why);
            var e1 = Root.Events.ActiveScript as E1DroppedBadge;
            Assert.IsNotNull(e1, "E1 的事件腳本沒有建立");
            yield return null;
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();
            Assert.IsTrue(LocationAudit.CanAimAt(Root.Location.Walkable, e1.Badge), "擁擠的車廂裡，員工證也對得到準心");

            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            Assert.IsTrue(Root.Router.Submit(Intent.Grab(HandSide.Right, e1.Badge)).Accepted);
            Assert.IsTrue(Root.Router.Submit(Intent.Offer(HandSide.Right, heroine.GetComponent<CharacterPresence>())).Accepted, "還給她");
            // 對話：一直繼續，有選項就選最後一個，直到事件結束
            float deadline = Time.realtimeSinceStartup + 20f;
            var view = Root.Dialogue.View;
            while (Root.State.ActiveEvent != null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (view.IsChoosing) Root.Router.Submit(Intent.Choose(view, view.Options.Count - 1));
                else if (view.IsShowingLine) view.Continue();
            }
            Assert.IsNull(Root.State.ActiveEvent, "E1 走得完");
            Loop.AdvanceMinutes(120);
            Assert.AreEqual(Loop.Plan.HomeStation, Loop.Station, "事件結束後電車繼續開，到得了住家站");
            yield return Press("下車");
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase);
        }

        /// <summary>
        /// 真的從通勤場景開機：停在選班次、她不在、鍵盤是選選項的狀態；用「選擇」意圖（和按數字鍵一樣）選一班她沒搭的車，
        /// 讓時間照真實的每一幀走（加快 20 倍），電車自己進站、開車、一站一站停，到住家站。
        /// </summary>
        [UnityTest]
        public IEnumerator CommuteScene_Boots_NumberKeyChoice_AndTheTrainRunsInRealTime()
        {
            yield return SceneManager.LoadSceneAsync("Commute", LoadSceneMode.Single);
            yield return null;
            yield return null;
            Assert.AreEqual(GameStartMode.Commute, Root.StartMode);
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            Assert.IsNull(CharacterActor.Find(CharacterIds.Heroine), "選班次的時候她不在");
            Assert.IsTrue(Root.Desktop.InDialogue, "選班次時鍵盤在選選項，不能走路");

            DepartureData hers = Loop.HeroineSchedule.DepartureOn(Root.State.Seed, Root.State.Clock.Day);
            DepartureData pick = Loop.Timetable.Departures.First(d => hers == null || d.id != hers.id);
            int index = Root.Dialogue.View.Options.ToList().FindIndex(o => o.Contains(GameClock.Format(pick.departureMinute)));
            Assert.GreaterOrEqual(index, 0, string.Join("／", Root.Dialogue.View.Options));
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(Root.Dialogue.View, index)).Accepted);
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase);
            Assert.AreEqual(pick.id, Loop.Plan.Departure.id);

            Time.timeScale = 20f;
            try
            {
                float deadline = Time.realtimeSinceStartup + 20f;
                while (!Loop.TrainArrived && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(Loop.TrainArrived, "時間到了電車自己進站");
                yield return Press("上車");
                deadline = Time.realtimeSinceStartup + 30f;
                int stops = 0;
                bool wasAtStation = Loop.AtStation;
                while (!(Loop.AtStation && Loop.Station == Loop.Plan.HomeStation) && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    if (Loop.AtStation && !wasAtStation) stops++;
                    wasAtStation = Loop.AtStation;
                }
                Assert.AreEqual(Loop.Plan.HomeStation, Loop.Station, "照真實時間一站一站開到住家站");
                Assert.AreEqual(Loop.Plan.StationCount - 1, stops, "每一站都停");
            }
            finally
            {
                Time.timeScale = 1f;
            }
        }

        /// <summary>有存檔時，通勤場景的第一個選項是「繼續上次的進度」：選了就讀檔、從存檔那一天開始，而且不會再問一次。</summary>
        [UnityTest]
        public IEnumerator CommuteScene_ContinueOption_LoadsTheSaveOnce()
        {
            Root.State.Clock.Set(3, CommuteLoop.NextDayStartMinute);
            SaveSlot.Write(Root.State.Capture());
            yield return SceneManager.LoadSceneAsync("Commute", LoadSceneMode.Single);
            yield return null;
            yield return null;
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            StringAssert.Contains("繼續上次的進度", Root.Dialogue.View.Options[0]);
            GameRoot before = Root;
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(Root.Dialogue.View, 0)).Accepted);

            float deadline = Time.realtimeSinceStartup + 15f;
            while ((Root == null || Root == before || !Root.LoadedFromSave) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            yield return null;
            Assert.IsTrue(Root.LoadedFromSave, "重新載入場景、讀了存檔");
            Assert.AreEqual(3, Root.State.Clock.Day, "從存檔的那一天開始");
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            Assert.IsFalse(Root.Dialogue.View.Options.Any(o => o.Contains("繼續")), "讀過檔就不再問「繼續」");
        }

        [UnityTest]
        public IEnumerator FiveDays_InARow_ThenLoadTheSave_AndContinue()
        {
            int day = Root.State.Clock.Day;
            // 隔天是「下一個通勤日」：週末跳過（M5 第四批），所以星期一開始的五天之後是下星期一
            RouteSettings calendar = Root.State.Route.Settings;
            int expected = day;
            Loop.Begin();
            for (int d = 0; d < 5; d++)
            {
                for (int step = 0; step < 40 && Loop.Phase != CommutePhase.DaySummary; step++)
                {
                    // 事件照機率自動發生：這個測試只看每一天走不走得完，發生了就收掉（它的對話也會停）
                    yield return DismissEvent();
                    CommutePhase phaseBefore = Loop.Phase;
                    Loop.SkipPhase();
                    yield return WaitForSwitch();
                    if (phaseBefore == CommutePhase.Elevator)
                    {
                        // 剛按了 5 樓：等電梯到
                        float deadline = Time.realtimeSinceStartup + 10f;
                        while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < deadline) yield return null;
                        yield return WaitForSwitch();
                    }
                }
                Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase, $"第 {d + 1} 天走得完");
                expected = calendar.NextCommuteDay(expected);
                Assert.AreEqual(expected, Root.State.Clock.Day);
                Assert.IsTrue(calendar.IsCommuteDay(Root.State.Clock.Day), "隔天一定是通勤日");
                Loop.ContinueToNextDay();
            }
            Assert.AreEqual(Weekday.Monday, GameClock.WeekdayOf(day), "這個測試從星期一開始");
            Assert.AreEqual(day + 7, expected, "星期一到星期五五天，之後是下星期一");

            SaveData before = SaveSlot.Read(out string error);
            Assert.IsNotNull(before, error);
            Assert.AreEqual(expected, before.day, "最後一天結束時存的是下一個通勤日開始");

            GameRoot.PendingLoad = before;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return null;
            Assert.AreEqual(expected, Root.State.Clock.Day, "讀檔後從存檔的那一天繼續");
            Assert.IsNull(GameRoot.PendingLoad, "讀過一次就清掉，下一次開機不會再讀");
        }
    }
}
