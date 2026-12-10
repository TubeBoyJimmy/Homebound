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
    /// 約會的去處（M5 第五批）的流程：她答應 go_out → 問去哪裡（咖啡廳在第一個）→ 選公園／水族館 → 出站後到那裡 → 你在 date_seat_player 坐下 →
    /// 那個地點的約會事件（E15、E16）→ 離開 → 送她到路口（E9）。也測：時段（水族館只有準時下班之後開）、只有咖啡廳開著時不問、
    /// 選第一個選項（咖啡廳）時和原本一模一樣、販賣機和 held_drink()、遞飲料給她（R13：戒心、個人空間的事件數不變）、看魚和 watching()。
    /// <para>
    /// 專案副本沒有女主角的模型（膠囊不會坐）：需要她坐下才驗得了的部分（她坐在 date_seat_heroine、你坐在她旁邊時兩個人的距離、罐子放在她旁邊）
    /// 照樣寫，沒有模型時標成未執行（Assert.Ignore，和 M5RoutePlayTests 一樣），在有模型的主專案跑。
    /// </para>
    /// </summary>
    public class M5DatePlayTests
    {
        const string Heroine = CharacterIds.Heroine;

        const string AskGoOut = "今天下車之後，要不要再一起去哪裡坐坐？";
        const string WhereCafe = "站前那家咖啡廳。";
        const string WherePark = "去公園走走吧。池子旁邊有長椅。";
        const string WhereAquarium = "去水族館吧。聽說晚上也有開。";
        /// <summary>M5 第六批加的兩個去處（餐廳末班車之後打烊、電影院都開）：這個檔案只用來確認選項的順序，流程在 E17E18DatePlayTests。</summary>
        const string WhereRestaurant = "一起去吃晚餐吧。街角那家小洋食屋。";
        const string WhereCinema = "去看電影吧。車站附近那家小電影院，很晚也有一場。";
        const string GoodbyeDating = "路上小心。車上見。";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        bool HeroinePresent => CharacterActor.Find(Heroine) != null;
        readonly List<LocationVisit> _visits = new List<LocationVisit>();
        /// <summary>每次出現選項時的選項（照順序）。</summary>
        readonly List<string[]> _menus = new List<string[]>();
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】dates_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _visits.Clear();
            _menus.Clear();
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

        /// <summary>約會的去處一定要在內容清單裡：沒有就直接失敗（不能悄悄跳過）。</summary>
        void RequireDateSpots()
        {
            foreach (DateSpot spot in DateSpots.All)
                Assert.IsNotNull(Root.Content.FindLocation(spot.LocationId), $"內容清單裡沒有 {spot.LocationId}");
        }

        // ---- 通勤（照 M5RoutePlayTests 的寫法）----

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

        DepartureData NextDaySheRides(DeparturePeriod period)
        {
            int start = State.Clock.Day;
            for (int day = start; day < start + 42; day++)
            {
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null || hers.period != period) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail($"六週內找不到她搭{period}的日子");
            return null;
        }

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

        /// <summary>等選項出現，選這一個（經過意圖路由器）。出現的選項記在 <see cref="_menus"/>。</summary>
        IEnumerator Choose(List<string> seen, string option)
        {
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsTrue(View.IsChoosing, $"應該要出現選項「{option}」。看過的台詞：{string.Join("／", seen)}");
            yield return null; // 選項出現的那一幀不能選
            string[] options = View.Options.ToArray();
            _menus.Add(options);
            int index = System.Array.IndexOf(options, option);
            Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」：{string.Join("／", options)}");
            IntentResult result = Root.Router.Submit(Intent.Choose(View, index));
            Assert.IsTrue(result.Accepted, result.ToString());
        }

        /// <summary>依序選這些選項，最後確認事件結束。看過的台詞加進 seen。</summary>
        IEnumerator PlayDialogue(List<string> seen, params string[] choices)
        {
            foreach (string option in choices) yield return Choose(seen, option);
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsFalse(View.IsChoosing, $"還有選項沒選：{string.Join("／", View.Options)}");
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "事件結束了");
        }

        /// <summary>一直按繼續，直到畫面上的台詞含有 text（還沒按掉那一句）。</summary>
        IEnumerator ContinueUntilLine(List<string> seen, string text)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                Assert.IsFalse(View.IsChoosing, $"在「{text}」之前出現了選項：{string.Join("／", View.Options)}");
                if (!View.IsShowingLine) continue;
                if (View.Text.Contains(text)) yield break;
                string line = View.Text;
                if (View.Continue()) seen.Add(line);
            }
            Assert.Fail($"沒有出現「{text}」。看過的台詞：{string.Join("／", seen)}");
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
            her.wariness = 0;
            her.strikes = 0;
            her.avoidDaysLeft = 0;
            State.Relationships.Restore(states);
        }

        void StartEvent(string eventId)
        {
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(eventId, out string why), why);
            Assert.AreEqual(eventId, State.ActiveEvent.EventId);
        }

        SeatSpot Seat(string name)
        {
            SeatSpot seat = Root.Location.GetComponentsInChildren<SeatSpot>().FirstOrDefault(s => s.name == name);
            Assert.IsNotNull(seat, $"{Root.Location.Id} 要有座位 {name}");
            return seat;
        }

        static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>曖昧、她搭某個時段的那一天：上車、在車上問她 go_out（你問、她答應），問去哪裡時選 whereOption（null：不應該有這個問題）。</summary>
        IEnumerator GoOutToday(List<string> seen, DeparturePeriod period, string whereOption)
        {
            SetHer(RelationshipStage.Dating, 20, 20, trust: 12);
            yield return StartHerDay(NextDaySheRides(period), Mood.Neutral);
            Assert.AreEqual(period, Loop.Plan.Period);
            yield return Board();
            StartEvent(E11AfterWorkInvite.EventId);
            if (whereOption == null) yield return PlayDialogue(seen, AskGoOut);
            else yield return PlayDialogue(seen, AskGoOut, whereOption);
            Assert.IsNotNull(State.Company.Current, "她答應了：今天有同行。看過的台詞：" + string.Join("／", seen));
            Assert.AreEqual("go_out", State.Company.Current.RequestId);
            Assert.IsTrue(Loop.Accompanied);
        }

        /// <summary>住家站 → 出站 → 約會的地點：她在場、訊號是 Public、背景人物照表、提示照地點；還沒坐下就想走時她在等你。</summary>
        IEnumerator ArriveAtTheDateSpot(string locationId)
        {
            yield return RideHomeAndAlight();
            Assert.IsTrue(HeroinePresent, "她和你一起下車了");
            yield return Press("出站");
            DateSpot spot = DateSpots.Find(locationId);
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase, "到了約會的地點");
            Assert.AreEqual(locationId, Root.Location.Id);
            Assert.IsTrue(HeroinePresent, $"她在 {locationId}");
            LocationVisit visit = _visits.Last();
            Assert.AreEqual(locationId, visit.LocationId);
            Assert.AreEqual(LocationPrivacy.Public, visit.Privacy);
            CollectionAssert.Contains(visit.Participants, Heroine);
            Assert.AreEqual(spot.DensityFor(Loop.Plan.Period), Root.Passengers.TargetDensity, "背景人物照約會地點表");
            Assert.AreEqual(spot.ArrivalHint, Loop.LastMessage);
            LocationExit leave = Loop.Exits.First(e => e.InteractableName == "離開");
            Root.Router.Submit(Intent.Press(HandSide.Right, leave));
            yield return null;
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase, "她在等你坐下，還不能走");
            Assert.AreEqual(spot.WaitHint, Loop.LastMessage);
        }

        /// <summary>在 date_seat_player 坐下：那個地點的約會事件開始，算在出發那天。</summary>
        IEnumerator SitDownForTheDate(string eventId, int day)
        {
            IntentResult sit = Root.Router.Submit(Intent.Sit(Seat(DateSpots.PlayerSeatName)));
            Assert.IsTrue(sit.Accepted, sit.ToString());
            yield return WaitForEvent(eventId);
            Assert.AreEqual(day, State.ActiveEvent.Day, "約會算在出發那天");
        }

        /// <summary>約會結束：提示一次怎麼離開 → 離開 → 送她到路口（道別）→ 她回家。</summary>
        IEnumerator LeaveAndWalkHerToTheCorner(List<string> seen, string locationId)
        {
            yield return WaitUntil(() => Loop.LastMessage == DateSpots.Find(locationId).LeaveHint, "約會結束後提示怎麼離開：" + Loop.LastMessage);
            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Farewell, Loop.Phase, "離開之後送她到路口");
            Assert.AreEqual(CommuteLoop.StreetId, Root.Location.Id);
            yield return WaitForEvent(E9Farewell.EventId);
            yield return PlayDialogue(seen, GoodbyeDating);
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "她回家之後換成回家的路");
            Assert.IsFalse(HeroinePresent, "她回家了");
            Assert.IsNull(State.Company.Current, "同行結束");
        }

        /// <summary>沙盒（沒有開始通勤）直接換到某個地點。她在 Public 地點的 heroine_* 出生點站著。</summary>
        IEnumerator EnterInSandbox(string locationId)
        {
            LocationDefinition definition = Root.Content.FindLocation(locationId);
            Assert.IsNotNull(definition, $"內容清單裡沒有 {locationId}");
            Assert.IsTrue(Root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
            yield return WaitForSwitch();
            Assert.AreEqual(locationId, Root.Location.Id);
        }

        // ---- 流程：公園、水族館 ----

        /// <summary>
        /// 她答應 go_out → 出現去處的選項（準時下班：咖啡廳、公園、水族館，咖啡廳在第一個）→ 選公園 → 同行的目的地變成 park（還是同一個計畫）→
        /// 出站後到公園 → 你在 date_seat_player 坐下 → E15 開始、跑完（沒買飲料：她提一句販賣機）→ 離開 → 送她到路口（E9）→ 回家。
        /// 戒心、個人空間的事件數都不變；那天晚上她傳的訊息講的是公園。
        /// </summary>
        [UnityTest]
        public IEnumerator GoOut_ChoosePark_TheParkDate_ThenWalkHerToTheCorner()
        {
            RequireDateSpots();
            var seen = new List<string>();
            yield return GoOutToday(seen, DeparturePeriod.OnTime, WherePark);
            int day = Loop.Plan.Day;
            CollectionAssert.AreEqual(new[] { WhereCafe, WherePark, WhereAquarium, WhereRestaurant, WhereCinema }, _menus.Last(),
                "準時下班：五個地點都開著，咖啡廳在第一個");
            Assert.IsTrue(seen.Any(l => l.Contains("要去哪裡")), "她答應之後問去哪裡：" + string.Join("／", seen));
            CompanionPlan plan = State.Company.Current;
            ConsentResolution goOut = State.Consent.Log.Last(r => r.RequestId == "go_out");
            Assert.AreEqual(ConsentOutcome.Accepted, goOut.Outcome);
            Assert.AreEqual(ParkSpec.LocationId, plan.DestinationId, "同行的目的地變成公園");
            Assert.AreEqual(goOut.Sequence, plan.ResolutionSequence, "還是她答應的那一個同行計畫");
            Assert.AreEqual(day, plan.Day);
            Assert.AreEqual(1, State.Consent.Log.Count(r => r.RequestId == "go_out"), "選去處不是另外問一次（R7）");

            yield return ArriveAtTheDateSpot(ParkSpec.LocationId);
            int trust = Her.trust, affection = Her.affection, wariness = Her.wariness;
            int incidents = Root.PersonalSpace.IncidentCount;
            yield return SitDownForTheDate(E15ParkDate.EventId, day);
            yield return PlayDialogue(seen, "晚上的公園，比想像中安靜。", "我比較喜歡這樣。");
            Assert.IsTrue(seen.Any(l => l.Contains("販賣機")), "沒買飲料也沒關係：她提一句那台販賣機。" + string.Join("／", seen));
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "park_1"), "第一次的公園話題");
            Assert.AreEqual(trust + 3, Her.trust, "守約：信任 +3（和咖啡廳一樣）");
            Assert.AreEqual(affection, Her.affection, "第八批：約會的事件本身不加好感（離開時照約會的評分給）");
            Assert.AreEqual(wariness, Her.wariness, "整個 E15 跑完，戒心沒有變");
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount, "沒有侵入個人空間");

            yield return LeaveAndWalkHerToTheCorner(seen, ParkSpec.LocationId);
            yield return FinishToSummary();
            Assert.AreEqual(DateSpots.Park.NightMessage(day), State.Phone.Messages.Last().text, "那天晚上她傳的訊息講的是公園（不是咖啡廳的蛋糕）");
        }

        /// <summary>準時下班的班次：選水族館 → 出站後到水族館 → 坐下 → E16（第一次的話題、一起看魚）→ 離開 → 送她到路口 → 回家。戒心不變。</summary>
        [UnityTest]
        public IEnumerator GoOut_ChooseAquarium_AfterTheOnTimeTrain_TheAquariumDate_ThenWalkHerToTheCorner()
        {
            RequireDateSpots();
            var seen = new List<string>();
            yield return GoOutToday(seen, DeparturePeriod.OnTime, WhereAquarium);
            int day = Loop.Plan.Day;
            Assert.AreEqual(AquariumSpec.LocationId, State.Company.Current.DestinationId, "同行的目的地變成水族館");

            yield return ArriveAtTheDateSpot(AquariumSpec.LocationId);
            int trust = Her.trust, affection = Her.affection, wariness = Her.wariness;
            int incidents = Root.PersonalSpace.IncidentCount;
            yield return SitDownForTheDate(E16AquariumDate.EventId, day);
            yield return PlayDialogue(seen, "晚上的水族館，好安靜。", "那以後累的時候，就來這裡換氣。");
            Assert.IsTrue(seen.Any(l => l.Contains("你在看哪一隻")), "有「一起看魚」那一段：" + string.Join("／", seen));
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "aqua_1"));
            Assert.AreEqual(trust + 3, Her.trust);
            Assert.AreEqual(affection, Her.affection, "第八批：約會的事件本身不加好感（離開時照約會的評分給）");
            Assert.AreEqual(wariness, Her.wariness, "整個 E16 跑完，戒心沒有變");
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount);

            yield return LeaveAndWalkHerToTheCorner(seen, AquariumSpec.LocationId);
            yield return FinishToSummary();
            Assert.AreEqual(DateSpots.Aquarium.NightMessage(day), State.Phone.Messages.Last().text);
        }

        /// <summary>加班的班次：選項裡沒有水族館（它關得早）；選公園，公園的人比較少。</summary>
        [UnityTest]
        public IEnumerator OvertimeTrain_NoAquariumOption_AndTheParkIsQuiet()
        {
            RequireDateSpots();
            var seen = new List<string>();
            yield return GoOutToday(seen, DeparturePeriod.Overtime, WherePark);
            CollectionAssert.AreEqual(new[] { WhereCafe, WherePark, WhereRestaurant, WhereCinema }, _menus.Last(), "加班：沒有水族館（餐廳、電影院開著）");
            CollectionAssert.DoesNotContain(_menus.Last(), WhereAquarium);
            Assert.AreEqual(ParkSpec.LocationId, State.Company.Current.DestinationId);
            yield return ArriveAtTheDateSpot(ParkSpec.LocationId);
            Assert.AreEqual(PassengerDensity.Few, Root.Passengers.TargetDensity, "加班之後的公園：人很少");
        }

        /// <summary>末班車：選項裡沒有水族館；選第一個（咖啡廳）。</summary>
        [UnityTest]
        public IEnumerator LastTrain_NoAquariumOption()
        {
            RequireDateSpots();
            var seen = new List<string>();
            yield return GoOutToday(seen, DeparturePeriod.LastTrain, WhereCafe);
            CollectionAssert.AreEqual(new[] { WhereCafe, WherePark, WhereCinema }, _menus.Last(), "末班車：沒有水族館、沒有餐廳（電影院有午夜場）");
            CollectionAssert.DoesNotContain(_menus.Last(), WhereAquarium);
            CollectionAssert.DoesNotContain(_menus.Last(), WhereRestaurant);
            Assert.AreEqual(CommuteLoop.CafeId, State.Company.Current.DestinationId);
        }

        /// <summary>只有咖啡廳開著（其他地點都不能去）時，她不問去哪裡，直接照舊去咖啡廳。</summary>
        [UnityTest]
        public IEnumerator OnlyTheCafeOpen_SheDoesNotAskWhere()
        {
            RequireDateSpots();
            System.Func<string, DeparturePeriod, string> original = Root.Dialogue.DestinationCheck;
            Assert.IsNotNull(original, "通勤流程要接上去處的檢查");
            Root.Dialogue.DestinationCheck = (id, period) => id == CommuteLoop.CafeId ? original(id, period) : "【自動測試】這次只有咖啡廳開著";
            try
            {
                var seen = new List<string>();
                yield return GoOutToday(seen, DeparturePeriod.OnTime, null);
                Assert.AreEqual(1, _menus.Count, "只有「要不要一起去」的選項，沒有去哪裡的選項：" + string.Join("／", _menus.Select(m => string.Join("、", m))));
                Assert.IsFalse(seen.Any(l => l.Contains("要去哪裡")), "只有一個地點開著時不問");
                Assert.AreEqual(CommuteLoop.CafeId, State.Company.Current.DestinationId);
            }
            finally
            {
                if (Root != null) Root.Dialogue.DestinationCheck = original;
            }
        }

        /// <summary>
        /// 選第一個選項（機器人玩家的選法）＝咖啡廳：流程和原本一模一樣——提示的字、她坐著等、E12、離開、送她到路口、晚上的訊息。
        /// </summary>
        [UnityTest]
        public IEnumerator FirstOption_IsTheCafe_AndTheCafeDateIsExactlyAsBefore()
        {
            RequireDateSpots();
            var seen = new List<string>();
            yield return GoOutToday(seen, DeparturePeriod.OnTime, WhereCafe);
            int day = Loop.Plan.Day;
            Assert.AreEqual(WhereCafe, _menus.Last()[0], "第一個選項是咖啡廳");
            Assert.AreEqual(CommuteLoop.CafeId, State.Company.Current.DestinationId);
            yield return ArriveAtTheDateSpot(CommuteLoop.CafeId);
            Assert.AreEqual(PassengerDensity.Some, Root.Passengers.TargetDensity, "咖啡廳的客人和原本一樣");
            int trust = Her.trust;
            yield return SitDownForTheDate(E12CafeDate.EventId, day);
            yield return PlayDialogue(seen, "我也是第一次來。", "是好的不一樣嗎？");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "date_1"));
            Assert.AreEqual(trust + 3, Her.trust);
            yield return LeaveAndWalkHerToTheCorner(seen, CommuteLoop.CafeId);
            yield return FinishToSummary();
            Assert.AreEqual(Homebound.Runtime.Phone.PhoneTexts.AfterDate(day), State.Phone.Messages.Last().text, "晚上的訊息和原本一樣");
        }

        // ---- 公園的販賣機 ----

        /// <summary>
        /// 三個按鈕各出對的飲料（罐子沒有字、用顏色分）、一次一罐、拿走才能再買；拿著時 held_drink() 對得上，放開掉到地上停住；
        /// 站在販賣機前面準心對得到取物口的罐子；換地點時賣出去的罐子一起刪掉。
        /// </summary>
        [UnityTest]
        public IEnumerator VendingMachine_ThreeButtons_RightDrink_OneCanAtATime_TakeItToBuyAgain()
        {
            yield return EnterInSandbox(ParkSpec.LocationId);
            ParkVendingMachine machine = Root.Location.GetComponentInChildren<ParkVendingMachine>();
            Assert.IsNotNull(machine, "販賣機要掛上機構（ParkVending 的那一行）");
            Assert.AreEqual(3, machine.Buttons.Count);
            Assert.IsNull(machine.WaitingInOutlet, "一開始取物口是空的");
            var colors = new List<Color>();
            var cans = new List<ParkDrinkCan>();
            for (int k = 0; k < 3; k++)
            {
                PressButton button = machine.Buttons[k];
                Assert.AreEqual(ParkSpec.VendingButtonNames[k], button.name);
                Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, button)).Accepted);
                ParkDrinkCan can = machine.WaitingInOutlet;
                Assert.IsNotNull(can, $"按了 {button.InteractableName}：取物口掉出一罐");
                Assert.AreEqual(ParkVendingMachine.DrinkIds[k], can.DrinkId);
                Assert.AreEqual(ParkSpec.VendingButtonLabels[k], can.Item.InteractableName);
                Assert.IsTrue(can.InOutlet);
                Assert.Less(Vector3.Distance(can.transform.position, machine.Slot.position), 0.15f, "罐子在取物口");
                Physics.SyncTransforms();
                Assert.IsTrue(LocationAudit.CanAimAt(Root.Location.Walkable, can.Item), "站在販賣機前面，準心對得到取物口的罐子");

                // 一次一罐：取物口還有一罐時，按別的按鈕不會再掉
                int sold = machine.Sold.Count;
                Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, machine.Buttons[(k + 1) % 3])).Accepted);
                Assert.AreEqual(sold, machine.Sold.Count, "取物口還有一罐：不會再掉一罐");
                Assert.AreSame(can, machine.WaitingInOutlet);

                // 拿起來：held_drink() 對得上，取物口空了
                Assert.AreEqual(string.Empty, Root.Dialogue.HeldDrinkProvider());
                Assert.IsTrue(Root.Router.Submit(Intent.Grab(HandSide.Right, can.Item)).Accepted);
                Assert.IsFalse(can.InOutlet);
                Assert.IsNull(machine.WaitingInOutlet, "拿走了，才能再買");
                Assert.AreEqual(ParkVendingMachine.DrinkIds[k], Root.Dialogue.HeldDrinkProvider());
                Assert.AreEqual(ParkVendingMachine.DrinkIds[k], ParkDrinkCan.HeldBy(Root.Router));

                // 放開：掉到地上停住（公園的地面沒有碰撞體），手上沒有東西。每一罐換一個地方放，不然會疊在上一罐上面
                Root.Rig.PlaceAt(new Vector3(-0.6f + 0.6f * k, 0f, 1.0f), Quaternion.identity);
                Assert.IsTrue(Root.Router.Submit(Intent.Release(HandSide.Right)).Accepted);
                Rigidbody body = can.GetComponent<Rigidbody>();
                float landDeadline = Time.realtimeSinceStartup + 10f;
                while (!(body.isKinematic && can.transform.position.y < ParkDrinkCan.Height) && Time.realtimeSinceStartup < landDeadline) yield return null;
                Assert.IsTrue(body.isKinematic && can.transform.position.y < ParkDrinkCan.Height,
                    $"放開之後掉到地上停住（現在 {can.transform.position}、kinematic {body.isKinematic}、拿著 {can.Item.IsHeld}、" +
                    $"父物件 {(can.transform.parent != null ? can.transform.parent.name : "無")}、速度 {body.linearVelocity}、碰撞體 {can.GetComponent<Collider>().enabled}、" +
                    $"睡著 {body.IsSleeping()}、旋轉 {can.transform.eulerAngles}、旁邊的碰撞體 " +
                    string.Join("；", Physics.OverlapSphere(can.transform.position, 0.15f).Select(o => $"{o.name}（{o.GetType().Name}，{o.bounds.min}–{o.bounds.max}，父 {(o.transform.parent != null ? o.transform.parent.name : "無")}）")) + "）");
                Assert.AreEqual(ParkDrinkCan.Height / 2f, can.transform.position.y, 0.01f);
                Assert.AreEqual(string.Empty, Root.Dialogue.HeldDrinkProvider());
                foreach (Component c in can.GetComponents<Component>())
                    Assert.IsFalse(c.GetType().Name.Contains("Text"), "罐子上沒有任何文字");
                colors.Add(can.GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor"));
                cans.Add(can);
            }
            Assert.AreEqual(3, machine.Sold.Count);
            Assert.AreEqual(3, colors.Distinct().Count(), "三種飲料用顏色分");

            LocationDefinition street = Root.Content.FindLocation(CommuteLoop.StreetId);
            Assert.IsTrue(Root.Locations.TryEnter(street, LocationRoot.DefaultSpawnId, out string why), why);
            yield return WaitForSwitch();
            Assert.IsTrue(cans.All(c => c == null), "換地點之後，賣出去的罐子跟著公園一起刪掉");
        }

        /// <summary>
        /// 拿著飲料坐下，E15 用 held_drink() 接話（三種各有她的反應）；選遞給她 → give_drink 照 E1 的做法（Offer 意圖、她收下）：
        /// 罐子不在手上、放在她旁邊的長椅上（離你遠的那一邊、座面上），之後拿不回來；戒心、個人空間的事件數都不變，信任只有約會的 +3。
        /// 自己留著喝也可以：罐子還在手上。
        /// </summary>
        [UnityTest]
        public IEnumerator EachDrink_HerOwnReaction_GiveItAndSheSetsItBesideHer_NoWarinessNoIncident()
        {
            yield return EnterInSandbox(ParkSpec.LocationId);
            SetHer(RelationshipStage.Dating, 20, 20, trust: 12);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            ParkVendingMachine machine = Root.Location.GetComponentInChildren<ParkVendingMachine>();
            SeatSpot mine = Seat(DateSpots.PlayerSeatName), hers = Seat(DateSpots.HeroineSeatName);
            CharacterPresence presence = CharacterActor.Find(Heroine).GetComponent<CharacterPresence>();
            int wariness = Her.wariness, incidents = Root.PersonalSpace.IncidentCount;
            var seen = new List<string>();
            var cases = new[]
            {
                (k: 0, give: "（把咖啡遞給她）給你的。還溫溫的。", reaction: "罐裝咖啡？", topic: new[] { "晚上的公園，比想像中安靜。", "我比較喜歡這樣。" }),
                (k: 1, give: "（把綠茶遞給她）給你的。", reaction: "綠茶？", topic: new[] { "那就先不說話，聽一下水的聲音。", "我也不看。" }),
                (k: 2, give: "（把熱可可遞給她）給你的。", reaction: "熱可可？", topic: new[] { "是鯉魚吧。", "我也是這樣想。" }),
            };
            foreach (var c in cases)
            {
                Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, machine.Buttons[c.k])).Accepted);
                ParkDrinkCan can = machine.WaitingInOutlet;
                Assert.IsNotNull(can);
                Assert.IsTrue(Root.Router.Submit(Intent.Grab(HandSide.Right, can.Item)).Accepted);
                Assert.IsTrue(Root.Router.Submit(Intent.Sit(mine)).Accepted, "拿著飲料可以坐下");
                int trust = Her.trust;
                StartEvent(E15ParkDate.EventId);
                seen.Clear();
                yield return PlayDialogue(seen, new[] { c.give }.Concat(c.topic).ToArray());
                Assert.IsTrue(seen.Any(l => l.Contains(c.reaction)), $"held_drink() 是 {can.DrinkId}：她說「{c.reaction}」那一句。{string.Join("／", seen)}");

                Assert.IsNull(Root.Router.HeldIn(HandSide.Right), "遞給她之後罐子不在手上");
                Assert.AreEqual(string.Empty, Root.Dialogue.HeldDrinkProvider());
                Assert.IsTrue(can.GivenAway, "她收下了");
                Assert.IsTrue(can.transform.IsChildOf(Root.Location.transform), "罐子留在公園裡（換地點時一起刪掉）");
                Assert.IsFalse(can.GetComponent<Collider>().enabled, "她的東西：準心對不到，拿不回來");
                Assert.Less(Vector3.Distance(can.transform.position, E15ParkDate.SpotBesideHer(hers, mine)), 0.001f);
                Vector3 fromHer = can.transform.position - hers.SeatCenter;
                Vector3 towardYou = mine.SeatCenter - hers.SeatCenter;
                fromHer.y = 0f;
                towardYou.y = 0f;
                Assert.Less(Vector3.Dot(fromHer, towardYou), 0f, "放在她旁邊、離你遠的那一邊");
                Assert.AreEqual(E15ParkDate.CanOutward, fromHer.magnitude, 0.05f);
                Assert.AreEqual(hers.SurfaceHeight + ParkDrinkCan.Height / 2f, can.transform.position.y, 0.001f, "站在座面上");
                Assert.IsNull(presence.Receiver, "收下之後她不再等著收東西");
                Assert.AreEqual(trust + 3, Her.trust, "信任只有約會的 +3：遞東西本身不改任何數值");
                Assert.AreEqual(wariness, Her.wariness, "遞東西不是接觸：戒心不變（R13）");
                Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount, "遞東西不是接觸：個人空間的事件數不變（R13）");
                Assert.IsTrue(Root.Router.Submit(Intent.Stand()).Accepted);
                yield return null;
            }

            // 自己留著喝：罐子還在手上（第四次之後是看心情的那一段）
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, machine.Buttons[2])).Accepted);
            ParkDrinkCan mineToDrink = machine.WaitingInOutlet;
            Assert.IsTrue(Root.Router.Submit(Intent.Grab(HandSide.Right, mineToDrink.Item)).Accepted);
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(mine)).Accepted);
            StartEvent(E15ParkDate.EventId);
            seen.Clear();
            yield return PlayDialogue(seen, "我自己要喝的。看起來很甜吧？", "今天過得怎麼樣？");
            Assert.AreEqual("cocoa", Root.Dialogue.HeldDrinkProvider(), "沒有遞：還在你手上");
            Assert.IsFalse(mineToDrink.GivenAway);
            Assert.AreEqual(wariness, Her.wariness);
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount);
        }

        // ---- 水族館：看魚 ----

        /// <summary>
        /// 坐在約會的長椅上，鏡頭朝向每一種魚的標記時 watching() 對得上（挑那一刻牠附近沒有比牠近的別種魚）；背對水槽時是空字串。
        /// </summary>
        [UnityTest]
        public IEnumerator Watching_MatchesTheFishYouLookAt_AndIsEmptyWhenYouFaceAway()
        {
            yield return EnterInSandbox(AquariumSpec.LocationId);
            AquariumSwimmer swimmer = Root.Location.GetComponentInChildren<AquariumSwimmer>();
            Assert.IsNotNull(swimmer);
            FishMarker[] markers = Root.Location.GetComponentsInChildren<FishMarker>();
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(Seat(DateSpots.PlayerSeatName))).Accepted);
            yield return null;
            Camera eye = Root.Rig.Camera;
            foreach ((string id, string name) in AquariumSpec.Species)
            {
                bool done = false;
                for (float t = 0f; t < 180f && !done; t += 0.5f)
                {
                    swimmer.Advance(t);
                    Vector3 from = eye.transform.position;
                    foreach (FishMarker target in markers.Where(m => m.SpeciesId == id))
                    {
                        Vector3 to = target.transform.position - from;
                        // 這一刻從你的眼睛看過去，視線 20 度內沒有比牠近的別種魚：鏡頭對準牠就一定是牠
                        bool clear = markers.All(m => m.SpeciesId == id || Vector3.Angle(m.transform.position - from, to) > 20f
                            || (m.transform.position - from).magnitude > to.magnitude);
                        if (!clear) continue;
                        Root.PlayerController.FaceTowards(target.transform.position);
                        Assert.AreEqual(id, Root.Dialogue.WatchingProvider(), $"看著{name}（游動時間 {t} 秒）");
                        done = true;
                        break;
                    }
                }
                Assert.IsTrue(done, $"三分鐘內找不到從長椅上看得清楚的{name}");
            }
            Vector3 behind = eye.transform.position - Vector3.forward * 5f;
            Root.PlayerController.FaceTowards(behind);
            Assert.AreEqual(string.Empty, Root.Dialogue.WatchingProvider(), "背對水槽：空字串");
        }

        /// <summary>E16 進行到「一起看魚」：她等你的視線停在某一隻上，你轉頭看著水母再繼續，她接著說水母的事。戒心不變。</summary>
        [UnityTest]
        public IEnumerator AquariumDate_SheTalksAboutTheFishYouLookAt()
        {
            yield return EnterInSandbox(AquariumSpec.LocationId);
            SetHer(RelationshipStage.Dating, 20, 20, trust: 12);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(Seat(DateSpots.PlayerSeatName))).Accepted);
            int wariness = Her.wariness, incidents = Root.PersonalSpace.IncidentCount;
            var seen = new List<string>();
            StartEvent(E16AquariumDate.EventId);
            yield return Choose(seen, "晚上的水族館，好安靜。");
            yield return Choose(seen, "那以後累的時候，就來這裡換氣。");
            yield return ContinueUntilLine(seen, "等你的視線");
            // 水母（圓柱水槽：只會上下漂，不會游走）
            Camera eye = Root.Rig.Camera;
            FishMarker jelly = Root.Location.GetComponentsInChildren<FishMarker>().Where(m => m.SpeciesId == AquariumSpec.JellyfishId)
                .OrderBy(m => Vector3.Distance(m.transform.position, eye.transform.position)).First();
            Root.PlayerController.FaceTowards(jelly.transform.position);
            Assert.AreEqual(AquariumSpec.JellyfishId, Root.Dialogue.WatchingProvider());
            yield return ContinueUntilChoiceOrEnd(seen);
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "事件結束了");
            Assert.IsTrue(seen.Any(l => l.StartsWith("水母。")), "她說水母的事：" + string.Join("／", seen));
            Assert.AreEqual(wariness, Her.wariness, "整個 E16 跑完，戒心沒有變");
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount);
        }

        // ---- 需要她坐下才驗得了（專案副本沒有模型：未執行，在主專案跑）----

        /// <summary>她坐在約會長椅上（date_seat_heroine）、你坐她旁邊：並肩的距離、兩個頭不會近到算侵入個人空間（U16）。</summary>
        IEnumerator SheSitsAndYouSitBesideHer(CharacterActor heroine)
        {
            Assert.IsTrue(heroine.Body.IsSeated, "她坐在約會的長椅上");
            Assert.AreEqual(DateSpots.HeroineSeatName, heroine.Body.Seat.name);
            Animator animator = heroine.Body.Animator;
            yield return WaitUntil(() => animator.GetCurrentAnimatorStateInfo(0).IsName(CharacterAnimatorIds.SitIdle) && !animator.IsInTransition(0), "她坐好了");
            SeatSpot mine = Seat(DateSpots.PlayerSeatName);
            IntentResult sit = Root.Router.Submit(Intent.Sit(mine));
            Assert.IsTrue(sit.Accepted, "她旁邊的座位可以坐（U16）：" + sit);
            yield return null;
            yield return null;
            Vector3 hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
            float between = FlatDistance(hips, mine.SitPosition);
            Assert.That(between, Is.InRange(0.45f, 0.75f), $"並肩坐：她的髖關節到你的座位 {between:F2} m");
            float heads = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.Head).position, Root.Rig.Camera.transform.position);
            Assert.Greater(heads, PersonalSpaceMonitor.HeadToHeadDistance, $"兩個頭相距 {heads:F2} m：坐在她旁邊不算湊近（U16）");
            int incidents = Root.PersonalSpace.IncidentCount;
            float until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount, "坐在她旁邊不算侵入個人空間");
        }

        /// <summary>
        /// 公園（需要她的模型）：她坐在 date_seat_heroine、你坐她旁邊；你買一罐咖啡帶過去遞給她，罐子放在她旁邊的長椅上、
        /// 不會插進她的身體（離她的髖關節 0.18 m 以上）。
        /// </summary>
        [UnityTest]
        public IEnumerator ParkDate_SheSitsOnHerSeat_YouSitBesideHer_AndTheCanIsBesideHer_NeedsHerModel()
        {
            RequireDateSpots();
            var seen = new List<string>();
            yield return GoOutToday(seen, DeparturePeriod.OnTime, WherePark);
            yield return ArriveAtTheDateSpot(ParkSpec.LocationId);
            CharacterActor heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(heroine);
            if (heroine.IsPlaceholder) Assert.Ignore("沒有女主角的模型（膠囊不會坐）：在有模型的主專案跑");

            ParkVendingMachine machine = Root.Location.GetComponentInChildren<ParkVendingMachine>();
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, machine.Buttons[0])).Accepted);
            ParkDrinkCan can = machine.WaitingInOutlet;
            Assert.IsTrue(Root.Router.Submit(Intent.Grab(HandSide.Right, can.Item)).Accepted);
            int wariness = Her.wariness;
            yield return SheSitsAndYouSitBesideHer(heroine);
            yield return WaitForEvent(E15ParkDate.EventId);
            yield return PlayDialogue(seen, "（把咖啡遞給她）給你的。還溫溫的。", "晚上的公園，比想像中安靜。", "我比較喜歡這樣。");
            Assert.IsTrue(can.GivenAway);
            Vector3 hips = heroine.Body.Animator.GetBoneTransform(HumanBodyBones.Hips).position;
            Assert.Greater(FlatDistance(can.transform.position, hips), 0.18f, "罐子在她旁邊，沒有插進她的身體");
            // 用她身體的範圍（含裙子）量：罐子的側面和她的身體之間要留空隙（2026-12-09 合併時補的檢查）
            var volume = new CharacterBodyVolume(heroine.transform, heroine.Body.Animator);
            volume.Refresh();
            Vector3 middle = can.transform.position + Vector3.up * (ParkDrinkCan.Height / 2f);
            float gap = volume.SurfaceDistance(middle, out _) - ParkDrinkCan.Diameter / 2f;
            Debug.Log($"[E15・罐子] 罐子的側面離她的身體 {gap:F3} 公尺；罐子在 {can.transform.position:F3}，她的髖 {hips:F3}");
            Assert.Greater(gap, 0.01f, $"罐子和她的身體之間至少留 1 公分（實際 {gap:F3} 公尺）");
            Assert.AreEqual(wariness, Her.wariness);
        }

        /// <summary>水族館（需要她的模型）：她坐在 date_seat_heroine、你坐她旁邊，並肩看水槽。</summary>
        [UnityTest]
        public IEnumerator AquariumDate_SheSitsOnHerSeat_YouSitBesideHer_NeedsHerModel()
        {
            RequireDateSpots();
            var seen = new List<string>();
            yield return GoOutToday(seen, DeparturePeriod.OnTime, WhereAquarium);
            yield return ArriveAtTheDateSpot(AquariumSpec.LocationId);
            CharacterActor heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(heroine);
            if (heroine.IsPlaceholder) Assert.Ignore("沒有女主角的模型（膠囊不會坐）：在有模型的主專案跑");
            int wariness = Her.wariness;
            yield return SheSitsAndYouSitBesideHer(heroine);
            yield return WaitForEvent(E16AquariumDate.EventId);
            yield return PlayDialogue(seen, "晚上的水族館，好安靜。", "那以後累的時候，就來這裡換氣。");
            Assert.AreEqual(wariness, Her.wariness);
        }
    }
}
