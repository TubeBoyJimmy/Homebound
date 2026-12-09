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
    /// 約會的去處第二批（M5 第六批）的流程：她答應 go_out → 去處的選項（咖啡廳在第一個）→ 選餐廳／電影院 → 出站後到那裡 →
    /// 你在 date_seat_player 坐下 → E17／E18 → 離開 → 送她到路口（E9）。也測：時段（餐廳末班車之後打烊、電影院都開）、她提出你答應的那一條路、
    /// 餐廳的點餐和上菜（兩份餐點在各自的位置、my_dish()／her_dish()、收走、被打斷也不留、重複跑不會多出網格和材質）、
    /// 電影院的換段（三種 scene_* 之後 screen_mood() 對得上、整段跑完銀幕不閃、銀幕自己還在淡入淡出時會等、事件結束之後銀幕照常播）、
    /// 戒心和個人空間的事件數都不變（R13）。
    /// <para>
    /// 專案副本沒有女主角的模型（膠囊不會坐）：需要她坐下才驗得了的部分（面對面、並肩的距離）照樣寫，沒有模型時標成未執行（Assert.Ignore，
    /// 和 M5DatePlayTests 一樣），在有模型的主專案跑。電影院的測試要等銀幕的淡入淡出（每次換段 8 秒），一個要四十秒左右。
    /// </para>
    /// </summary>
    public class E17E18DatePlayTests
    {
        const string Heroine = CharacterIds.Heroine;

        const string AskGoOut = "今天下車之後，要不要再一起去哪裡坐坐？";
        const string SheOffersAccept = "好啊，走吧。";
        const string WhereCafe = "站前那家咖啡廳。";
        const string WherePark = "去公園走走吧。池子旁邊有長椅。";
        const string WhereAquarium = "去水族館吧。聽說晚上也有開。";
        const string WhereRestaurant = "一起去吃晚餐吧。街角那家小洋食屋。";
        const string WhereCinema = "去看電影吧。車站附近那家小電影院，很晚也有一場。";
        const string GoodbyeDating = "路上小心。明天車上見。";

        // E17（台詞檔裡的句子）
        const string Omurice = "蛋包飯。";
        const string Hamburg = "漢堡排。";
        const string Pasta = "拿坡里義大利麵。";
        const string ServedLine = "（等了一會兒，兩份餐點上桌了。）";
        const string ClearedLine = "（吃完了。桌上的盤子都收走了。）";
        const string SameDish = "點一樣的";

        // E18（換段之後的第一句旁白：這時候銀幕應該已經換好了）
        const string MovieStartsLine = "（銀幕上的顏色慢慢換了。電影開始了。）";
        const string BrightLine = "（畫面慢慢亮了起來，暖暖的顏色鋪滿了銀幕。）";
        const string TenseLine = "（光慢慢暗了下去。很深、很暗的顏色裡，有一點光慢慢亮起來。）";
        const string EndingLine = "（畫面又回到安靜的顏色。電影快結束了。）";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        bool HeroinePresent => CharacterActor.Find(Heroine) != null;
        readonly List<LocationVisit> _visits = new List<LocationVisit>();
        readonly List<string[]> _menus = new List<string[]>();
        string _savePath;
        GameObject _recorderObject;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】dates2_" + System.Guid.NewGuid().ToString("N") + ".json");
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
            if (_recorderObject != null) Object.Destroy(_recorderObject);
            _recorderObject = null;
            if (Root != null) State.Signals.LocationEntered -= _visits.Add;
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
        }

        void RequireDateSpots()
        {
            foreach (DateSpot spot in DateSpots.All)
                Assert.IsNotNull(Root.Content.FindLocation(spot.LocationId), $"內容清單裡沒有 {spot.LocationId}");
        }

        // ---- 通勤（照 M5DatePlayTests 的寫法）----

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

        IEnumerator WaitUntil(System.Func<bool> condition, string what, float seconds = 10f)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        // ---- 對話（電影院換段時台詞會停一下，最多十幾秒：等久一點）----

        /// <summary>按繼續直到出現選項或對話結束。每一句在按掉之前交給 onLine（在那一刻檢查場景）。</summary>
        IEnumerator ContinueUntilChoiceOrEnd(List<string> seen, System.Action<string> onLine)
        {
            float deadline = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (View.IsChoosing || State.ActiveEvent == null) yield break;
                if (!Root.Dialogue.IsRunning && !View.IsActive) yield break;
                if (View.IsShowingLine)
                {
                    string line = View.Text;
                    if (View.Continue())
                    {
                        onLine?.Invoke(line);
                        seen.Add(line);
                    }
                }
            }
            Assert.Fail("對話卡住了：沒有出現選項，也沒有結束。看過的台詞：" + string.Join("／", seen));
        }

        IEnumerator Choose(List<string> seen, string option, System.Action<string> onLine = null)
        {
            yield return ContinueUntilChoiceOrEnd(seen, onLine);
            Assert.IsTrue(View.IsChoosing, $"應該要出現選項「{option}」。看過的台詞：{string.Join("／", seen)}");
            yield return null; // 選項出現的那一幀不能選
            string[] options = View.Options.ToArray();
            _menus.Add(options);
            int index = System.Array.IndexOf(options, option);
            Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」：{string.Join("／", options)}");
            IntentResult result = Root.Router.Submit(Intent.Choose(View, index));
            Assert.IsTrue(result.Accepted, result.ToString());
        }

        IEnumerator PlayDialogue(List<string> seen, System.Action<string> onLine, params string[] choices)
        {
            foreach (string option in choices) yield return Choose(seen, option, onLine);
            yield return ContinueUntilChoiceOrEnd(seen, onLine);
            Assert.IsFalse(View.IsChoosing, $"還有選項沒選：{string.Join("／", View.Options)}");
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "事件結束了");
        }

        /// <summary>一直按繼續，直到畫面上的台詞是 text（還沒按掉那一句）。</summary>
        IEnumerator ContinueUntilLine(List<string> seen, string text)
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                Assert.IsFalse(View.IsChoosing, $"在「{text}」之前出現了選項：{string.Join("／", View.Options)}");
                if (!View.IsShowingLine) continue;
                if (View.Text == text) yield break;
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

        /// <summary>曖昧、她搭某個時段的那一天：上車、在車上問她 go_out（你問、她答應），問去哪裡時選 whereOption。</summary>
        IEnumerator GoOutToday(List<string> seen, DeparturePeriod period, string whereOption)
        {
            SetHer(RelationshipStage.Dating, 20, 20, trust: 12);
            yield return StartHerDay(NextDaySheRides(period), Mood.Neutral);
            Assert.AreEqual(period, Loop.Plan.Period);
            yield return Board();
            StartEvent(E11AfterWorkInvite.EventId);
            yield return PlayDialogue(seen, null, AskGoOut, whereOption);
            Assert.IsNotNull(State.Company.Current, "她答應了：今天有同行。看過的台詞：" + string.Join("／", seen));
            Assert.AreEqual("go_out", State.Company.Current.RequestId);
            Assert.IsTrue(Loop.Accompanied);
        }

        /// <summary>同行的目的地換成 locationId，還是她答應的那一個計畫（同一個同意結果、同一天），選去處不是另外問一次（R7）。</summary>
        void AssertSamePlanGoingTo(string locationId)
        {
            CompanionPlan plan = State.Company.Current;
            ConsentResolution goOut = State.Consent.Log.Last(r => r.RequestId == "go_out");
            Assert.AreEqual(ConsentOutcome.Accepted, goOut.Outcome);
            Assert.AreEqual(locationId, plan.DestinationId, $"同行的目的地變成 {locationId}");
            Assert.AreEqual(goOut.Sequence, plan.ResolutionSequence, "還是她答應的那一個同行計畫");
            Assert.AreEqual(Loop.Plan.Day, plan.Day);
            Assert.AreEqual(1, State.Consent.Log.Count(r => r.RequestId == "go_out"), "選去處不是另外問一次（R7）");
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

        IEnumerator SitDownForTheDate(string eventId, int day)
        {
            IntentResult sit = Root.Router.Submit(Intent.Sit(Seat(DateSpots.PlayerSeatName)));
            Assert.IsTrue(sit.Accepted, sit.ToString());
            yield return WaitForEvent(eventId);
            Assert.AreEqual(day, State.ActiveEvent.Day, "約會算在出發那天");
        }

        IEnumerator LeaveAndWalkHerToTheCorner(List<string> seen, string locationId)
        {
            yield return WaitUntil(() => Loop.LastMessage == DateSpots.Find(locationId).LeaveHint, "約會結束後提示怎麼離開：" + Loop.LastMessage);
            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Farewell, Loop.Phase, "離開之後送她到路口");
            Assert.AreEqual(CommuteLoop.StreetId, Root.Location.Id);
            yield return WaitForEvent(E9Farewell.EventId);
            yield return PlayDialogue(seen, null, GoodbyeDating);
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "她回家之後換成回家的路");
            Assert.IsFalse(HeroinePresent, "她回家了");
            Assert.IsNull(State.Company.Current, "同行結束");
        }

        IEnumerator EnterInSandbox(string locationId)
        {
            LocationDefinition definition = Root.Content.FindLocation(locationId);
            Assert.IsNotNull(definition, $"內容清單裡沒有 {locationId}");
            Assert.IsTrue(Root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
            yield return WaitForSwitch();
            Assert.AreEqual(locationId, Root.Location.Id);
        }

        // ---- 餐廳 ----

        RestaurantService Service()
        {
            var service = Root.Location.GetComponent<RestaurantService>();
            Assert.IsNotNull(service, "餐廳的根物件上要有上菜的服務");
            return service;
        }

        /// <summary>這個位置擺的是這一道（名字是「餐點（位置）」）、擺在放餐點的位置上。</summary>
        void AssertServed(RestaurantService service, string spotName, RestaurantDish dish)
        {
            GameObject served = service.ServedAt(spotName);
            Assert.IsNotNull(served, $"{spotName} 上要有餐點");
            StringAssert.StartsWith(RestaurantService.DisplayName(dish), served.name, $"{spotName} 擺的是{RestaurantService.DisplayName(dish)}");
            Assert.Less(Vector3.Distance(served.transform.position, service.FindDishSpot(spotName).position), 0.001f, "擺在放餐點的位置上");
        }

        static int MeshCount() => Resources.FindObjectsOfTypeAll<Mesh>().Length;
        static int MaterialCount() => Resources.FindObjectsOfTypeAll<Material>().Length;

        /// <summary>
        /// 準時下班的班次：她答應 go_out → 五個去處（咖啡廳在第一個）→ 選餐廳 → 同一個計畫 → 出站後到餐廳 → 坐下 → E17（第一次：你點漢堡排、她點蛋包飯）：
        /// 上菜的那一刻兩份餐點在各自的位置、my_dish()／her_dish() 對得上；吃完收走、桌上沒有餐點 → 離開 → 送她到路口 → 回家。
        /// 戒心、個人空間的事件數都不變；那天晚上她傳的訊息講的是晚餐。
        /// </summary>
        [UnityTest]
        public IEnumerator GoOut_ChooseRestaurant_TheRestaurantDate_DishesOnTheirSpots_ThenWalkHerToTheCorner()
        {
            RequireDateSpots();
            var seen = new List<string>();
            yield return GoOutToday(seen, DeparturePeriod.OnTime, WhereRestaurant);
            int day = Loop.Plan.Day;
            CollectionAssert.AreEqual(new[] { WhereCafe, WherePark, WhereAquarium, WhereRestaurant, WhereCinema }, _menus.Last(),
                "準時下班：五個去處都開著，咖啡廳在第一個");
            AssertSamePlanGoingTo(RestaurantSpec.LocationId);
            Assert.IsTrue(seen.Any(l => l.Contains("洋食屋")), "她回一句：" + string.Join("／", seen));

            yield return ArriveAtTheDateSpot(RestaurantSpec.LocationId);
            RestaurantService service = Service();
            Assert.AreEqual(0, service.ServedCount, "坐下之前桌上沒有餐點");
            int trust = Her.trust, affection = Her.affection, wariness = Her.wariness;
            int incidents = Root.PersonalSpace.IncidentCount;
            yield return SitDownForTheDate(E17RestaurantDate.EventId, day);

            bool servedChecked = false, clearedChecked = false;
            void OnLine(string line)
            {
                if (line == ServedLine)
                {
                    servedChecked = true;
                    Assert.AreEqual("hamburg", HomeboundYarnActions.MyDish(), "my_dish()：你點的漢堡排");
                    Assert.AreEqual("omurice", HomeboundYarnActions.HerDish(), "her_dish()：她第一次點蛋包飯");
                    Assert.AreEqual(2, service.ServedCount, "兩份一起上");
                    AssertServed(service, RestaurantSpec.PlayerDishSpotName, RestaurantDish.HamburgSteak);
                    AssertServed(service, RestaurantSpec.HeroineDishSpotName, RestaurantDish.Omurice);
                }
                else if (line == ClearedLine)
                {
                    clearedChecked = true;
                    Assert.AreEqual(0, service.ServedCount, "吃完收走：桌上沒有餐點");
                }
            }
            yield return PlayDialogue(seen, OnLine, Hamburg, "真的很好吃。", "感覺比在車上好聊。");
            Assert.IsTrue(servedChecked && clearedChecked, "上菜、收走的那兩句都出現了：" + string.Join("／", seen));
            Assert.IsFalse(seen.Any(l => l.Contains(SameDish)), "點的不一樣：她不提「點一樣的」");
            Assert.AreEqual(0, service.ServedCount, "事件結束：桌上沒有餐點");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "rest_1"), "第一次的餐廳話題");
            Assert.AreEqual(trust + 3, Her.trust, "守約：信任 +3（和其他約會一樣）");
            Assert.AreEqual(affection, Her.affection, "第八批：約會的事件本身不加好感（離開時照約會的評分給）");
            Assert.AreEqual(wariness, Her.wariness, "整個 E17 跑完，戒心沒有變");
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount, "沒有侵入個人空間");
            Assert.AreEqual(string.Empty, Root.Dialogue.SceneFactProvider(DialogueBridge.MyDishFact), "事件結束之後 my_dish() 是空字串");

            yield return LeaveAndWalkHerToTheCorner(seen, RestaurantSpec.LocationId);
            yield return FinishToSummary();
            Assert.AreEqual(DateSpots.Restaurant.NightMessage(day), State.Phone.Messages.Last().text, "那天晚上她傳的訊息講的是晚餐");
        }

        /// <summary>
        /// 沙盒裡的餐廳：第一次點一樣的（她提一句）、第二次點不一樣的；兩次都是上菜時在各自的位置、吃完收走；
        /// 同一個事件跑兩次，Mesh／Material 的數量沒有增加；第三次在上菜之後被打斷（事件被提早移除）：桌上也不留餐點，之後離開得了。戒心、個人空間的事件數都不變。
        /// </summary>
        [UnityTest]
        public IEnumerator RestaurantDate_SameDishRemark_RunTwice_NoNewMeshesOrMaterials_AndAnInterruptedDateLeavesNothing()
        {
            yield return EnterInSandbox(RestaurantSpec.LocationId);
            SetHer(RelationshipStage.Dating, 20, 20, trust: 12);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            RestaurantService service = Service();
            Transform group = Root.Location.GetComponentsInChildren<Transform>(true).First(t => t.name == RestaurantService.ServedGroupName);
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(Seat(DateSpots.PlayerSeatName))).Accepted);
            int wariness = Her.wariness, incidents = Root.PersonalSpace.IncidentCount;
            var seen = new List<string>();

            // 第一次：你也點蛋包飯（和她一樣）
            int servedSeen = 0;
            StartEvent(E17RestaurantDate.EventId);
            yield return PlayDialogue(seen, line =>
            {
                if (line != ServedLine) return;
                servedSeen++;
                Assert.AreEqual("omurice", HomeboundYarnActions.MyDish());
                Assert.AreEqual("omurice", HomeboundYarnActions.HerDish());
                AssertServed(service, RestaurantSpec.PlayerDishSpotName, RestaurantDish.Omurice);
                AssertServed(service, RestaurantSpec.HeroineDishSpotName, RestaurantDish.Omurice);
            }, Omurice, "平常晚餐都怎麼解決？", "以後可以常常一起吃。");
            Assert.AreEqual(1, servedSeen);
            Assert.IsTrue(seen.Any(l => l.Contains(SameDish)), "兩個人點一樣的：她提一句。" + string.Join("／", seen));
            Assert.AreEqual(0, service.ServedCount);
            Assert.AreEqual(0, group.childCount, "收走之後桌上什麼都沒有");
            yield return null;
            int meshes = MeshCount(), materials = MaterialCount();

            // 第二次：你點拿坡里義大利麵、她點漢堡排
            seen.Clear();
            StartEvent(E17RestaurantDate.EventId);
            yield return PlayDialogue(seen, line =>
            {
                if (line != ServedLine) return;
                servedSeen++;
                Assert.AreEqual("pasta", HomeboundYarnActions.MyDish());
                Assert.AreEqual("hamburg", HomeboundYarnActions.HerDish(), "她第二次點漢堡排");
                AssertServed(service, RestaurantSpec.PlayerDishSpotName, RestaurantDish.Pasta);
                AssertServed(service, RestaurantSpec.HeroineDishSpotName, RestaurantDish.HamburgSteak);
            }, Pasta, "我也一樣，只會煮泡麵。", "到處找好吃的店。");
            Assert.AreEqual(2, servedSeen);
            Assert.IsFalse(seen.Any(l => l.Contains(SameDish)));
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "rest_2"));
            Assert.AreEqual(0, service.ServedCount);
            yield return null;
            Debug.Log($"[E17] 跑完一次：Mesh {meshes}、Material {materials}；跑完兩次：Mesh {MeshCount()}、Material {MaterialCount()}");
            Assert.AreEqual(meshes, MeshCount(), "同一個事件跑兩次，Mesh 的數量沒有增加");
            Assert.AreEqual(materials, MaterialCount(), "同一個事件跑兩次，Material 的數量沒有增加");

            // 第三次：上菜之後被打斷（事件被提早移除）
            seen.Clear();
            StartEvent(E17RestaurantDate.EventId);
            yield return Choose(seen, Hamburg);
            yield return ContinueUntilLine(seen, ServedLine);
            Assert.AreEqual(2, service.ServedCount, "上菜了");
            Assert.AreEqual("pasta", HomeboundYarnActions.HerDish(), "她第三次點拿坡里義大利麵");
            Object.Destroy(Root.Events.ActiveScript.gameObject);
            yield return null;
            yield return null;
            Assert.IsNull(State.ActiveEvent, "事件結束了");
            Assert.AreEqual(0, service.ServedCount, "被打斷：桌上也不留餐點");
            Assert.AreEqual(0, group.childCount);
            yield return WaitUntil(() => !Root.Dialogue.IsRunning, "對話跟著停了");
            Assert.IsFalse(State.Relationships.HasFlag(Heroine, "rest_3"), "沒聊完：第三次的話題還沒算");
            Assert.AreEqual(wariness, Her.wariness);
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount);
            Assert.IsTrue(Root.Router.Submit(Intent.Stand()).Accepted);
            yield return null;
            LocationDefinition street = Root.Content.FindLocation(CommuteLoop.StreetId);
            Assert.IsTrue(Root.Locations.TryEnter(street, LocationRoot.DefaultSpawnId, out string why), "被打斷之後離開得了：" + why);
            yield return WaitForSwitch();
        }

        // ---- 電影院 ----

        /// <summary>【自動測試】每一幀（在銀幕更新之後）記下銀幕的平均亮度、在不在淡入淡出，和換段的時間（遊戲的時間）。</summary>
        sealed class ScreenRecorder : MonoBehaviour
        {
            public CinemaScreen Screen;
            public float Clock;
            public readonly List<(float t, float luminance, bool fading)> Samples = new List<(float, float, bool)>();
            public readonly List<(float t, int scene, CinemaMood mood)> Changes = new List<(float, int, CinemaMood)>();
            /// <summary>每一幀問一次；第一次是 true 的時間記在 <see cref="ProbeFirstTrueAt"/>（還沒有是 -1）。</summary>
            public System.Func<bool> Probe;
            public float ProbeFirstTrueAt = -1f;

            public void Begin(CinemaScreen screen)
            {
                Screen = screen;
                screen.SceneChanged += OnChanged;
                Samples.Add((0f, screen.AverageLuminance, screen.IsFading));
            }

            void OnChanged(int scene, CinemaMood mood) => Changes.Add((Clock, scene, mood));

            void LateUpdate()
            {
                if (Screen == null) return;
                Clock += Time.deltaTime;
                if (Clock - Samples[Samples.Count - 1].t >= 0.02f) Samples.Add((Clock, Screen.AverageLuminance, Screen.IsFading));
                if (ProbeFirstTrueAt < 0f && Probe != null && Probe()) ProbeFirstTrueAt = Clock;
            }

            void OnDestroy()
            {
                if (Screen != null) Screen.SceneChanged -= OnChanged;
            }
        }

        ScreenRecorder StartRecording(CinemaScreen screen)
        {
            _recorderObject = new GameObject("【自動測試】銀幕的取樣");
            var recorder = _recorderObject.AddComponent<ScreenRecorder>();
            recorder.Begin(screen);
            return recorder;
        }

        /// <summary>照 CinemaPlayTests 量「不閃」：任何一秒之內最大值減最小值的最大者，不超過整串最大值的 25%。</summary>
        static void AssertNoFlicker(ScreenRecorder recorder, string what)
        {
            var s = recorder.Samples;
            Assert.Greater(s.Count, 100, "取樣太少");
            float max = s.Max(x => x.luminance), worst = 0f, worstAt = 0f;
            for (int i = 0; i < s.Count; i++)
            {
                float lo = s[i].luminance, hi = lo;
                for (int k = i + 1; k < s.Count && s[k].t - s[i].t <= 1f; k++)
                {
                    lo = Mathf.Min(lo, s[k].luminance);
                    hi = Mathf.Max(hi, s[k].luminance);
                }
                if (hi - lo > worst)
                {
                    worst = hi - lo;
                    worstAt = s[i].t;
                }
            }
            Debug.Log($"[E18・不閃] {what}：{s.Last().t:F1} 秒、{s.Count} 個取樣；平均亮度最大 {max:F3}、一秒內最大變化 {worst:F4}（{worst / max:P1}，在第 {worstAt:F1} 秒）");
            Assert.Greater(max, 0.1f, "取樣裡有明亮的段落（不然 25% 的門檻沒有意義）");
            Assert.LessOrEqual(worst, 0.25f * max, $"{what}：銀幕的平均亮度一秒內變了最大值的 {worst / max:P1}（第 {worstAt:F1} 秒）");
        }

        /// <summary>
        /// 換段之後的旁白出現時：screen_mood()（台詞的函式）是這種氣氛、銀幕已經換好（沒有在淡入淡出）。
        /// 另外：電影院裡她說的每一句都是小聲的（句首「（小聲）」）。
        /// </summary>
        System.Action<string> CheckMoodsAtTheSceneLines(CinemaScreen screen, Dictionary<string, string> moodAtLine)
        {
            return line =>
            {
                if (View.Speaker == "她") StringAssert.StartsWith("（小聲）", line, "電影院裡她說的話都是小聲的");
                string expected = line == MovieStartsLine || line == EndingLine ? "calm" : line == BrightLine ? "bright" : line == TenseLine ? "tense" : null;
                if (expected == null) return;
                string mood = HomeboundYarnActions.ScreenMood();
                moodAtLine[line] = mood;
                Assert.AreEqual(expected, mood, $"「{line}」的時候 screen_mood() 應該是 {expected}");
                Assert.AreEqual(expected, E18CinemaDate.MoodId(screen.Mood));
                Assert.IsFalse(screen.IsFading, $"「{line}」出現時銀幕已經換好了（台詞等換段做完才往下）");
            };
        }

        /// <summary>
        /// 末班車的班次：去處只有咖啡廳、公園、電影院 → 選電影院 → 同一個計畫 → 出站後到電影院（人很少）→ 坐下 → E18（第一次）：
        /// 三種 scene_* 之後 screen_mood() 各自對得上（平靜 → 明亮 → 緊張 → 平靜）；整個 E18 連續取樣，銀幕平均亮度一秒內的變化不超過最大值的 25%；
        /// 事件結束之後銀幕照常繼續播 → 離開 → 送她到路口 → 回家。戒心、個人空間的事件數都不變；晚上的訊息講的是電影。
        /// </summary>
        [UnityTest]
        public IEnumerator GoOut_ChooseCinema_AfterTheLastTrain_MoodsMatch_NoFlicker_ThenWalkHerToTheCorner()
        {
            RequireDateSpots();
            var seen = new List<string>();
            yield return GoOutToday(seen, DeparturePeriod.LastTrain, WhereCinema);
            int day = Loop.Plan.Day;
            CollectionAssert.AreEqual(new[] { WhereCafe, WherePark, WhereCinema }, _menus.Last(), "末班車：沒有水族館、沒有餐廳；電影院有午夜場");
            AssertSamePlanGoingTo(CinemaSpec.LocationId);
            Assert.IsTrue(seen.Any(l => l.Contains("夜貓子")), "末班車之後她回的那一句：" + string.Join("／", seen));

            yield return ArriveAtTheDateSpot(CinemaSpec.LocationId);
            Assert.AreEqual(PassengerDensity.Few, Root.Passengers.TargetDensity, "末班車之後的電影院：人很少");
            CinemaScreen screen = Root.Location.GetComponentInChildren<CinemaScreen>();
            Assert.IsNotNull(screen, "電影院要有銀幕");
            int trust = Her.trust, affection = Her.affection, wariness = Her.wariness;
            int incidents = Root.PersonalSpace.IncidentCount;
            ScreenRecorder recorder = StartRecording(screen);
            yield return SitDownForTheDate(E18CinemaDate.EventId, day);
            var date = (E18CinemaDate)Root.Events.ActiveScript;

            var moods = new Dictionary<string, string>();
            yield return PlayDialogue(seen, CheckMoodsAtTheSceneLines(screen, moods),
                "（小聲）我也是，好久沒來了。", "（小聲）看著看著，呼吸好像也慢下來了。", "（點點頭）", "（專心看）", "（小聲）亮亮的那一段。");
            Assert.AreEqual(4, moods.Count, "四句換段之後的旁白都出現了：" + string.Join("／", seen));
            Assert.AreEqual(4, date.SwitchCount, "換了四次段（平靜、明亮、緊張、平靜）");
            Debug.Log($"[E18] 換段的紀錄（含銀幕自己換段）：{string.Join("、", recorder.Changes.Select(c => $"{c.t:F1} 秒 第 {c.scene} 段 {c.mood}"))}；取樣到第 {recorder.Clock:F1} 秒");
            AssertNoFlicker(recorder, "第一次的電影院約會");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "cine_1"), "第一次的電影院話題");
            Assert.AreEqual(trust + 3, Her.trust, "守約：信任 +3");
            Assert.AreEqual(affection, Her.affection, "第八批：約會的事件本身不加好感（離開時照約會的評分給）");
            Assert.AreEqual(wariness, Her.wariness, "整個 E18 跑完，戒心沒有變（很暗、並肩坐，沒有任何接觸）");
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount, "個人空間的事件數沒有增加");

            // 事件結束之後銀幕照常繼續播
            Assert.IsTrue(screen.isActiveAndEnabled, "銀幕沒有被停掉");
            float playTime = screen.PlayTime;
            yield return WaitUntil(() => screen.PlayTime > playTime + 0.5f, "事件結束之後銀幕照常往下播");

            yield return LeaveAndWalkHerToTheCorner(seen, CinemaSpec.LocationId);
            yield return FinishToSummary();
            Assert.AreEqual(DateSpots.Cinema.NightMessage(day), State.Phone.Messages.Last().text, "那天晚上她傳的訊息講的是電影");
        }

        /// <summary>
        /// 沙盒裡的電影院、第四次以後（看心情，她累了）：開演前銀幕自己還在淡入淡出（測試先 JumpTo 一次），第一句 scene_calm 會等它做完才換段，
        /// 不把兩個淡入淡出疊在一起；四次換段都在前一個淡入淡出做完之後；整段不閃；screen_mood() 對得上；事件結束之後銀幕照常播。戒心不變。
        /// </summary>
        [UnityTest]
        public IEnumerator CinemaDate_WhileTheScreenIsStillFading_ItWaits_NoFlicker_AndTheScreenKeepsPlaying()
        {
            yield return EnterInSandbox(CinemaSpec.LocationId);
            SetHer(RelationshipStage.Dating, 20, 20, trust: 12);
            State.Relationships.SetMood(Heroine, Mood.Tired);
            foreach (string flag in new[] { "cine_1", "cine_2", "cine_3" }) State.Relationships.SetFlag(Heroine, flag);
            CinemaScreen screen = Root.Location.GetComponentInChildren<CinemaScreen>();
            Assert.IsNotNull(screen);
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(Seat(DateSpots.PlayerSeatName))).Accepted);
            int wariness = Her.wariness, incidents = Root.PersonalSpace.IncidentCount;
            yield return WaitUntil(() => !screen.IsFading, "開始之前銀幕沒有在換段", CinemaReel.FadeSeconds + 2f);

            // 銀幕自己正在換段（淡入淡出要 8 秒）的時候開始約會
            screen.JumpTo((screen.Scene + 1) % screen.SceneCount);
            Assert.IsTrue(screen.IsFading);
            ScreenRecorder recorder = StartRecording(screen);
            StartEvent(E18CinemaDate.EventId);
            var date = (E18CinemaDate)Root.Events.ActiveScript;
            recorder.Probe = () => date != null && date.IsSwitching;
            var seen = new List<string>();
            var moods = new Dictionary<string, string>();
            yield return PlayDialogue(seen, CheckMoodsAtTheSceneLines(screen, moods),
                "（小聲）辛苦了。", "（專心看）", "（小聲）真的很亮。", "（小聲）快過去了。", "（安靜地坐著）");
            Assert.That(recorder.ProbeFirstTrueAt, Is.InRange(0f, CinemaReel.FadeSeconds - 1f),
                "測試的前提：第一句 scene_calm 在銀幕自己的淡入淡出做完之前就到了（台詞開始等）");
            Assert.IsTrue(seen.Any(l => l.Contains("今天有點累")), "第四次以後看心情（她累了）：" + string.Join("／", seen));
            Assert.AreEqual(4, moods.Count, string.Join("／", seen));
            Assert.AreEqual(4, date.SwitchCount);

            // 換段的時間：第一次在銀幕自己的淡入淡出做完之後；之後每一次都隔了至少一個淡入淡出
            List<float> times = recorder.Changes.Select(c => c.t).ToList();
            Debug.Log($"[E18] 換段的紀錄：{string.Join("、", recorder.Changes.Select(c => $"{c.t:F2} 秒 第 {c.scene} 段 {c.mood}"))}");
            Assert.GreaterOrEqual(times.Count, 4);
            Assert.GreaterOrEqual(times[0], CinemaReel.FadeSeconds - 0.2f, "第一句 scene_calm 等銀幕自己的淡入淡出做完才換段");
            for (int i = 1; i < times.Count; i++)
                Assert.GreaterOrEqual(times[i] - times[i - 1], CinemaReel.FadeSeconds - 0.2f, $"第 {i + 1} 次換段和前一次隔了一個淡入淡出以上");
            AssertNoFlicker(recorder, "銀幕還在換段時開始的約會");
            Assert.AreEqual(wariness, Her.wariness, "戒心沒有變");
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount);
            Assert.AreEqual(string.Empty, HomeboundYarnActions.ScreenMood(), "沒有進行中的對話：函式是空字串");
            Assert.AreEqual(E18CinemaDate.MoodId(screen.Mood), Root.Dialogue.SceneFactProvider(DialogueBridge.ScreenMoodFact), "提供者照樣讀得到銀幕");

            float playTime = screen.PlayTime;
            yield return WaitUntil(() => screen.PlayTime > playTime + 0.5f, "事件結束之後銀幕照常往下播");
            Assert.IsTrue(screen.isActiveAndEnabled);
        }

        // ---- 她提出、你答應的那一條路 ----

        /// <summary>她心情好時由她提出 go_out、你答應 → 去處的選項（加班：沒有水族館）→ 選餐廳，她回一句；到了餐廳人很少（加班之後）。</summary>
        [UnityTest]
        public IEnumerator SheOffers_YouAccept_AfterTheOvertimeTrain_ChooseRestaurant()
        {
            RequireDateSpots();
            var seen = new List<string>();
            SetHer(RelationshipStage.Dating, 20, 20, trust: 12);
            yield return StartHerDay(NextDaySheRides(DeparturePeriod.Overtime), Mood.Happy);
            yield return Board();
            StartEvent(E11AfterWorkInvite.EventId);
            yield return PlayDialogue(seen, null, SheOffersAccept, WhereRestaurant);
            Assert.AreEqual(Heroine, State.Consent.Log.Last(r => r.RequestId == "go_out").InitiatorId, "是她提出的");
            CollectionAssert.AreEqual(new[] { WhereCafe, WherePark, WhereRestaurant, WhereCinema }, _menus.Last(), "加班：沒有水族館，餐廳還開著");
            AssertSamePlanGoingTo(RestaurantSpec.LocationId);
            Assert.IsTrue(seen.Any(l => l.Contains("肚子早就餓扁了")), "加班之後她回的那一句：" + string.Join("／", seen));
            yield return ArriveAtTheDateSpot(RestaurantSpec.LocationId);
            Assert.AreEqual(PassengerDensity.Few, Root.Passengers.TargetDensity, "加班之後的餐廳：人很少");
        }

        /// <summary>她提出 go_out、你答應 → 準時下班：五個去處 → 選電影院，她回一句；到了電影院人普通。</summary>
        [UnityTest]
        public IEnumerator SheOffers_YouAccept_AfterTheOnTimeTrain_ChooseCinema()
        {
            RequireDateSpots();
            var seen = new List<string>();
            SetHer(RelationshipStage.Dating, 20, 20, trust: 12);
            yield return StartHerDay(NextDaySheRides(DeparturePeriod.OnTime), Mood.Happy);
            yield return Board();
            StartEvent(E11AfterWorkInvite.EventId);
            yield return PlayDialogue(seen, null, SheOffersAccept, WhereCinema);
            Assert.AreEqual(Heroine, State.Consent.Log.Last(r => r.RequestId == "go_out").InitiatorId, "是她提出的");
            CollectionAssert.AreEqual(new[] { WhereCafe, WherePark, WhereAquarium, WhereRestaurant, WhereCinema }, _menus.Last());
            AssertSamePlanGoingTo(CinemaSpec.LocationId);
            Assert.IsTrue(seen.Any(l => l.Contains("好久沒進電影院")), "她回的那一句：" + string.Join("／", seen));
            yield return ArriveAtTheDateSpot(CinemaSpec.LocationId);
            Assert.AreEqual(PassengerDensity.Some, Root.Passengers.TargetDensity, "準時下班之後的電影院：人普通");
        }

        // ---- 需要她坐下才驗得了（專案副本沒有模型：未執行，在主專案跑）----

        IEnumerator WaitUntilSheSitsOnHerSeat(CharacterActor heroine)
        {
            Assert.IsTrue(heroine.Body.IsSeated, "她坐在約會的座位上");
            Assert.AreEqual(DateSpots.HeroineSeatName, heroine.Body.Seat.name);
            Animator animator = heroine.Body.Animator;
            yield return WaitUntil(() => animator.GetCurrentAnimatorStateInfo(0).IsName(CharacterAnimatorIds.SitIdle) && !animator.IsInTransition(0), "她坐好了");
        }

        IEnumerator NoIncidentFor(float seconds)
        {
            int incidents = Root.PersonalSpace.IncidentCount;
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount, "坐在約會的座位上不算侵入個人空間");
        }

        /// <summary>
        /// 餐廳（需要她的模型）：她坐在 date_seat_heroine、你坐她對面：隔著桌子面對面（座位朝向相反、她的髖到你的座位 1.0–1.5 m）、兩個頭離得夠遠；
        /// E17 跑完：她的餐點在她面前（離她比離你近），戒心不變、沒有侵入個人空間。
        /// </summary>
        [UnityTest]
        public IEnumerator RestaurantDate_FaceToFaceAcrossTheTable_NeedsHerModel()
        {
            RequireDateSpots();
            var seen = new List<string>();
            yield return GoOutToday(seen, DeparturePeriod.OnTime, WhereRestaurant);
            yield return ArriveAtTheDateSpot(RestaurantSpec.LocationId);
            CharacterActor heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(heroine);
            if (heroine.IsPlaceholder) Assert.Ignore("沒有女主角的模型（膠囊不會坐）：在有模型的主專案跑");

            yield return WaitUntilSheSitsOnHerSeat(heroine);
            SeatSpot hers = Seat(DateSpots.HeroineSeatName), mine = Seat(DateSpots.PlayerSeatName);
            Assert.Less(Vector3.Dot(hers.FacingDirection, mine.FacingDirection), -0.9f, "兩個座位面對面");
            int wariness = Her.wariness;
            IntentResult sit = Root.Router.Submit(Intent.Sit(mine));
            Assert.IsTrue(sit.Accepted, "她對面的座位可以坐：" + sit);
            yield return null;
            yield return null;
            Animator animator = heroine.Body.Animator;
            Vector3 hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
            float across = FlatDistance(hips, mine.SitPosition);
            Assert.That(across, Is.InRange(1.0f, 1.5f), $"隔著桌子面對面：她的髖關節到你的座位 {across:F2} m");
            float heads = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.Head).position, Root.Rig.Camera.transform.position);
            Assert.Greater(heads, PersonalSpaceMonitor.HeadToHeadDistance, $"兩個頭相距 {heads:F2} m");
            yield return NoIncidentFor(1.5f);

            yield return WaitForEvent(E17RestaurantDate.EventId);
            RestaurantService service = Service();
            bool checkedDish = false;
            yield return PlayDialogue(seen, line =>
            {
                if (line != ServedLine) return;
                checkedDish = true;
                Vector3 herDish = service.ServedAt(RestaurantSpec.HeroineDishSpotName).transform.position;
                Assert.Less(FlatDistance(herDish, hips), FlatDistance(herDish, mine.SitPosition), "她的餐點在她面前");
            }, Pasta, "平常晚餐都怎麼解決？", "以後可以常常一起吃。");
            Assert.IsTrue(checkedDish);
            Assert.AreEqual(wariness, Her.wariness);
        }

        /// <summary>
        /// 電影院（需要她的模型）：她坐在 date_seat_heroine、你坐她旁邊靠走道：並肩（兩個座位都朝向銀幕、她的髖到你的座位 0.45–0.75 m）、
        /// 兩個頭離得夠遠、坐著不算侵入個人空間；E18 跑完戒心不變。
        /// </summary>
        [UnityTest]
        public IEnumerator CinemaDate_SideBySideInTheBackRow_NeedsHerModel()
        {
            RequireDateSpots();
            var seen = new List<string>();
            yield return GoOutToday(seen, DeparturePeriod.OnTime, WhereCinema);
            yield return ArriveAtTheDateSpot(CinemaSpec.LocationId);
            CharacterActor heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(heroine);
            if (heroine.IsPlaceholder) Assert.Ignore("沒有女主角的模型（膠囊不會坐）：在有模型的主專案跑");

            yield return WaitUntilSheSitsOnHerSeat(heroine);
            SeatSpot hers = Seat(DateSpots.HeroineSeatName), mine = Seat(DateSpots.PlayerSeatName);
            Assert.Greater(Vector3.Dot(hers.FacingDirection, mine.FacingDirection), 0.9f, "兩個座位朝向同一邊（銀幕）");
            int wariness = Her.wariness;
            IntentResult sit = Root.Router.Submit(Intent.Sit(mine));
            Assert.IsTrue(sit.Accepted, "她旁邊的座位可以坐（U16）：" + sit);
            yield return null;
            yield return null;
            Animator animator = heroine.Body.Animator;
            float between = FlatDistance(animator.GetBoneTransform(HumanBodyBones.Hips).position, mine.SitPosition);
            Assert.That(between, Is.InRange(0.45f, 0.75f), $"並肩坐：她的髖關節到你的座位 {between:F2} m");
            float heads = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.Head).position, Root.Rig.Camera.transform.position);
            Assert.Greater(heads, PersonalSpaceMonitor.HeadToHeadDistance, $"兩個頭相距 {heads:F2} m：坐在她旁邊不算湊近（U16）");
            yield return NoIncidentFor(1.5f);

            yield return WaitForEvent(E18CinemaDate.EventId);
            yield return PlayDialogue(seen, null,
                "（小聲）今天放的是什麼樣的電影？", "（專心看）", "（專心看）", "（專心看）", "（小聲）一開始安安靜靜的那一段。");
            Assert.AreEqual(wariness, Her.wariness, "整個 E18 跑完，戒心沒有變");
        }
    }
}
