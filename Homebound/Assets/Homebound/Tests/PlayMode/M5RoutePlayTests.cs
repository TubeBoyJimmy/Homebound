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
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// M5 第四批：路線骨幹。她答應一起去之後的分支（咖啡廳 → 送她到路口 → 各自回家；或一起回你家）、
    /// 可以重複的約會、告白（還不到時候 → 之後再問）、戒心與壞結局、期限與結局、手機。
    /// 平常跑的這些測試直接設定關係階段，再實際走過那一段流程（選項經過意圖路由器、同意經過同意閘門）；
    /// 一天一天用真的骰子從頭玩到結局的版本在 <see cref="M5RouteBotTests"/>（要指定才跑）。
    /// </summary>
    public class M5RoutePlayTests
    {
        const string Heroine = CharacterIds.Heroine;

        const string AskFirstDate = "車站前那家咖啡廳好像開到很晚。下車之後，要不要一起去坐一下？";
        /// <summary>再約一次（go_out）：M5 第五批之後問句不指定地點，她答應之後才選去哪裡。</summary>
        const string AskGoOut = "今天下車之後，要不要再一起去哪裡坐坐？";
        /// <summary>選去處的第一個選項（主要的目的地）：咖啡廳。這個檔案的測試走的都是咖啡廳。</summary>
        const string WhereCafe = "站前那家咖啡廳。";
        const string Confess = "有件事，想趁今天告訴你。";
        const string AskComeOver = "我家就在前面。要不要上來喝杯茶再回去？";
        const string GoodbyeDating = "路上小心。車上見。";
        const string GoodbyeLovers = "路上小心。到家傳訊息給我。";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        bool HeroinePresent => CharacterActor.Find(Heroine) != null;
        readonly List<LocationVisit> _visits = new List<LocationVisit>();
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】route_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _visits.Clear();
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            State.Signals.LocationEntered += _visits.Add;
        }

        [TearDown]
        public void TearDown()
        {
            if (Root != null) State.Signals.LocationEntered -= _visits.Add;
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
        }

        /// <summary>約會的路線一定要有咖啡廳：內容清單裡沒有它就直接失敗（不能悄悄跳過，路線的主幹會沒人驗）。</summary>
        void RequireCafe()
        {
            Assert.IsNotNull(Root.Content.FindLocation(CommuteLoop.CafeId), "內容清單裡沒有咖啡廳（cafe）：約會的路線走不了");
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

        /// <summary>從 fromDay 往後找她搭車的日子（可以指定時段），把時鐘設到那天的傍晚；回傳她搭的班次。</summary>
        DepartureData NextDaySheRides(DeparturePeriod? period = null, int? fromDay = null)
        {
            int start = Mathf.Max(State.Clock.Day, fromDay ?? 0);
            for (int day = start; day < start + 42; day++)
            {
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null || period.HasValue && hers.period != period.Value) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail($"六週內找不到她搭{period}的日子");
            return null;
        }

        /// <summary>搭她那一班：到月台、設定她今天的心情（StartDay 會擲心情，所以在之後設）。自動事件關掉，由測試自己開始事件。</summary>
        IEnumerator StartHerDay(DepartureData hers, Mood mood)
        {
            if (Loop.Phase == CommutePhase.Off) Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            State.Relationships.SetMood(Heroine, mood);
        }

        IEnumerator Board()
        {
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.IsTrue(Loop.TrainArrived, "電車進站了");
            yield return Press("上車");
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase);
        }

        IEnumerator RideHomeAndAlight()
        {
            Loop.AdvanceMinutes(24 * 60);
            Assert.IsTrue(Loop.AtStation && Loop.Station == Loop.Plan.HomeStation, "到住家站");
            yield return Press("下車");
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase);
        }

        /// <summary>從電梯按 5 樓，等到進了房間。</summary>
        IEnumerator ElevatorToRoom()
        {
            Assert.AreEqual(CommutePhase.Elevator, Loop.Phase);
            Loop.SkipPhase();
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < deadline) yield return null;
            yield return WaitForSwitch();
            Assert.AreEqual(CommuteLoop.RoomId, Root.Location.Id);
        }

        /// <summary>把今天剩下的流程跳完（一個人：搭到住家站、回家、睡覺），停在當天總結（還沒進隔天）。</summary>
        IEnumerator FinishToSummary()
        {
            for (int step = 0; step < 30 && Loop.Phase != CommutePhase.DaySummary; step++)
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
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase, "一天走得完");
        }

        IEnumerator FinishTheDay()
        {
            yield return FinishToSummary();
            Loop.ContinueToNextDay();
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
        }

        IEnumerator WaitForEvent(string eventId)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (State.ActiveEvent == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(State.ActiveEvent, $"事件 {eventId} 應該要開始（{Loop.LastMessage}）");
            Assert.AreEqual(eventId, State.ActiveEvent.EventId);
        }

        IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        // ---- 對話 ----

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

        /// <summary>依序選這些選項（經過意圖路由器），最後確認事件結束。看過的台詞加進 seen。</summary>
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

        /// <summary>直接設定她的關係（測試只看某一段時用；正式的階段只能經過里程碑前進）。</summary>
        void SetHer(RelationshipStage stage, int familiarity, int affection, int trust = 0, int wariness = 0, int strikes = 0)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = familiarity;
            her.affection = affection;
            her.trust = trust;
            her.wariness = wariness;
            her.strikes = strikes;
            her.avoidDaysLeft = 0;
            State.Relationships.Restore(states);
        }

        void StartEvent(string eventId)
        {
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(eventId, out string why), why);
            Assert.AreEqual(eventId, State.ActiveEvent.EventId);
        }

        static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>
        /// 在車上邀她去咖啡廳（你問），她答應；回傳後已經到了住家站的月台。
        /// 再約一次（go_out）時她答應之後會問去哪裡（M5 第五批）：選咖啡廳（第一個選項）。第一次約會固定是咖啡廳，不會問。
        /// </summary>
        IEnumerator InviteOnTheTrain(List<string> seen, string askOption)
        {
            yield return Board();
            StartEvent(E11AfterWorkInvite.EventId);
            if (askOption == AskGoOut) yield return PlayDialogue(seen, askOption, WhereCafe);
            else yield return PlayDialogue(seen, askOption);
            Assert.IsNotNull(State.Company.Current, "她答應了：今天有同行。看過的台詞：" + string.Join("／", seen));
            Assert.AreEqual(CommuteLoop.CafeId, State.Company.Current.DestinationId);
            Assert.IsTrue(Loop.Accompanied);
            yield return RideHomeAndAlight();
        }

        /// <summary>住家站月台 → 咖啡廳 → 坐下 → 約會的對話（選這些選項）；結束後人還在咖啡廳。</summary>
        IEnumerator CafeDate(List<string> seen, params string[] choices)
        {
            yield return Press("出站");
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase);
            Assert.AreEqual(CommuteLoop.CafeId, Root.Location.Id);
            Assert.IsTrue(HeroinePresent, "她在咖啡廳");
            SeatSpot mine = Root.Location.GetComponentsInChildren<SeatSpot>().FirstOrDefault(s => s.name == CommuteLoop.CafePlayerSeatName);
            Assert.IsNotNull(mine, "咖啡廳要有你的座位");
            IntentResult sit = Root.Router.Submit(Intent.Sit(mine));
            Assert.IsTrue(sit.Accepted, sit.ToString());
            yield return WaitForEvent(E12CafeDate.EventId);
            yield return PlayDialogue(seen, choices);
        }

        // ---- 邀約 → 咖啡廳 → 送她到路口 → 各自回家 ----

        /// <summary>
        /// 朋友：在車上問她要不要去咖啡廳，她答應（第一次約會的里程碑 → 曖昧）→ 住家站月台她在你旁邊 → 咖啡廳她坐著等你 →
        /// 你坐下、約會的事件開始 → 離開 → 路口道別 → 她回家 → 你回家睡覺 → 隔天照常。
        /// </summary>
        [UnityTest]
        public IEnumerator Invite_Accepted_Cafe_Farewell_ThenHomeAlone()
        {
            RequireCafe();
            var seen = new List<string>();
            SetHer(RelationshipStage.Friends, 15, 12);
            DepartureData hers = NextDaySheRides();
            int day = State.Clock.Day;
            yield return StartHerDay(hers, Mood.Neutral);
            Assert.IsTrue(Loop.HeroineOnTrain);
            Assert.IsFalse(Loop.Accompanied, "還沒問之前沒有同行");

            yield return InviteOnTheTrain(seen, AskFirstDate);
            Assert.AreEqual(RelationshipStage.Dating, Her.stage, "她答應了第一次約會：曖昧");
            Assert.AreEqual("first_date", State.Company.Current.RequestId);
            Assert.AreEqual(day, State.Company.Current.Day);

            // 住家站月台：她和你一起下車，站在你旁邊
            CharacterActor heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(heroine, "她和你一起下車了");
            Assert.Less(FlatDistance(heroine.transform.position, StationPlatformSpec.HeroineAlightPosition), 0.05f, "她站在下車後的位置");
            Assert.Less(FlatDistance(heroine.transform.position, Root.Rig.Body.position), 2.0f, "就在你旁邊");

            // 咖啡廳：她坐在約會那一桌等你；你還沒坐下就想走，她在等你
            yield return Press("出站");
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase);
            heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(heroine, "她在咖啡廳");
            if (!heroine.IsPlaceholder)
            {
                Assert.IsTrue(heroine.Body.IsSeated, "她已經坐下了");
                Assert.AreEqual(CommuteLoop.CafeHeroineSeatName, heroine.Body.Seat.name);
            }
            LocationVisit cafeVisit = _visits.Last();
            Assert.AreEqual(CommuteLoop.CafeId, cafeVisit.LocationId);
            Assert.AreEqual(LocationPrivacy.Public, cafeVisit.Privacy);
            CollectionAssert.Contains(cafeVisit.Participants, Heroine);
            LocationExit leave = Loop.Exits.First(e => e.InteractableName == "離開");
            Root.Router.Submit(Intent.Press(HandSide.Right, leave));
            yield return null;
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase, "她在等你坐下，還不能走");
            StringAssert.Contains("她在等你", Loop.LastMessage);

            // 坐到她對面：約會的事件開始
            int trust = Her.trust, affection = Her.affection;
            SeatSpot mine = Root.Location.GetComponentsInChildren<SeatSpot>().First(s => s.name == CommuteLoop.CafePlayerSeatName);
            IntentResult sit = Root.Router.Submit(Intent.Sit(mine));
            Assert.IsTrue(sit.Accepted, sit.ToString());
            yield return WaitForEvent(E12CafeDate.EventId);
            yield return PlayDialogue(seen, "我也是第一次來。", "是好的不一樣嗎？");
            Assert.AreEqual(trust + 3, Her.trust, "守約：信任增加");
            Assert.AreEqual(affection, Her.affection, "第八批：約會的事件本身不加好感（離開時照約會的評分給）");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "date_1"));

            // 離開 → 送她到路口：道別的事件自己開始
            yield return Press("離開");
            // 第八批：離開時約會結束、評分（沒有她的事的資料時只看新鮮感和心情）：好感照等級加，那一句話照等級說
            DateScore score = State.Story.LastDate;
            Assert.IsNotNull(score, "離開咖啡廳時約會結束、評分");
            Assert.AreEqual(CommuteLoop.CafeId, score.VenueId);
            Assert.AreEqual(State.Story.Rules.noveltyFirstVisit, score.PointsOf("新鮮感"), "第一次來：新鮮感");
            Assert.GreaterOrEqual(Her.affection, affection + score.Affection, "評分的好感加上去了");
            Assert.AreEqual(CommutePhase.Farewell, Loop.Phase);
            Assert.AreEqual(CommuteLoop.StreetId, Root.Location.Id);
            Assert.Less(FlatDistance(Root.Rig.Body.position, HomeStreetSpec.JunctionSpot), 0.3f, "你站在路口");
            heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(heroine, "她在路口");
            Assert.Less(FlatDistance(heroine.transform.position, HomeStreetSpec.HeroineJunctionSpot), 0.05f);
            yield return WaitForEvent(E9Farewell.EventId);
            Assert.AreEqual(day, State.ActiveEvent.Day, "道別算在出發那天");
            yield return PlayDialogue(seen, GoodbyeDating);

            // 她回家了（淡出淡入）：同行結束，你從路口自己走回去
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "她回家之後換成回家的路");
            Assert.IsFalse(HeroinePresent, "她回家了");
            Assert.IsNull(State.Company.Current, "同行結束");
            Assert.IsFalse(Loop.Accompanied);
            Assert.IsTrue(Loop.Exits.Any(e => e.InteractableName == "回家"));
            Assert.AreEqual(RelationshipStage.Dating, Her.stage);

            yield return FinishToSummary();
            Assert.IsTrue(Loop.LastSaveSucceeded);
            Assert.AreEqual(Ending.None, Loop.EndingOnScreen);
            PhoneMessage night = State.Phone.Messages.LastOrDefault();
            Assert.IsNotNull(night, "第一次約會的那天晚上，她傳了訊息");
            Assert.AreEqual(day, night.day);
            Assert.AreEqual(Homebound.Runtime.Phone.PhoneTexts.AfterFirstDate, night.text);
            RideRecord ride = State.Phone.Rides.Last();
            Assert.AreEqual(hers.id, ride.departureId);
            Assert.IsTrue(ride.met);
            SaveData saved = SaveSlot.Read(out string error);
            Assert.IsNotNull(saved, error);
            Assert.AreEqual(SaveData.CurrentVersion, saved.version);
            Assert.IsTrue(saved.phoneMessages.Any(m => m.day == day && m.text == Homebound.Runtime.Phone.PhoneTexts.AfterFirstDate), "訊息寫進存檔");

            // 隔天照常：沒有同行
            Loop.ContinueToNextDay();
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            Assert.IsNull(State.Company.Current);
        }

        /// <summary>
        /// 加班的電車上她坐著；她答應一起走之後，和你一起下車時要站在月台上——她的座位跟著車廂刪掉了，
        /// 不能維持坐姿浮在半空中（<see cref="CharacterBody.ResetToStanding"/>）。
        /// </summary>
        [UnityTest]
        public IEnumerator SeatedOnTheTrain_ThenAlightsWithYou_SheStandsOnThePlatform()
        {
            var seen = new List<string>();
            SetHer(RelationshipStage.Dating, 20, 20, trust: 12);
            yield return StartHerDay(NextDaySheRides(DeparturePeriod.Overtime), Mood.Neutral);
            yield return Board();
            CharacterActor heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(heroine);
            if (heroine.IsPlaceholder) Assert.Ignore("沒有女主角的模型（膠囊不會坐）");
            Assert.IsTrue(heroine.Body.IsSeated, "加班的電車比較空，她坐著");
            Animator animator = heroine.Body.Animator;
            float seatedHips = animator.GetBoneTransform(HumanBodyBones.Hips).position.y;

            StartEvent(E11AfterWorkInvite.EventId);
            yield return PlayDialogue(seen, AskGoOut, WhereCafe);
            Assert.IsNotNull(State.Company.Current, string.Join("／", seen));
            yield return RideHomeAndAlight();
            yield return null;
            yield return null;

            heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(heroine, "她和你一起下車了");
            Assert.IsFalse(heroine.Body.IsSeated);
            Assert.IsFalse(animator.GetBool(CharacterAnimatorIds.SeatedParameter), "動畫不在坐姿");
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(CharacterAnimatorIds.StandIdle), "她站著");
            float standingHips = animator.GetBoneTransform(HumanBodyBones.Hips).position.y;
            Assert.Greater(standingHips, 0.8f, $"髖關節在站著的高度（坐著時是 {seatedHips:F2}）");
            Assert.Greater(standingHips, seatedHips + 0.2f);
            Assert.Less(FlatDistance(heroine.transform.position, StationPlatformSpec.HeroineAlightPosition), 0.05f, "站在下車後的位置，沒有被拉回舊座位");
            Assert.IsFalse(heroine.Body.LapBag != null && heroine.Body.LapBag.activeSelf, "坐著才有的通勤包收起來了");
            Assert.IsTrue(ReferenceEquals(heroine.Body.Seat, null), "失效的座位參考清掉了");
        }

        /// <summary>她心情好時由她提出，你婉拒：不扣分、沒有同行，下車後各自回家（R5、R6）。</summary>
        [UnityTest]
        public IEnumerator SheOffers_YouDecline_NoCompany_EachGoesHome()
        {
            var seen = new List<string>();
            SetHer(RelationshipStage.Friends, 15, 12, trust: 6);
            yield return StartHerDay(NextDaySheRides(), Mood.Happy);
            yield return Board();
            StartEvent(E11AfterWorkInvite.EventId);
            yield return PlayDialogue(seen, "抱歉，今天有點事。");
            Assert.AreEqual(ConsentOutcome.Declined, State.Consent.Log.Last().Outcome);
            Assert.AreEqual(Heroine, State.Consent.Log.Last().InitiatorId, "是她提出的");
            // 她開口的那一句照時段說（period()）：末班車上不會說「今天難得這麼早做完」
            string opening = Loop.Plan.Period == DeparturePeriod.OnTime ? "難得這麼早做完"
                : Loop.Plan.Period == DeparturePeriod.Overtime ? "總算做完了" : "都這個時間了";
            Assert.IsTrue(seen.Any(line => line.Contains(opening)), $"{Loop.Plan.Period} 的班次，她應該說「…{opening}…」：{string.Join("／", seen)}");
            Assert.IsNull(State.Company.Current, "你婉拒了：沒有同行");
            Assert.AreEqual(RelationshipStage.Friends, Her.stage);
            Assert.AreEqual(6, Her.trust, "婉拒不扣分");
            Assert.AreEqual(0, Her.wariness);

            yield return RideHomeAndAlight();
            Assert.IsFalse(HeroinePresent, "下車後各自回家");
            yield return Press("出站");
            Assert.AreEqual(CommutePhase.Street, Loop.Phase, "沒有同行：直接回家的路");
            Assert.IsFalse(HeroinePresent);
        }

        /// <summary>
        /// 曖昧之後可以一直約（go_out 不是里程碑）；告白被說「還不到時候」不扣分、戒心不增加，之後再約、再問，條件夠了她就答應 → 戀人。
        /// </summary>
        [UnityTest]
        public IEnumerator Dating_ConfessNotYet_ThenDateAgain_AndSheSaysYes()
        {
            RequireCafe();
            var seen = new List<string>();
            // 好感 18：這一趟邀約 +1、咖啡廳（第八批：離開時照評分給，第一次來是普通 +2）、路口 +1 之後是 22，還不到告白要的 26；
            // 下一趟（邀約 +1、咖啡廳又是普通 +2、路口 +1）是 26，就夠了
            SetHer(RelationshipStage.Dating, 20, 18, trust: 12);

            // 第一次：好感還不夠 → 還不到時候
            yield return StartHerDay(NextDaySheRides(), Mood.Neutral);
            int firstDay = Loop.Plan.Day;
            yield return InviteOnTheTrain(seen, AskGoOut);
            Assert.AreEqual("go_out", State.Company.Current.RequestId);
            Assert.AreEqual(RelationshipStage.Dating, Her.stage, "再約一次不是里程碑");
            yield return CafeDate(seen, "我也是第一次來。", "是好的不一樣嗎？");
            yield return Press("離開");
            yield return WaitForEvent(E9Farewell.EventId);
            int trustBefore = Her.trust;
            yield return PlayDialogue(seen, Confess, "當然。我不急，你慢慢想。");
            ConsentResolution refused = State.Consent.Log.Last(r => r.RequestId == "confess");
            Assert.AreEqual(ConsentOutcome.NotYet, refused.Outcome, "好感還不夠：還不到時候");
            Assert.AreEqual(RelationshipStage.Dating, Her.stage);
            Assert.AreEqual(trustBefore + ContentRules.TrustBonusForRespectingRefusal, Her.trust, "好好接受：信任增加，不扣分");
            Assert.AreEqual(0, Her.wariness, "她拒絕你，戒心不會增加");
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "她回家了");
            yield return FinishTheDay();
            Assert.AreEqual(Homebound.Runtime.Phone.PhoneTexts.AfterConfessionNotYet, State.Phone.Messages.Last(m => m.day == firstDay).text,
                "那天晚上她傳了訊息：不是敷衍你");

            // 之後再約（邀約的事件冷卻 2 天）、再問：這次好感夠了
            DepartureData hers = NextDaySheRides(fromDay: firstDay + 2);
            yield return StartHerDay(hers, Mood.Neutral);
            Assert.GreaterOrEqual(Loop.Plan.Day, firstDay + 2);
            yield return InviteOnTheTrain(seen, AskGoOut);
            yield return CafeDate(seen, "跟你一樣。", "願意說的話，我聽。");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "date_2"), "第二次約會是另一段對話");
            yield return Press("離開");
            yield return WaitForEvent(E9Farewell.EventId);
            yield return PlayDialogue(seen, Confess);
            Assert.AreEqual(ConsentOutcome.Accepted, State.Consent.Log.Last(r => r.RequestId == "confess").Outcome,
                $"好感 {Her.affection}、信任 {Her.trust}：她答應了。看過的台詞：{string.Join("／", seen)}");
            Assert.AreEqual(RelationshipStage.Lovers, Her.stage, "告白成功：戀人");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "confessed"));
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "她回家了");
            yield return FinishToSummary();
            Assert.AreEqual(Ending.None, Loop.EndingOnScreen, "剛成為戀人：好結局還要再過幾天");
            Assert.AreEqual(Loop.Plan.Day, State.Route.LoversSinceDay);
            Assert.AreEqual(Homebound.Runtime.Phone.PhoneTexts.AfterConfession, State.Phone.Messages.Last().text);
        }

        // ---- 來你家（Private，一般版本）----

        /// <summary>
        /// 戀人：道別時問她要不要來你家，她答應 → 同行的目的地換成你的住處 → 公寓門口、電梯、房間她都在，
        /// 「進入地點」訊號是 Private、兩人在場 → 一般版本的事件（她自己到沙發坐下）→ 她回家 → 你才能睡覺。
        /// 特地搭末班車：下車時已經過了午夜，同行、事件用的「今天」都還要是出發那天，她才進得了門（R17 的閘門看的是那一天）。
        /// </summary>
        [UnityTest]
        public IEnumerator ComeOver_Accepted_SheEntersYourRoom_ThenGoesHome()
        {
            RequireCafe();
            var seen = new List<string>();
            SetHer(RelationshipStage.Lovers, 40, 40, trust: 30);
            yield return StartHerDay(NextDaySheRides(DeparturePeriod.LastTrain), Mood.Neutral);
            int day = Loop.Plan.Day;
            yield return InviteOnTheTrain(seen, AskGoOut);
            Assert.AreEqual(day + 1, State.Clock.Day, "末班車：下車時時鐘已經過了午夜");
            Assert.AreEqual(day, State.Company.Current.Day, "同行算在出發那天");
            yield return CafeDate(seen, "我也是第一次來。", "是好的不一樣嗎？");
            yield return Press("離開");
            yield return WaitForEvent(E9Farewell.EventId);
            yield return PlayDialogue(seen, AskComeOver);
            Assert.AreEqual(ConsentOutcome.Accepted, State.Consent.Log.Last(r => r.RequestId == "come_over").Outcome, string.Join("／", seen));
            Assert.AreEqual(CommuteLoop.RoomId, State.Company.Current.DestinationId, "同行的目的地換成你的住處");

            // 公寓門口（路上用淡出淡入帶過）
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "一起到公寓門口");
            CharacterActor heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(heroine, "她在公寓門口");
            Assert.Less(FlatDistance(heroine.transform.position, HomeStreetSpec.HeroineEntranceSpot), 0.05f);
            Assert.Less(FlatDistance(Root.Rig.Body.position, HomeStreetSpec.ApartmentEntranceSpot), 0.3f);

            // 電梯（Public）：她一起搭
            yield return Press("回家");
            Assert.AreEqual(CommutePhase.Elevator, Loop.Phase);
            Assert.IsTrue(HeroinePresent, "她一起搭電梯");

            // 你的住處（Private）：她在場，訊號是 Private、兩人在場
            yield return ElevatorToRoom();
            Assert.IsTrue(HeroinePresent, "她進了你的住處");
            LocationVisit visit = _visits.Last();
            Assert.AreEqual(CommuteLoop.RoomId, visit.LocationId);
            Assert.AreEqual(LocationPrivacy.Private, visit.Privacy);
            CollectionAssert.AreEquivalent(new[] { CharacterIds.Player, Heroine }, visit.Participants);

            // 一般版本的事件：自己開始；事件裡沒有任何接觸的同意
            yield return WaitForEvent(E13Visit.EventId);
            Assert.AreEqual(day, State.ActiveEvent.Day);
            Assert.IsFalse(State.ActiveEvent.HasConsent("come_over"), "同行只代表她在場；這個事件裡沒有任何預先的同意（R11）");
            int consentsBefore = State.Consent.Log.Count;
            yield return PlayDialogue(seen, "隨便坐。我去泡茶。", "晚上看起來像一條會動的光。", "路上小心。到家跟我說一聲。");
            Assert.AreEqual(consentsBefore, State.Consent.Log.Count, "一般版本沒有問任何事");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "visited"));

            // 她回家了：同行結束，你可以睡覺
            yield return WaitUntil(() => !HeroinePresent && !Root.Locations.IsTransitioning, "她回家了");
            Assert.IsNull(State.Company.Current);
            Root.Locations.RefreshHeroine();
            Assert.IsFalse(HeroinePresent, "沒有同行，她不會再出現在你的住處");
            yield return Press("睡覺");
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase);
            Assert.AreEqual(Homebound.Runtime.Phone.PhoneTexts.AfterVisit, State.Phone.Messages.Last().text);
        }

        /// <summary>
        /// R17 的閘門（不經過通勤流程，直接換地點）：她答應去咖啡廳，不等於答應去你家；她答應來你家，那一天進得去，隔天就不算。
        /// </summary>
        [UnityTest]
        public IEnumerator PrivateRoom_OnlyWithCompanyToThatPlace_ThatDay()
        {
            var seen = new List<string>();
            LocationDefinition room = Root.Content.FindLocation(CommuteLoop.RoomId);
            LocationDefinition street = Root.Content.FindLocation(CommuteLoop.StreetId);
            SetHer(RelationshipStage.Lovers, 40, 40, trust: 30);
            State.Relationships.SetMood(Heroine, Mood.Neutral);

            // 沙盒的車廂：她答應去咖啡廳
            StartEvent(E11AfterWorkInvite.EventId);
            yield return PlayDialogue(seen, AskGoOut, WhereCafe);
            Assert.AreEqual(CommuteLoop.CafeId, State.Company.Current.DestinationId);
            Assert.IsTrue(Root.Locations.TryEnter(room, LocationRoot.DefaultSpawnId, out string why), why);
            yield return WaitForSwitch();
            Assert.IsFalse(HeroinePresent, "答應去咖啡廳，不等於答應去你家（R11、R17）");
            CollectionAssert.AreEqual(new[] { CharacterIds.Player }, _visits.Last().Participants);
            Assert.IsFalse(Root.Locations.HeroineMayEnterPrivate(Root.Location));

            // 街上：道別的事件裡問她，她答應來你家
            Assert.IsTrue(Root.Locations.TryEnter(street, LocationRoot.DefaultSpawnId, out why), why);
            yield return WaitForSwitch();
            Assert.IsTrue(HeroinePresent);
            StartEvent(E9Farewell.EventId);
            yield return PlayDialogue(seen, AskComeOver);
            Assert.AreEqual(CommuteLoop.RoomId, State.Company.Current.DestinationId, string.Join("／", seen));
            Assert.IsTrue(Root.Locations.TryEnter(room, LocationRoot.DefaultSpawnId, out why), why);
            yield return WaitForSwitch();
            Assert.IsTrue(HeroinePresent, "她答應了來你家：進得去");
            Assert.AreEqual(LocationPrivacy.Private, _visits.Last().Privacy);
            CollectionAssert.Contains(_visits.Last().Participants, Heroine);

            // 隔天：昨天的答應不算（R11）
            State.Clock.Set(State.Clock.Day + 1, CommuteLoop.NextDayStartMinute);
            Assert.IsTrue(Root.Locations.TryEnter(street, LocationRoot.DefaultSpawnId, out why), why);
            yield return WaitForSwitch();
            Assert.IsTrue(Root.Locations.TryEnter(room, LocationRoot.DefaultSpawnId, out why), why);
            yield return WaitForSwitch();
            Assert.IsFalse(HeroinePresent, "隔天：昨天的同行不算");
            CollectionAssert.AreEqual(new[] { CharacterIds.Player }, _visits.Last().Participants);
        }

        /// <summary>
        /// 她來你家、坐到沙發上的樣子（2026-12-09 量到、修掉的兩件事；這一批她才第一次能坐在這裡）：
        /// 座面原本 0.40 公尺，她的髖關節比座面高 16.6 公分（正常是 9–11 公分），整個人懸空 7.6 公分；
        /// 座墊深 0.56 公尺，她靠著椅背坐時膝蓋還在座墊上方，小腿整個穿進沙發。
        /// 現在座面和電車長椅一樣高、她坐在座墊中間。她旁邊的座位照樣可以坐、可以站起來（U16）。
        /// 座位用事件實際的選法（<see cref="E13Visit.SitOnNearestSeat"/>）；她是照規則進來的（她答應了來你家）。
        /// </summary>
        [UnityTest]
        public IEnumerator ComeOver_SheSitsOnTheSofa_NotFloating_LegsInFrontOfIt_AndTheSeatBesideHerIsUsable()
        {
            var seen = new List<string>();
            LocationDefinition room = Root.Content.FindLocation(CommuteLoop.RoomId);
            LocationDefinition street = Root.Content.FindLocation(CommuteLoop.StreetId);
            SetHer(RelationshipStage.Lovers, 40, 40, trust: 30);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            Assert.IsTrue(Root.Locations.TryEnter(street, LocationRoot.DefaultSpawnId, out string why), why);
            yield return WaitForSwitch();
            Assert.IsTrue(HeroinePresent);
            StartEvent(E9Farewell.EventId);
            yield return PlayDialogue(seen, AskComeOver);
            Assert.AreEqual(CommuteLoop.RoomId, State.Company.Current?.DestinationId, string.Join("／", seen));
            Assert.IsTrue(Root.Locations.TryEnter(room, LocationRoot.DefaultSpawnId, out why), why);
            yield return WaitForSwitch();
            CharacterActor heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(heroine, "她答應了來你家：進得去");
            if (heroine.IsPlaceholder) Assert.Ignore("沒有女主角的模型（膠囊不會坐）");

            Assert.IsTrue(E13Visit.SitOnNearestSeat(heroine), "她到沙發坐下");
            SeatSpot seat = heroine.Body.Seat;
            Animator animator = heroine.Body.Animator;
            yield return WaitUntil(() => animator.GetCurrentAnimatorStateInfo(0).IsName(CharacterAnimatorIds.SitIdle) && !animator.IsInTransition(0), "她坐好了");
            yield return null;
            yield return null;

            Rect sofa = Rect.MinMaxRect(HisRoomSpec.Sofa.XMin, HisRoomSpec.Sofa.ZMin, HisRoomSpec.Sofa.XMax, HisRoomSpec.Sofa.ZMax);
            Assert.IsTrue(sofa.Contains(new Vector2(seat.SitPosition.x, seat.SitPosition.z)), "她坐的是沙發");
            float hipsAboveSeat = animator.GetBoneTransform(HumanBodyBones.Hips).position.y - seat.SurfaceHeight;
            Assert.That(hipsAboveSeat, Is.InRange(0.05f, 0.13f),
                $"髖關節比座面高 {hipsAboveSeat:F3} 公尺（電車長椅上是 0.106；座面 0.40 時是 0.166，看起來懸空）");
            foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
            {
                float beyond = animator.GetBoneTransform(bone).position.x - HisRoomSpec.Sofa.XMax;
                Assert.Greater(beyond, 0.02f, $"{bone} 要在沙發前緣的前面（現在 {beyond:F3} 公尺；負的代表小腿穿進沙發）");
            }

            SeatSpot beside = Root.Location.GetComponentsInChildren<SeatSpot>()
                .FirstOrDefault(s => s != seat && sofa.Contains(new Vector2(s.SitPosition.x, s.SitPosition.z)));
            Assert.IsNotNull(beside, "沙發的另一個座位");
            IntentResult sat = Root.Router.Submit(Intent.Sit(beside));
            Assert.IsTrue(sat.Accepted, "她旁邊的座位可以坐（U16）：" + sat);
            yield return null;
            IntentResult stood = Root.Router.Submit(Intent.Stand());
            Assert.IsTrue(stood.Accepted, "坐在她旁邊之後站得起來：" + stood);
        }

        // ---- 戒心、躲你、壞結局 ----

        /// <summary>
        /// 桌面模式碰得到的那條路：同一天又問一次她拒絕過的事 → 戒心增加 → 她開始躲你（換車廂的那幾天，她不在你這節車廂）→
        /// 躲完回來 → 第三次就不再出現（壞結局），之後她不會再出現。
        /// 預設的門檻要連續很多天才走得到（規則層的測試用真的數字證明走得到）；這裡把門檻調低，只測流程接得對。
        /// </summary>
        [UnityTest]
        public IEnumerator AskingAgainTheSameDay_SheAvoidsYou_ThenBadEnding()
        {
            var seen = new List<string>();
            RouteSettings settings = State.Route.Settings;
            settings.warinessThreshold = ContentRules.WarinessForAskingAgainSameDay;
            settings.firstAvoidDays = 1;

            // 第 1 天（加班的班次）：月台打招呼被婉拒，車上又問一次 → 白目
            DepartureData hers = NextDaySheRides(DeparturePeriod.Overtime);
            yield return StartHerDay(hers, Mood.Tired);
            StartEvent(E10PlatformMeet.EventId);
            yield return PlayDialogue(seen, "（點頭）你好。", "沒關係，你好好休息。");
            Assert.AreEqual(0, Her.wariness, "第一次被拒絕、好好接受：戒心不增加");
            yield return Board();
            StartEvent(E4OvertimeMeet.EventId);
            yield return PlayDialogue(seen, "你也加班到這麼晚啊。", "沒關係，好好休息。");
            Assert.AreEqual(ContentRules.WarinessForAskingAgainSameDay, Her.wariness, "同一天又問一次：戒心增加");
            yield return FinishToSummary();
            Assert.AreEqual(1, Her.strikes, "戒心到了門檻：她開始躲你");
            Assert.AreEqual(Avoidance.OtherCar, State.Route.AvoidanceOf(Heroine));
            StringAssert.Contains("躲你", Loop.Summary);
            Assert.AreEqual(Ending.None, Loop.EndingOnScreen);
            Loop.ContinueToNextDay();

            // 她躲你的那一天：她的行程還是同一班，但不在你這節車廂、月台上也不在你旁邊
            hers = NextDaySheRides();
            yield return StartHerDay(hers, Mood.Neutral);
            Assert.IsTrue(Loop.Plan.HeroineRides, "她的行程是同一班");
            Assert.IsFalse(Loop.HeroineOnTrain, "但她換了車廂");
            Assert.IsFalse(HeroinePresent);
            Assert.IsFalse(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out string why), "她不在，沒有事件");
            yield return Board();
            Assert.IsFalse(HeroinePresent);
            yield return FinishToSummary();
            Assert.IsFalse(State.Phone.Rides.Last().met, "通勤筆記：今天沒有遇到她");
            Assert.AreEqual(Avoidance.None, State.Route.AvoidanceOf(Heroine), "躲完了");
            Assert.AreEqual(0, Her.wariness, "戒心歸零：再給一次機會");
            Loop.ContinueToNextDay();

            // 她回來了
            yield return StartHerDay(NextDaySheRides(), Mood.Neutral);
            Assert.IsTrue(Loop.HeroineOnTrain);
            Assert.IsTrue(HeroinePresent, "躲完之後她回到同一節車廂");

            // 已經躲過兩次、戒心又到了門檻 → 這一天結束就是壞結局
            SetHer(Her.stage, Her.familiarity, Her.affection, Her.trust, wariness: settings.warinessThreshold, strikes: 2);
            yield return FinishToSummary();
            Assert.AreEqual(Ending.Bad, Loop.EndingOnScreen);
            Assert.AreEqual(Ending.Bad, State.Route.Ending);
            StringAssert.Contains("壞結局", Loop.EndingText(Ending.Bad));
            SaveData saved = SaveSlot.Read(out string error);
            Assert.IsNotNull(saved, error);
            Assert.AreEqual((int)Ending.Bad, saved.route.ending, "結局寫進存檔");
            Loop.DismissEnding();
            Assert.AreEqual(Ending.None, Loop.EndingOnScreen);
            Assert.IsNotEmpty(Loop.Summary, "結局之後是當天總結");
            Loop.ContinueToNextDay();

            // 之後她不再出現
            yield return StartHerDay(NextDaySheRides(), Mood.Neutral);
            Assert.IsFalse(Loop.HeroineOnTrain);
            Assert.IsFalse(HeroinePresent, "壞結局之後她不再出現");
            yield return FinishToSummary();
            Assert.AreEqual(Ending.None, Loop.EndingOnScreen, "結局只出現一次");
        }

        // ---- 期限與結局 ----

        /// <summary>期限那天結束：朋友 → 普通結局（先看結局、再看總結）；之後她調職、不再搭這條線；讀檔之後結局還在。</summary>
        [UnityTest]
        public IEnumerator Deadline_AsFriends_NormalEnding_ThenSheIsGone_AndTheSaveRemembers()
        {
            SetHer(RelationshipStage.Friends, 20, 15, trust: 6);
            int deadline = State.Route.Settings.DeadlineDay;
            State.Clock.Set(deadline, CommuteLoop.NextDayStartMinute);
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(Loop.Timetable.Departures[0].id);
            yield return WaitForSwitch();
            yield return FinishToSummary();
            Assert.AreEqual(Ending.Normal, Loop.EndingOnScreen);
            Assert.AreEqual(deadline, State.Route.EndingDay);
            StringAssert.Contains("普通結局", Loop.EndingText(Ending.Normal));
            StringAssert.Contains("一直以來", Loop.EndingText(Ending.Normal), "朋友以下的普通結局");
            Assert.AreEqual(State.Route.Settings.NextCommuteDay(deadline), State.Clock.Day, "隔天是下一個通勤日");
            Loop.ContinueToNextDay(); // 結局畫面還在時直接進隔天也可以
            Assert.AreEqual(Ending.None, Loop.EndingOnScreen);
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);

            // 之後可以繼續通勤，但她調職了
            DepartureData hers = NextDaySheRides();
            yield return StartHerDay(hers, Mood.Neutral);
            Assert.IsFalse(Loop.HeroineOnTrain, "普通結局之後她不再搭這條線");
            Assert.IsFalse(HeroinePresent);
            yield return FinishToSummary();
            Assert.AreEqual(Ending.None, Loop.EndingOnScreen);
            StringAssert.Contains("不再搭這條線", Loop.Summary);

            // 讀檔：結局還在
            SaveData saved = SaveSlot.Read(out string error);
            Assert.IsNotNull(saved, error);
            GameState restored = GameState.Restore(saved, Root.Content.EventDefinitions(), Root.Content.ConsentDefinitions(), Root.Content.RouteSettings());
            Assert.AreEqual(Ending.Normal, restored.Route.Ending);
            Assert.AreEqual(deadline, restored.Route.EndingDay);
            Assert.IsFalse(restored.Route.CanShareTrain(Heroine));
        }

        /// <summary>成為戀人之後過了設定的通勤日數：好結局（不用等期限）；之後她照常通勤。期限那天還在曖昧：普通結局的另一段文字。</summary>
        [UnityTest]
        public IEnumerator Lovers_GoodEnding_AndDatingAtTheDeadline_IsTheOtherNormalEnding()
        {
            RouteSettings settings = State.Route.Settings;
            settings.goodEndingCommuteDaysAfterLovers = 1;
            SetHer(RelationshipStage.Lovers, 40, 40, trust: 30);
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(Loop.Timetable.Departures[0].id);
            yield return WaitForSwitch();
            yield return FinishToSummary();
            Assert.AreEqual(Ending.None, Loop.EndingOnScreen, "成為戀人的第一天還沒有結局");
            Loop.ContinueToNextDay();
            Loop.StartDay(Loop.Timetable.Departures[0].id);
            yield return WaitForSwitch();
            yield return FinishToSummary();
            Assert.AreEqual(Ending.Good, Loop.EndingOnScreen);
            StringAssert.Contains("好結局", Loop.EndingText(Ending.Good));
            Assert.Less(State.Route.EndingDay, settings.DeadlineDay);
            Assert.IsTrue(State.Route.CanShareTrain(Heroine), "好結局之後她照常通勤");
            Loop.ContinueToNextDay();
            yield return StartHerDay(NextDaySheRides(), Mood.Neutral);
            Assert.IsTrue(Loop.HeroineOnTrain);
            Assert.IsTrue(HeroinePresent, "好結局之後可以繼續玩");

            // 另一份狀態：期限那天還在曖昧
            var dating = new GameState(5, Root.Content.EventDefinitions(), Root.Content.ConsentDefinitions(), Root.Content.RouteSettings());
            List<RelationshipState> states = dating.Relationships.Capture();
            states.Add(new RelationshipState { characterId = Heroine, stage = RelationshipStage.Dating });
            dating.Relationships.Restore(states);
            Assert.AreEqual(Ending.Normal, dating.Route.EndDay(Heroine, dating.Route.Settings.DeadlineDay));
            StringAssert.Contains("保持聯絡", EndingTexts.Body(Ending.Normal, dating.Route.EndingStage));
        }

        /// <summary>星期五睡覺之後是星期一（週末跳過）。</summary>
        [UnityTest]
        public IEnumerator Friday_NextDayIsMonday()
        {
            State.Clock.Set(4, CommuteLoop.NextDayStartMinute);
            Assert.AreEqual(Weekday.Friday, State.Clock.Weekday);
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(Loop.Timetable.Departures[0].id);
            yield return WaitForSwitch();
            yield return FinishTheDay();
            Assert.AreEqual(7, State.Clock.Day);
            Assert.AreEqual(Weekday.Monday, State.Clock.Weekday);
            StringAssert.Contains("第 2 週星期一", Loop.LastMessage);
        }

        // ---- 除錯鍵 ----

        /// <summary>
        /// Shift+F5 只加數值：關係階段不會因此前進（R4：階段只能靠事件裡被接受的里程碑同意）。
        /// Shift+F9 只在選班次時把日期跳到期限那一天，那一天照樣要玩完，結局照真的規則算。
        /// </summary>
        [UnityTest]
        public IEnumerator DebugKeys_BoostValuesButNotTheStage_AndJumpToTheDeadline()
        {
            SetHer(RelationshipStage.Friends, 5, 5, trust: 0);
            RelationshipState after = Homebound.Runtime.DebugTools.DebugOverlay.BoostHeroineValues(State);
            Assert.AreEqual(RelationshipStage.Friends, after.stage, "數值加了，階段不變");
            Assert.AreEqual(5 + Homebound.Runtime.DebugTools.DebugOverlay.DebugBoost, after.affection);
            Assert.AreEqual(Homebound.Runtime.DebugTools.DebugOverlay.DebugBoost, after.trust);
            Assert.AreEqual(0, after.wariness);
            Assert.AreEqual(ChangeSource.Debug, State.Relationships.Changes.Last().Source, "記成除錯來源");

            int deadline = State.Route.Settings.DeadlineDay;
            Assert.IsFalse(Loop.DebugJumpToDeadline(), "還沒開始通勤（不是在選班次）時不能跳");
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Assert.IsTrue(Loop.DebugJumpToDeadline());
            Assert.AreEqual(deadline, State.Clock.Day);
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            Assert.AreEqual(RelationshipStage.Friends, Her.stage, "只改日期");
            StringAssert.Contains($"第 {deadline + 1} 天", Loop.LastMessage, "選班次的提示換成期限那一天");
            Assert.IsFalse(Loop.DebugJumpToDeadline(), "已經在期限那一天");

            // 選班次的選單重新擺出來之後還在（舊的那一次收尾時不能把新的選項清掉），而且選得了
            yield return null;
            yield return null;
            yield return null;
            Assert.IsTrue(View.IsChoosing, "跳到期限那一天之後，選班次的選單還在");
            int first = View.Options.ToList().FindIndex(o => o.Contains("發車"));
            Assert.GreaterOrEqual(first, 0, string.Join("／", View.Options));
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, first)).Accepted);
            yield return WaitUntil(() => Loop.Phase == CommutePhase.OriginPlatform, "選了班次就到月台");
            yield return WaitForSwitch();
            Assert.IsFalse(View.IsChoosing, "選完選單就收起來");
            Assert.IsFalse(Loop.DebugJumpToDeadline(), "通勤途中不能跳");
            yield return FinishToSummary();
            Assert.AreEqual(Ending.Normal, Loop.EndingOnScreen, "那一天玩完，結局照真的規則算");
        }

        // ---- 事件的「今天」 ----

        /// <summary>末班車過了午夜才下車：下車之後事件用的還是出發那天、末班車的時段（原本會算成隔天）。</summary>
        [UnityTest]
        public IEnumerator AfterMidnight_EventsStillUseTheDepartureDay()
        {
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            DepartureData last = Loop.Timetable.DeparturesIn(DeparturePeriod.LastTrain)[0];
            int day = State.Clock.Day;
            Loop.StartDay(last.id);
            yield return WaitForSwitch();
            yield return Board();
            yield return RideHomeAndAlight();
            Assert.AreEqual(day + 1, State.Clock.Day, "時鐘已經過了午夜");
            Assert.AreEqual(day, Root.Events.Today, "事件的今天還是出發那天");
            EventContext context = Root.Events.CurrentContext(Heroine);
            Assert.AreEqual(day, context.Day);
            Assert.AreEqual(DeparturePeriod.LastTrain, context.Period);
            yield return Press("出站");
            Assert.AreEqual(day, Root.Events.Today, "街上也是");
        }

        // ---- 手機 ----

        /// <summary>
        /// 曖昧以上：她會傳訊息說今天搭哪一班；選班次時畫面上看得到，手機裡也有。通勤筆記記下哪天搭哪班、有沒有遇到她，
        /// 選班次的選項旁邊會寫。
        /// </summary>
        [UnityTest]
        public IEnumerator Phone_HerMessageWhenChoosing_AndTheNotebook()
        {
            SetHer(RelationshipStage.Dating, 30, 30, trust: 15);
            RouteSettings settings = State.Route.Settings;
            // 找一個她會搭車、而且會傳訊息說哪一班的日子
            int day = -1;
            DepartureData hers = null;
            for (int d = 0; d < 60 && day < 0; d++)
            {
                DepartureData candidate = Loop.HeroineSchedule.DepartureOn(State.Seed, d);
                if (candidate != null && PhoneLog.HintFor(State.Seed, d, RelationshipStage.Dating, true, settings) == HintKind.Train)
                {
                    day = d;
                    hers = candidate;
                }
            }
            Assert.GreaterOrEqual(day, 0, "60 天內應該有她傳訊息的日子");
            State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
            Assert.IsEmpty(Root.Phone.Banner(), "還沒開始選班次");

            Loop.Begin();
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            string time = GameClock.Format(hers.departureMinute);
            StringAssert.Contains(time, Root.Phone.TodaysMessage(), "她說了今天搭哪一班");
            StringAssert.Contains(time, Root.Phone.Banner(), "選班次時畫面上看得到");
            Assert.AreEqual(1, State.Phone.Messages.Count, "同一天只傳一次");
            Assert.IsFalse(Root.Phone.IsOpen);
            Root.Phone.Toggle();
            Assert.IsTrue(Root.Phone.IsOpen);
            StringAssert.Contains(time, Root.Phone.BuildMessagesText());
            Assert.AreEqual("—", Root.Phone.NotebookCell(GameClock.WeekdayOf(day), hers.id), "還沒搭過");
            Root.Phone.Toggle();
            yield return null;

            // 搭她那一班：遇到她，筆記記一筆
            yield return StartHerDay(hers, Mood.Neutral);
            Assert.IsTrue(HeroinePresent);
            Assert.IsEmpty(Root.Phone.Banner(), "選完班次就不顯示了");
            yield return FinishTheDay();
            Assert.AreEqual("1／1", Root.Phone.NotebookCell(GameClock.WeekdayOf(day), hers.id));
            Assert.AreEqual(1, State.Phone.Messages.Count(m => m.day == day), "沒有重複的訊息");

            // 朋友以前沒有訊息
            var fresh = new GameState(State.Seed, Root.Content.EventDefinitions(), Root.Content.ConsentDefinitions(), Root.Content.RouteSettings());
            for (int d = 0; d < 30; d++)
                Assert.AreEqual(HintKind.None, PhoneLog.HintFor(fresh.Seed, d, fresh.Relationships.StageOf(Heroine), true, settings));
        }
    }
}
