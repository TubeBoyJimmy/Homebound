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
    /// M5 關係的階梯：月台巧遇（E10）、E4 加班巧遇、E8 交換聯絡方式。
    /// 事件在通勤循環裡開始（除錯觸發 F11 用的同一個方法，跳過機率，其他條件照樣要符合）；
    /// 對話選項經過意圖路由器，里程碑經過同意閘門。
    /// 另外測自動觸發的接線：月台擲骰、她不在的班次不擲、一趟車最多一個事件、事件被收掉時對話跟著停、
    /// 除錯觸發照班次的時段（E4 只在加班的班次）。
    /// </summary>
    public class M5RelationshipLadderPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        static readonly string[] RelationshipEvents = { E10PlatformMeet.EventId, E4OvertimeMeet.EventId, E8ExchangeContacts.EventId };

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】ladder_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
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
        }

        // ---- 通勤 ----

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        IEnumerator Press(string label)
        {
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == label);
            Assert.IsNotNull(exit, $"找不到出入口「{label}」（{Loop.Phase}）");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, exit)).Accepted);
            yield return WaitForSwitch();
        }

        /// <summary>從今天往後找她搭車的日子（可以指定時段），把時鐘設到那天的傍晚；回傳她搭的班次。</summary>
        DepartureData NextDaySheRides(DeparturePeriod? period = null)
        {
            for (int day = State.Clock.Day; day < State.Clock.Day + 28; day++)
            {
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null || period.HasValue && hers.period != period.Value) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail($"四週內找不到她搭{period}的日子");
            return null;
        }

        /// <summary>搭她那一班：到月台、設定她今天的心情（StartDay 會擲心情，所以在之後設）。自動事件關掉，由測試自己開始事件。</summary>
        IEnumerator StartHerDay(DepartureData hers, Mood mood, bool autoEvents = false)
        {
            if (Loop.Phase == CommutePhase.Off) Loop.Begin();
            Loop.AutoEventsEnabled = autoEvents;
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            State.Relationships.SetMood(Heroine, mood);
            Assert.IsTrue(Loop.Plan.HeroineRides);
            Assert.IsNotNull(CharacterActor.Find(Heroine), "她在月台等同一班車");
        }

        IEnumerator Board()
        {
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.IsTrue(Loop.TrainArrived, "電車進站了");
            yield return Press("上車");
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase);
        }

        /// <summary>把今天剩下的流程跳完（搭到住家站、回家、睡覺、存檔），回到隔天選班次。</summary>
        IEnumerator FinishTheDay()
        {
            for (int step = 0; step < 30 && Loop.Phase != CommutePhase.ChooseDeparture; step++)
            {
                Assert.IsNull(State.ActiveEvent, "跳過這一天時不應該有事件");
                CommutePhase before = Loop.Phase;
                Loop.SkipPhase();
                yield return WaitForSwitch();
                if (before == CommutePhase.Elevator)
                {
                    float deadline = Time.realtimeSinceStartup + 10f;
                    while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < deadline) yield return null;
                    yield return WaitForSwitch();
                }
            }
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase, "一天走得完");
        }

        /// <summary>和除錯面板 F11 一樣：開始這裡現在能發生的關係事件（跳過機率），並確認開始的是哪一個。</summary>
        void StartRelationshipEvent(string expected)
        {
            Assert.IsTrue(Root.Events.TryStartAnyIgnoringChance(RelationshipEvents), Root.Events.LastMessage);
            Assert.IsNotNull(State.ActiveEvent);
            Assert.AreEqual(expected, State.ActiveEvent.EventId);
        }

        // ---- 對話 ----

        /// <summary>一直按「繼續」，直到出現選項或事件結束；看過的台詞加進 seen。</summary>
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

        /// <summary>依序選這些選項（經過意圖路由器），最後確認事件結束、時間可以繼續走。回傳看過的台詞。</summary>
        IEnumerator PlayDialogue(List<string> seen, params string[] choices)
        {
            foreach (string option in choices)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                Assert.IsTrue(View.IsChoosing, $"應該要出現選項「{option}」。看過的台詞：{string.Join("／", seen)}");
                yield return null; // 選項出現的那一幀不能選
                int index = View.Options.ToList().IndexOf(option);
                Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」：{string.Join("／", View.Options)}");
                IntentResult result = Root.Router.Submit(Intent.Choose(View, index));
                Assert.IsTrue(result.Accepted, result.ToString());
            }
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsFalse(View.IsChoosing, $"還有選項沒選：{string.Join("／", View.Options)}");
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "事件結束了");
        }

        /// <summary>直接設定她的關係（測試只看某一階時用；正式的階段只能經過里程碑前進）。</summary>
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

        EventDefinition Definition(string eventId) => State.Events.Events.First(e => e.id == eventId);

        // ---- 階梯 ----

        /// <summary>
        /// E1 打招呼被拒絕（整份存檔只發生一次），之後照樣走得到「朋友」：
        /// 月台巧遇打招呼 → 點頭之交；另一天月台上聊開 → 聊得來（只搭準時班次也走得到）；再一天聊幾句之後，車上交換聯絡方式 → 朋友。
        /// </summary>
        [UnityTest]
        public IEnumerator Ladder_E1GreetingRefused_StillReachesFriends_OnTheCommute()
        {
            var seen = new List<string>();

            // 1. 沙盒的車廂裡：E1，她很累，打招呼被拒絕 → 好好接受 → 道謝
            State.Relationships.SetMood(Heroine, Mood.Tired);
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E1DroppedBadge.EventId, out string why), why);
            var e1 = (E1DroppedBadge)Root.Events.ActiveScript;
            CharacterActor heroine = CharacterActor.Find(Heroine);
            Assert.IsTrue(Root.Router.Submit(Intent.Grab(HandSide.Right, e1.Badge)).Accepted);
            Assert.IsTrue(Root.Router.Submit(Intent.Offer(HandSide.Right, heroine.GetComponent<CharacterPresence>())).Accepted);
            yield return PlayDialogue(seen, "你好，我也常搭這班車。", "沒關係，好好休息。", "不客氣。");
            Assert.AreEqual(RelationshipStage.Recognized, Her.stage, "E1 的招呼被拒絕，還是認得臉");
            Assert.AreEqual(ContentRules.TrustBonusForRespectingRefusal, Her.trust, "好好接受拒絕，信任增加（R10）");
            Assert.IsFalse(Root.Events.TryStartIgnoringChance(E1DroppedBadge.EventId, out why), "E1 整份存檔只發生一次");

            // 2. 她搭的那一班：月台巧遇，打招呼 → 點頭之交
            yield return StartHerDay(NextDaySheRides(), Mood.Neutral);
            StartRelationshipEvent(E10PlatformMeet.EventId);
            yield return PlayDialogue(seen, "（點頭）你好。");
            Assert.AreEqual(RelationshipStage.Acquaintance, Her.stage, "月台上打了招呼：點頭之交");
            Assert.IsFalse(Root.Events.TryStartAnyIgnoringChance(RelationshipEvents), "同一天不會再有月台巧遇");
            StringAssert.Contains("冷卻中", Root.Events.LastMessage);
            yield return FinishTheDay();

            // 3. 另一天：月台上聊開 → 聊得來
            yield return StartHerDay(NextDaySheRides(), Mood.Neutral);
            StartRelationshipEvent(E10PlatformMeet.EventId);
            yield return PlayDialogue(seen, "今天也是這班車啊。等車的時候聊聊吧？", "辛苦了，我也差不多。");
            Assert.AreEqual(RelationshipStage.Chatting, Her.stage, "第一次真正聊開：聊得來");
            yield return FinishTheDay();

            // 4. 再一天：月台上聊幾句（熟悉度、好感到了 E8 的門檻），車上交換聯絡方式 → 朋友
            yield return StartHerDay(NextDaySheRides(), Mood.Neutral);
            StartRelationshipEvent(E10PlatformMeet.EventId);
            yield return PlayDialogue(seen, "辛苦了，回家好好休息。");
            EventDefinition e8 = Definition(E8ExchangeContacts.EventId);
            Assert.GreaterOrEqual(Her.familiarity, e8.minimumFamiliarity, "熟悉度到了 E8 的門檻");
            Assert.GreaterOrEqual(Her.affection, e8.minimumAffection, "好感到了 E8 的門檻");
            yield return Board();
            StartRelationshipEvent(E8ExchangeContacts.EventId);
            yield return PlayDialogue(seen, "那個……要不要交換聯絡方式？電車誤點的時候也可以說一聲。", "很可愛啊。");
            Assert.AreEqual(RelationshipStage.Friends, Her.stage, "交換了聯絡方式：朋友");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "contacts_exchanged"));
            Assert.IsFalse(Root.Events.TryStartIgnoringChance(E8ExchangeContacts.EventId, out why), "已經是朋友，E8 不會再出現");
        }

        /// <summary>點頭之交時，她累了：聊開的請求被婉拒（R6），她說了理由；好好接受信任增加（R10），階段不變。</summary>
        [UnityTest]
        public IEnumerator Talk_SheIsTired_Declines_RespectingAddsTrust()
        {
            SetHer(RelationshipStage.Acquaintance, 5, 3);
            yield return StartHerDay(NextDaySheRides(), Mood.Tired);
            StartRelationshipEvent(E10PlatformMeet.EventId);
            var seen = new List<string>();
            yield return PlayDialogue(seen, "今天也是這班車啊。等車的時候聊聊吧？", "沒關係，那改天再聊。");
            Assert.AreEqual(RelationshipStage.Acquaintance, Her.stage);
            Assert.AreEqual(ContentRules.TrustBonusForRespectingRefusal, Her.trust);
            Assert.IsTrue(seen.Any(l => l.Contains("累")), "她說了理由：" + string.Join("／", seen));
        }

        /// <summary>E8：她心情好時由她提出，你可以婉拒（R5、R6），婉拒不扣分，階段不變；之後隔兩天才會再發生。</summary>
        [UnityTest]
        public IEnumerator E8_SheOffersWhenHappy_YouCanDecline_WithoutPenalty()
        {
            SetHer(RelationshipStage.Chatting, 10, 6, 3);
            yield return StartHerDay(NextDaySheRides(), Mood.Happy);
            yield return Board();
            StartRelationshipEvent(E8ExchangeContacts.EventId);
            var seen = new List<string>();
            yield return ContinueUntilChoiceOrEnd(seen);
            CollectionAssert.AreEqual(new[] { "好啊，我也正想問。", "抱歉，我想再等等。" }, View.Options, "她提出邀請：答應和婉拒都要出現（R6）");
            yield return PlayDialogue(seen, "抱歉，我想再等等。");
            Assert.AreEqual(RelationshipStage.Chatting, Her.stage);
            Assert.AreEqual((10, 6, 3), (Her.familiarity, Her.affection, Her.trust), "婉拒她不扣分");
            Assert.IsFalse(Root.Events.TryStartIgnoringChance(E8ExchangeContacts.EventId, out string why));
            StringAssert.Contains("冷卻中", why);
        }

        /// <summary>E8：她壓力大時，你開口問，她說下次吧（R6）；好好接受信任增加（R10）。</summary>
        [UnityTest]
        public IEnumerator E8_YouAskWhenSheIsStressed_SheSaysNextTime()
        {
            SetHer(RelationshipStage.Chatting, 10, 6);
            yield return StartHerDay(NextDaySheRides(), Mood.Stressed);
            yield return Board();
            StartRelationshipEvent(E8ExchangeContacts.EventId);
            var seen = new List<string>();
            yield return PlayDialogue(seen, "那個……要不要交換聯絡方式？電車誤點的時候也可以說一聲。", "好，沒問題。");
            Assert.AreEqual(RelationshipStage.Chatting, Her.stage);
            Assert.AreEqual(ContentRules.TrustBonusForRespectingRefusal, Her.trust);
            Assert.IsTrue(seen.Any(l => l.Contains("下次")), "她說下次：" + string.Join("／", seen));
        }

        // ---- 自動觸發的接線 ----

        /// <summary>
        /// 月台的時段照機率挑事件：她站在月台上時開始月台巧遇（測試把這份記憶體裡的機率設成 1，不改內容檔）。
        /// 對話進行中時間停住、電車不會進站；對話結束後時間繼續、電車進站。
        /// </summary>
        [UnityTest]
        public IEnumerator PlatformRoll_StartsTheMeet_AndHoldsTheTrainUntilItEnds()
        {
            Definition(E10PlatformMeet.EventId).chance = 1;
            yield return StartHerDay(NextDaySheRides(), Mood.Neutral, autoEvents: true);
            for (int i = 0; i < 10 && State.ActiveEvent == null; i++) yield return null;
            Assert.IsNotNull(State.ActiveEvent, "她在月台上：月台巧遇自動開始");
            Assert.AreEqual(E10PlatformMeet.EventId, State.ActiveEvent.EventId);
            int minute = Loop.CommuteMinute;
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.AreEqual(minute, Loop.CommuteMinute, "對話進行中時間停住");
            Assert.IsFalse(Loop.TrainArrived, "電車不會在對話中進站");

            yield return PlayDialogue(new List<string>(), "（移開視線，看看電車什麼時候來）");
            Assert.AreEqual(RelationshipStage.Recognized, Her.stage, "沒有打招呼，階段不變");
            yield return Board();
        }

        /// <summary>她不搭的班次：月台上不擲（機率設成 1 也不會有事件）。</summary>
        [UnityTest]
        public IEnumerator PlatformRoll_NothingOnATrainSheDoesNotTake()
        {
            Definition(E10PlatformMeet.EventId).chance = 1;
            Loop.Begin();
            DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, State.Clock.Day);
            Loop.StartDay(Loop.Timetable.Departures.First(d => hers == null || d.id != hers.id).id);
            yield return WaitForSwitch();
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsNull(CharacterActor.Find(Heroine), "她不搭這班");
            Assert.IsNull(State.ActiveEvent, "她不在，就沒有月台巧遇");
            yield return Board();
        }

        /// <summary>
        /// 一趟車最多自動發生一個事件：加班的班次上 E4 和 E1 的機率都設成 1，第一段發生 E4（優先度比 E1 高），
        /// 結束後一路開到住家站，E1 不會再跳出來。
        /// </summary>
        [UnityTest]
        public IEnumerator OneAutoEventPerRide_OvertimeMeetComesFirst()
        {
            Definition(E10PlatformMeet.EventId).chance = 0;
            Definition(E4OvertimeMeet.EventId).chance = 1;
            Definition(E1DroppedBadge.EventId).chance = 1;
            yield return StartHerDay(NextDaySheRides(DeparturePeriod.Overtime), Mood.Neutral, autoEvents: true);
            yield return Board();
            Loop.AdvanceMinutes(1);
            Assert.IsNotNull(State.ActiveEvent, "第一段就發生事件");
            Assert.AreEqual(E4OvertimeMeet.EventId, State.ActiveEvent.EventId, "E4 的優先度比 E1 高");
            yield return PlayDialogue(new List<string>(), "（點頭回應）");

            Loop.AdvanceMinutes(240);
            Assert.IsNull(State.ActiveEvent, "一趟車最多一個自動事件");
            Assert.AreEqual(Loop.Plan.HomeStation, Loop.Station, "一路開到住家站");
            CollectionAssert.AreEqual(new[] { E4OvertimeMeet.EventId }, State.Events.History.Select(r => r.eventId).ToArray());
        }

        /// <summary>除錯觸發照班次的時段：沙盒（18:40）不能開始 E4；加班的班次上可以。</summary>
        [UnityTest]
        public IEnumerator DebugTrigger_E4_OnlyOnOvertimeTrains()
        {
            Assert.IsFalse(Root.Events.TryStartIgnoringChance(E4OvertimeMeet.EventId, out string why));
            StringAssert.Contains("時段不符", why);

            yield return StartHerDay(NextDaySheRides(DeparturePeriod.Overtime), Mood.Neutral);
            yield return Board();
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E4OvertimeMeet.EventId, out why), why);
            Assert.AreEqual(Loop.Plan.Day, State.Events.History.Last().day, "發生紀錄記在出發那天");
            yield return PlayDialogue(new List<string>(), "你也加班到這麼晚啊。");
            Assert.AreEqual(RelationshipStage.Acquaintance, Her.stage, "加班的電車上打了招呼：點頭之交");
        }

        /// <summary>
        /// 真的從通勤場景開機，馬上選她那一班（她的模型可能還在載入）：月台的擲骰結果和事件導演算出來的一樣，
        /// 而且不會因為她還沒出現就把這一天的機會用掉。預設存檔的第 0 天是月台巧遇（STATUS.md §8 第 34 項）。
        /// </summary>
        [UnityTest]
        public IEnumerator CommuteScene_FirstDay_HerTrain_PlatformRollMatchesTheDirector()
        {
            yield return SceneManager.LoadSceneAsync("Commute", LoadSceneMode.Single);
            yield return null;
            yield return null;
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, State.Clock.Day);
            Assert.IsNotNull(hers, "預設存檔第 0 天她有搭車");
            var plan = new CommuteDayPlan(Loop.Timetable, Loop.HeroineSchedule, State.Seed, State.Clock.Day, hers.id);
            EventDefinition expected = State.Events.Select(new EventContext
            {
                Seed = State.Seed,
                Day = plan.Day,
                SlotId = plan.PlatformSlotId,
                LocationId = CommuteLoop.PlatformId,
                Privacy = LocationPrivacy.Public,
                Period = plan.Period,
                CharacterPresent = true,
            }, e => CommuteLoop.IsAutoEvent(e.id));

            int index = View.Options.ToList().FindIndex(o => o.Contains(GameClock.Format(hers.departureMinute)));
            Assert.GreaterOrEqual(index, 0, string.Join("／", View.Options));
            float chosenAt = Time.realtimeSinceStartup;
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, index)).Accepted);
            yield return WaitForSwitch();

            float deadline = Time.realtimeSinceStartup + 40f;
            while (State.ActiveEvent == null && !Loop.TrainArrived && Time.realtimeSinceStartup < deadline) yield return null;
            float waited = Time.realtimeSinceStartup - chosenAt;
            if (expected == null)
            {
                Assert.IsNull(State.ActiveEvent, "事件導演算出來這一天月台上沒有事件");
                yield break;
            }
            Assert.IsNotNull(State.ActiveEvent, $"應該要開始 {expected.id}（等了 {waited:F1} 秒，電車{(Loop.TrainArrived ? "先進站了" : "還沒進站")}）");
            Assert.AreEqual(expected.id, State.ActiveEvent.EventId);
            Assert.IsFalse(Loop.TrainArrived);
        }

        /// <summary>Boot 場景（沙盒）也可以試月台巧遇：換到月台（F8 用的同一個方法），再開始關係事件（F11）。</summary>
        [UnityTest]
        public IEnumerator Sandbox_PlatformMeet_FromTheDebugKeys()
        {
            Assert.IsTrue(Root.Locations.TryEnter(Root.Content.FindLocation(CommuteLoop.PlatformId), LocationRoot.DefaultSpawnId, out string why), why);
            yield return WaitForSwitch();
            Assert.IsNotNull(CharacterActor.Find(Heroine), "沙盒的月台上有她");
            StartRelationshipEvent(E10PlatformMeet.EventId);
            yield return PlayDialogue(new List<string>(), "（移開視線，看看電車什麼時候來）");
        }

        /// <summary>只有對話的事件被提早收掉（例如換場景）：它的對話跟著停，對話框清掉，通勤的時間繼續走。</summary>
        [UnityTest]
        public IEnumerator DialogueEvent_RemovedEarly_StopsItsDialogue()
        {
            yield return StartHerDay(NextDaySheRides(), Mood.Neutral);
            StartRelationshipEvent(E10PlatformMeet.EventId);
            yield return ContinueUntilChoiceOrEnd(new List<string>());
            Assert.IsTrue(View.IsChoosing);

            Object.Destroy(Root.Events.ActiveScript.gameObject);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Root.Dialogue.IsRunning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Dialogue.IsRunning, "對話停了");
            Assert.IsNull(State.ActiveEvent);
            Assert.IsFalse(View.IsChoosing, "選項清掉了");
            yield return Board();
        }
    }
}
