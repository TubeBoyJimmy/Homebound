using System.Collections;
using System.Collections.Generic;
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
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 第八批（early）：一個人的回家路，真的 Boot 場景、真的通勤流程，「她的事」用日常那一組小小的假資料（<see cref="DailyPlayTests.Fixture"/>）。
    /// 今天演哪一段用 <see cref="CommuteLoop.EarlyForce"/> 指定（自動事件照舊關著：月台巧遇不會亂入）；照種子發生的日常全部關掉。
    /// <list type="bullet">
    /// <item>她不在的一天：從下班走到當天的總結，月台上演了一段、選了一個選項、當天總結多一句；隔天遇到她時，開場多了那一句。</item>
    /// <item>買了小東西：隔天問她，她答應（收下、熟悉度 +1）和她婉拒（壓力大的日子；好好接受，信任照 R10；東西還在）兩條路。</item>
    /// <item>「直接回家」不會跳過事件：街上還有那一段時先到街上演完，才回到家；車上的那一段演完才問。</item>
    /// <item>她在你這一班時，不會有一個人的那一段，也不會問要不要直接回家；沒有她的事的資料時什麼都沒有。</item>
    /// </list>
    /// 她是膠囊：這些只有對話，沒有要看她本人的東西。
    /// </summary>
    public class EarlyPlayTests
    {
        const string Heroine = CharacterIds.Heroine;

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _savePath;

        static CommuteLoop.DailyForcing Quiet(Mood mood = Mood.Neutral) => new CommuteLoop.DailyForcing
        {
            Habit = string.Empty, Rain = false, Delay = false, Doze = false, BadDay = false, PlainNight = false, SheHasUmbrella = false, Mood = mood,
        };

        static CommuteLoop.EarlyForcing Segment(string id) => new CommuteLoop.EarlyForcing { Segment = id };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】early_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = DailyPlayTests.Fixture();
            yield return LoadBoot();
        }

        static IEnumerator LoadBoot()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = StoryCatalog.Empty;
        }

        // ---- 她不在的一天：演一段、選一個、總結多一句；隔天遇到她，開場多一句 ----

        [UnityTest]
        public IEnumerator AloneDay_PlatformSegment_SummaryNote_TheNextTimeYouMeetHer_YouBringItUp()
        {
            SetHer(RelationshipStage.Chatting, 8, 4);
            DepartureData mine = AloneDay();
            yield return StartDay(mine, Quiet(), Segment("door"));
            Assert.IsTrue(Loop.Early.Alone, "她今天不在這一班");
            yield return WaitForEvent(EarlyLife.Segment("door").EventId);
            RelationshipState before = Her;
            var seen = new List<string>();
            yield return PlayDialogue(seen, "（站到那扇門旁邊等）", "（等車，照平常搭回去）");
            Assert.IsTrue(seen.Any(l => l.Contains("今天是空的")), "那一段的旁白：" + string.Join("／", seen));
            Assert.AreEqual(before.familiarity, Her.familiarity, "她不在場：數值都不動");
            Assert.AreEqual(before.trust, Her.trust);
            Assert.AreEqual("door.stand", Loop.Early.Chosen);
            int seedDay = State.Clock.Day;
            Assert.AreEqual("door.stand", EarlyLife.PendingSeed(State.Relationships, seedDay + 1, State.Story.Rules)?.optionId, "留下下次的話");
            Assert.AreEqual(1, State.Events.History.Count(h => h.eventId == EarlyLife.Segment("door").EventId), "記在發生紀錄裡（兩個禮拜內不重複）");
            yield return FinishToSummary();
            StringAssert.Contains("站到她常站的那扇門旁邊等車", Loop.Summary, "當天總結多一句");

            // 隔天（五天之內）她搭的那一班：月台巧遇的開場，你說起那件事
            Loop.ContinueToNextDay();
            yield return null;
            DepartureData hers = NextDaySheRidesAny(maxDays: 4);
            yield return StartDay(hers, Quiet(), Segment(string.Empty));
            Assert.IsFalse(Loop.Early.Alone, "她在這一班");
            int familiarity = Her.familiarity;
            StartEvent(E10PlatformMeet.EventId);
            seen.Clear();
            yield return PlayDialogue(seen, "只是隨便聊聊。", "辛苦了，回家好好休息。");
            Assert.IsTrue(seen.Any(l => l.Contains("我站到你那扇門去了")), "開場多了那一句：" + string.Join("／", seen));
            Assert.IsTrue(seen.Any(l => l.Contains("我的門")), "她回了一句");
            Assert.AreEqual("seed", Loop.Early.FollowupKind);
            Assert.IsNull(EarlyLife.PendingSeed(State.Relationships, Loop.Today, State.Story.Rules), "說過了就不再提");
            Assert.GreaterOrEqual(Her.familiarity, familiarity + State.Story.Rules.earlyFamiliarity, "熟悉度照日常的上限 +1（另外還有月台巧遇本來的）");
        }

        // ---- 買了小東西，隔天問她：答應／婉拒 ----

        [UnityTest]
        public IEnumerator SmallThing_BoughtOnAnAloneDay_SheSaysYes()
        {
            yield return BuyWarmersOnAnAloneDay();
            DepartureData hers = NextDaySheRidesAny(maxDays: 10);
            yield return StartDay(hers, Quiet(Mood.Neutral), Segment(string.Empty));
            int familiarity = Her.familiarity, affection = Her.affection, trust = Her.trust;
            StartEvent(E10PlatformMeet.EventId);
            var seen = new List<string>();
            yield return PlayDialogue(seen, "（拿出來，問她要不要）", "只是隨便聊聊。", "辛苦了，回家好好休息。");
            Assert.IsTrue(seen.Any(l => l.Contains("暖暖包")), "你拿出來的時候說了是什麼：" + string.Join("／", seen));
            Assert.IsTrue(seen.Any(l => l.Contains("回家的路上，不會冷了") || l.Contains("你記得我的手很冰")), "她收下了");
            Assert.IsNull(EarlyLife.HeldItem(State.Relationships, Loop.Today), "東西給她了");
            Assert.AreEqual("offer", Loop.Early.FollowupKind);
            Assert.AreEqual(affection + 1, Her.affection, "不是禮物：好感只有月台巧遇本來的那一點（E10_Chat 的 relate 2 1 0）");
            Assert.AreEqual(trust, Her.trust, "信任不動");
            Assert.Greater(Her.familiarity, familiarity);
            Assert.IsTrue(Loop.Early.FollowupDone, "一天一次");
        }

        [UnityTest]
        public IEnumerator SmallThing_SheIsStressed_SaysNotToday_YouAcceptIt_YouKeepIt()
        {
            yield return BuyWarmersOnAnAloneDay();
            DepartureData hers = NextDaySheRidesAny(maxDays: 10);
            yield return StartDay(hers, Quiet(Mood.Stressed), Segment(string.Empty));
            int trust = Her.trust;
            StartEvent(E10PlatformMeet.EventId);
            var seen = new List<string>();
            yield return PlayDialogue(seen, "（拿出來，問她要不要）", "好，那下次。", "只是隨便聊聊。", "辛苦了，回家好好休息。");
            Assert.IsTrue(seen.Any(l => l.Contains("今天先不要")), "她說今天先不要：" + string.Join("／", seen));
            Assert.AreEqual(trust + ContentRules.TrustBonusForRespectingRefusal, Her.trust, "好好接受拒絕（R10）");
            Assert.AreEqual("warmer_pack", EarlyLife.HeldItem(State.Relationships, Loop.Today)?.itemId, "暖暖包還在你這裡，改天再問");
            Assert.IsTrue(Loop.Early.FollowupDone, "今天不再問（同一天再問是白目）");
            Assert.AreEqual(1, State.Consent.Log.Count(r => r.RequestId == EarlyLife.OfferRequestId), "只問了一次");
        }

        IEnumerator BuyWarmersOnAnAloneDay()
        {
            SetHer(RelationshipStage.Chatting, 8, 4);
            DepartureData mine = AloneDay();
            yield return StartDay(mine, Quiet(), Segment("warmer"));
            yield return WaitForEvent(EarlyLife.Segment("warmer").EventId);
            int money = State.Story.Money;
            yield return PlayDialogue(new List<string>(), "（買兩個，一個留給她）", "（等車，照平常搭回去）");
            Assert.AreEqual(money - EarlyLife.Option("warmer.two").Cost, State.Story.Money, "花了兩個暖暖包的錢");
            Assert.AreEqual("warmer_pack", EarlyLife.HeldItem(State.Relationships, State.Clock.Day)?.itemId, "一個留給她");
            yield return FinishToSummary();
            StringAssert.Contains("一個留給她", Loop.Summary);
            StringAssert.Contains("支出 −240", Loop.Summary, "當天總結的支出");
            Loop.ContinueToNextDay();
            yield return null;
        }

        // ---- 直接回家：不跳過會發生的事 ----

        [UnityTest]
        public IEnumerator GoHome_FromThePlatform_TheStreetSegmentStillHappens_ThenYouAreHome()
        {
            SetHer(RelationshipStage.Acquaintance, 3, 1);
            DepartureData mine = AloneDay();
            yield return StartDay(mine, Quiet(), Segment("cat"));
            yield return WaitForEvent(EarlyLife.HomeEventId);
            var seen = new List<string>();
            yield return PlayDialogue(seen, "（直接回家）");
            Assert.IsTrue(seen.Any(l => l.Contains("七站，一下子就過去了")), "一句旁白帶過：" + string.Join("／", seen));
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "街上還有那一段：先到街上");
            yield return WaitForEvent(EarlyLife.Segment("cat").EventId);
            yield return PlayDialogue(seen, "（蹲下來，跟牠點個頭）");
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Room && !Root.Locations.IsTransitioning, "演完就回到家");
            Assert.GreaterOrEqual(Loop.CommuteMinute, mine.departureMinute + 10, "時間照這一班到家的時間");
            yield return Press("睡覺");
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase);
            StringAssert.Contains("直接回家", Loop.Summary);
            StringAssert.Contains("跟一隻橘貓點了頭", Loop.Summary, "街上的那一段沒有被跳過");
            // 月台上「她今天不在這一班」那一句只是入口，不算今天發生的事件；街上那一段照算
            StringAssert.Contains("今天發生的事件：1 個", Loop.Summary, "月台那一句不算事件");
        }

        [UnityTest]
        public IEnumerator GoHome_IsAskedOnlyAfterTheTrainSegment_AndNeverWhenSheIsOnYourTrain()
        {
            SetHer(RelationshipStage.Acquaintance, 3, 1);
            DepartureData mine = AloneDay();
            yield return StartDay(mine, Quiet(), Segment("headphones"));
            yield return WaitSeconds(EarlySpec.PlatformDelaySeconds + 1f);
            Assert.IsNull(State.ActiveEvent, "車上有那一段的日子：月台上不問（不能跳過車上的那一段）");
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            for (int i = 0; i < 40 && State.ActiveEvent == null; i++)
            {
                Loop.AdvanceMinutes(1);
                yield return null;
            }
            yield return WaitForEvent(EarlyLife.Segment("headphones").EventId);
            var seen = new List<string>();
            yield return PlayDialogue(seen, "（戴上耳機，放一張很久沒聽的專輯）", "（直接回家）");
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Room && !Root.Locations.IsTransitioning, "車上的那一段演完、選了直接回家：到家");
            yield return Press("睡覺");
            StringAssert.Contains("聽了很久沒聽的那張專輯", Loop.Summary);

            // 她在你這一班：沒有一個人的那一段，也不問要不要直接回家
            Loop.ContinueToNextDay();
            yield return null;
            DepartureData hers = NextDaySheRidesAny(maxDays: 10);
            yield return StartDay(hers, Quiet(), Segment("door"));
            Assert.IsFalse(Loop.Early.Alone);
            yield return WaitSeconds(EarlySpec.PlatformDelaySeconds + 1f);
            Assert.IsNull(State.ActiveEvent, "她在：月台上什麼都不問");
            Assert.AreEqual(0, State.Events.History.Count(h => h.day == Loop.Today && (EarlyLife.IsSegmentEvent(h.eventId) || h.eventId == EarlyLife.HomeEventId)));
        }

        [UnityTest]
        public IEnumerator NoStoryData_NothingAppears_EvenWhenForced()
        {
            StoryContent.Override = StoryCatalog.Empty;
            yield return LoadBoot();
            DepartureData mine = AloneDay();
            yield return StartDay(mine, Quiet(), Segment("door"));
            Assert.IsFalse(Loop.Early.Active, "沒有她的事的資料：一個人的回家路一律不做");
            yield return WaitSeconds(EarlySpec.PlatformDelaySeconds + 1f);
            Assert.IsNull(State.ActiveEvent);
        }

        // ---- 工具（照 DailyPlayTests 的做法）----

        IEnumerator StartDay(DepartureData departure, CommuteLoop.DailyForcing daily, CommuteLoop.EarlyForcing early)
        {
            if (Loop.Phase == CommutePhase.Off) Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.DailyForce = daily;
            Loop.EarlyForce = early;
            Loop.StartDay(departure.id);
            yield return WaitForSwitch();
            yield return null;
        }

        void SetHer(RelationshipStage stage, int familiarity, int affection, int trust = 0)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = familiarity;
            her.affection = affection;
            her.trust = trust;
            State.Relationships.Restore(states);
        }

        /// <summary>從今天起第一個平日，選一班她不搭的車（她搭準時的第一班就換第二班）。時鐘設到那一天。</summary>
        DepartureData AloneDay()
        {
            for (int day = State.Clock.Day; day < State.Clock.Day + 14; day++)
            {
                if (!DailyLife.IsWeekday(day)) continue;
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                foreach (DepartureData d in Loop.Timetable.DeparturesIn(DeparturePeriod.OnTime))
                    if (hers == null || d.id != hers.id) return d;
            }
            Assert.Fail("找不到她不在的那一班");
            return null;
        }

        DepartureData NextDaySheRidesAny(int maxDays)
        {
            for (int day = State.Clock.Day; day <= State.Clock.Day + maxDays; day++)
            {
                if (!DailyLife.IsWeekday(day)) continue;
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Ignore($"{maxDays} 天內她都沒有搭這條線（換一份存檔種子就有）");
            return null;
        }

        void StartEvent(string eventId)
        {
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(eventId, out string why), why);
        }

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        IEnumerator WaitSeconds(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }

        IEnumerator Press(string label)
        {
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == label);
            Assert.IsNotNull(exit, $"找不到出入口「{label}」（{Loop.Phase}）");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, exit)).Accepted);
            yield return WaitForSwitch();
        }

        IEnumerator WaitForEvent(string eventId)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while ((State.ActiveEvent == null || State.ActiveEvent.EventId != eventId) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(State.ActiveEvent, $"事件 {eventId} 應該要開始（{Loop.LastMessage}）");
            Assert.AreEqual(eventId, State.ActiveEvent.EventId);
        }

        IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        IEnumerator FinishToSummary()
        {
            for (int step = 0; step < 30 && Loop.Phase != CommutePhase.DaySummary; step++)
            {
                CommutePhase before = Loop.Phase;
                if (State.ActiveEvent != null) yield return PlayDialogue(new List<string>());
                Loop.SkipPhase();
                yield return WaitForSwitch();
                if (before == CommutePhase.Elevator)
                {
                    float deadline = Time.realtimeSinceStartup + 10f;
                    while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < deadline) yield return null;
                    yield return WaitForSwitch();
                }
            }
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase, "一天走得完");
        }

        IEnumerator ContinueUntilChoiceOrEnd(List<string> seen)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (View.IsChoosing || State.ActiveEvent == null) yield break;
                if (!Root.Dialogue.IsRunning && !View.IsActive) yield break;
                if (View.IsShowingLine)
                {
                    string line = View.Text;
                    if (View.Continue()) seen.Add(line);
                }
            }
            Assert.Fail("對話卡住了：沒有出現選項，也沒有結束。看過的台詞：" + string.Join("／", seen));
        }

        IEnumerator Choose(string option)
        {
            Assert.IsTrue(View.IsChoosing, $"應該要出現選項「{option}」");
            yield return null;
            int index = View.Options.ToList().IndexOf(option);
            Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」：{string.Join("／", View.Options)}");
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, index)).Accepted);
        }

        /// <summary>照順序選這些選項；選完之後還有選單的話，每次選第一個。</summary>
        IEnumerator PlayDialogue(List<string> seen, params string[] choices)
        {
            foreach (string option in choices)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                yield return Choose(option);
            }
            for (int guard = 0; guard < 8; guard++)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                if (!View.IsChoosing || State.ActiveEvent == null) break;
                yield return null;
                Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, 0)).Accepted);
            }
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "事件結束了");
        }
    }
}
