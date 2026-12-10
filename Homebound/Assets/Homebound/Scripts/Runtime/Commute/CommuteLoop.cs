using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Phone;
using Homebound.Runtime.Player;
using Homebound.Runtime.Save;

namespace Homebound.Runtime.Commute
{
    /// <summary>通勤一天裡的階段（DESIGN.md §5 M5 第二批）。</summary>
    public enum CommutePhase
    {
        /// <summary>沒有在跑（沙盒模式）。</summary>
        Off,
        ChooseDeparture,
        /// <summary>公司站月台，等車。</summary>
        OriginPlatform,
        /// <summary>搭乘中（含每站停車）。</summary>
        Riding,
        /// <summary>住家站月台（下車之後）。</summary>
        HomePlatform,
        /// <summary>
        /// 在約會的地點（她答應一起去的那一天）。名稱沿用 M5 第四批的「咖啡廳」，M5 第五批之後代表約會地點表（<see cref="DateSpots"/>）裡的
        /// 任何一個地點：咖啡廳、公園、水族館、餐廳、電影院（第六批加了後兩個），都走同一套流程。
        /// </summary>
        Cafe,
        /// <summary>送她到路口（住家街道的 T 字路口；從咖啡廳出來之後，M5 第四批）。</summary>
        Farewell,
        Street,
        Elevator,
        Room,
        DaySummary,
        /// <summary>星期六（第八批第三波）：在你的住處選「今天要做什麼」。</summary>
        Saturday,
        /// <summary>星期六在站前的咖啡廳打工（吧台、點單；她不在）。</summary>
        Shift,
        /// <summary>一個人逛百貨的禮品樓層（平日下班後，或星期六）。</summary>
        Shopping,
    }

    /// <summary>
    /// 通勤的一天（M5 第二批，「各自回家」這條最基本的路線）：
    /// 選下班時間 → 公司站月台（她也搭這班時可能遇到她）→ 上車 → 搭乘（每站停車；兩站之間可能隨機發生事件）→ 住家站下車 → 出站 → 街道 →
    /// 公寓電梯（按 5 樓）→ 他的住處（睡覺）→ 當天總結、存檔 → 隔天。
    /// <para>
    /// M5 第四批（路線骨幹）：她在車上答應一起去咖啡廳的那一天，下車後多兩段——出站 → 咖啡廳（你在她對面坐下，開始約會的事件）→
    /// 送她到路口（道別；曖昧時可以告白、可以問要不要來你家）。她答應來你家時，兩個人一起到公寓門口 → 電梯 → 你的住處（一般版本的事件），
    /// 然後她回家。她在不在場，一律看 Core 的「同行」（<see cref="Company"/>：只能從被接受的同意建立，當天有效）；
    /// 她還不會走路，所以一起移動的路段都用淡出淡入帶過。一天結束時更新戒心、檢查結局（<see cref="RouteDirector"/>）。
    /// </para>
    /// <para>
    /// M5 第五批（約會的去處）：咖啡廳那一段改成照約會地點表（<see cref="DateSpots"/>）走——她答應之後選的地點（咖啡廳、公園、水族館）
    /// 都是同一套流程：出站 → 那個地點（她坐在 date_seat_heroine）→ 你在 date_seat_player 坐下就開始那個地點的約會事件 → 離開 → 送她到路口。
    /// 咖啡廳的行為和原本完全一樣。
    /// </para>
    /// <list type="bullet">
    /// <item>「今天是哪一天」固定在出發那天（<see cref="CommuteDayPlan"/>）：末班車過了午夜，乘客、她的行程、事件都還是出發那天。</item>
    /// <item>她只在她今天搭的那一班出現（出發的月台、車廂）；下車後各自回家，Private 地點一律不在場。</item>
    /// <item>換地點的出入口都是按壓目標（<see cref="LocationExit"/>），經過意圖路由器；事件、對話進行中或手上拿著東西時不能換地點。
    /// 到了住家站如果事件還沒結束，電車就停在站上等，事件結束才下得了車。</item>
    /// <item>事件照機率自動發生（<see cref="IsAutoEvent"/>）：月台擲一次（她站在月台上之後才擲），搭乘時每兩站之間擲一次。
    /// 一趟車可以接連發生好幾個事件，每個事件照自己的冷卻（2026-12-06 你決定先不限制）。</item>
    /// <item>存檔只在一天結束、沒有事件時存（<see cref="SaveSlot"/>）。</item>
    /// </list>
    /// 測試可以直接推進：<see cref="StartDay"/>、<see cref="AdvanceMinutes"/>、<see cref="SkipPhase"/>。
    /// </summary>
    public sealed partial class CommuteLoop : MonoBehaviour
    {
        /// <summary>
        /// 目前在跑的通勤流程（第八批第三波：對話指令 pick_venue、plan_saturday、give_gift 這些要找到流程；開機時設定，刪掉時清掉）。
        /// 同一時間只有一個（Boot 場景裡只有一個 GameRoot）。
        /// </summary>
        public static CommuteLoop Current { get; private set; }

        public const string PlatformId = "station_platform";
        public const string CarId = "train_car";
        public const string StreetId = "home_street";
        public const string ElevatorId = "apartment_elevator";
        public const string RoomId = "his_room";
        public const string HomeFloorButton = "5 樓按鈕";
        /// <summary>站前的咖啡廳（M5 第四批）。地點的座位名稱是和地點約好的（<c>CafeSpec</c>）。</summary>
        public const string CafeId = "cafe";
        public const string CafeHeroineSeatName = "date_seat_heroine";
        public const string CafePlayerSeatName = "date_seat_player";
        /// <summary>她在各個地點站的位置（同一個地點有好幾個 <c>heroine_*</c> 出生點時，照階段選）。</summary>
        public const string HeroineAlightSpawnId = "heroine_alight";

        /// <summary>搭乘時，遊戲裡 1 分鐘等於現實幾秒（15 分鐘的路程約 1 分鐘）。</summary>
        public const float RealSecondsPerGameMinute = 4f;
        /// <summary>到月台時離發車還有幾分鐘。</summary>
        public const int PlatformLeadMinutes = 3;
        /// <summary>每一站停車幾秒（現實時間）。</summary>
        public const float StationStopSeconds = 6f;
        /// <summary>電梯從 1 樓到 5 樓幾秒。</summary>
        public const float ElevatorRideSeconds = 2.5f;
        /// <summary>隔天從幾點開始（選下班時間的時候）。</summary>
        public const int NextDayStartMinute = 17 * 60 + 30;

        /// <summary>
        /// 進入街道時的提示。2026-12-06 使用者戴頭盔試玩：只說「公寓在街道的另一頭」看不出往哪走，所以改成指著看得到的東西說
        /// （路的盡頭右手邊那棟亮著燈的公寓大樓、一樓的玄關；見 <see cref="HomeStreetApartment"/>）。
        /// </summary>
        public const string StreetHint = "回家：這條路走到底，右手邊亮著燈的公寓大樓，電梯在一樓玄關。";
        /// <summary>在街上一陣子都沒有往大樓走近時，再提示一次（<see cref="StreetGuide"/>）。</summary>
        public const string StreetHintStillFar = "回家：大樓在路的盡頭右手邊，一樓亮著燈的玻璃門就是玄關。";
        /// <summary>離大樓越走越遠時的提示（<see cref="StreetGuide"/>）。</summary>
        public const string StreetHintWrongWay = "回家：往車站的反方向走到底，右手邊那棟亮著燈的公寓大樓。";
        /// <summary>提示顯示幾秒：一般 6 秒；街上找路的提示久一點，戴著頭盔也來得及看完、抬頭找到大樓。</summary>
        const float HintSeconds = 6f;
        const float StreetHintSeconds = 9f;

        /// <summary>
        /// 通勤時自動挑選的事件：E1、月台巧遇（E10）、加班巧遇（E4）、交換聯絡方式（E8）。地點、時段、階段由各事件的定義檔決定，
        /// 這裡只決定「哪些事件可以自動發生」。E2 怎麼觸發還沒決定（STATUS.md §9），維持除錯面板的 F6。
        /// </summary>
        static readonly HashSet<string> AutoEvents = new HashSet<string>
        {
            E1DroppedBadge.EventId, E10PlatformMeet.EventId, E4OvertimeMeet.EventId, E8ExchangeContacts.EventId,
            E11AfterWorkInvite.EventId,
        };

        /// <summary>這個事件會不會在通勤時自動發生（<see cref="AutoEvents"/>）。</summary>
        public static bool IsAutoEvent(string eventId) => AutoEvents.Contains(eventId);

        /// <summary>
        /// 她答應一起去某個地點（同行的目的地）之後，通勤流程會照順序開始哪些事件：
        /// 約會地點表（<see cref="DateSpots"/>）的地點 → 那個地點的約會（咖啡廳 E12、公園 E15、水族館 E16）、送她到路口（E9）；
        /// 你的住處 → 來你家（E13）。不認得的目的地回傳空的清單。
        /// 內容檢查用它確認「要先約會、再在道別時問」這種兩步的里程碑走得到。
        /// </summary>
        public static IReadOnlyList<string> EventsAfterCompanion(string destinationId)
        {
            DateSpot spot = DateSpots.Find(destinationId);
            if (spot != null) return spot.HasSitDownEvent ? new[] { spot.EventId, E9Farewell.EventId } : new[] { E9Farewell.EventId };
            if (destinationId == RoomId) return new[] { E13Visit.EventId };
            return Array.Empty<string>();
        }

        GameRoot _root;
        Timetable _timetable;
        CommuteSchedule _heroineSchedule;
        readonly List<LocationExit> _exits = new List<LocationExit>();
        CancellationTokenSource _choosing;
        PressButton _floorButton;
        float _realSeconds;
        float _stopTimer;
        float _elevatorTimer;
        bool _segmentEventTried;
        bool _platformEventTried;
        bool _offeredContinue;
        int _summaryShownFrame = -1;
        WindowScenery _scenery;
        float _sceneryCruise = 18f;
        StreetGuide _streetGuide;
        bool _streetGuidePending;
        bool _sheSharesTrain = true;
        bool _dateTried;
        bool _farewellTried;
        bool _visitTried;
        bool _sheIsLeaving;
        bool _dateLeaveHinted;
        /// <summary>今天去了約會地點表的哪個地點（出站時決定；她晚上的訊息用）。沒有去就是 null。</summary>
        string _dateSpotToday;
        /// <summary>準心正對著車上的她、可以找她聊（第八批：畫面上提示「[E] 找她聊天」）。</summary>
        bool _trainChatAimed;
        /// <summary>今天的約會的評分（離開約會的地點時算；當天總結用）。沒有約會是 null。</summary>
        DateScore _dateScoreToday;

        public CommutePhase Phase { get; private set; } = CommutePhase.Off;
        /// <summary>事件會不會照機率自動發生。測試只看流程時關掉（不用靠骰子），除錯觸發不受影響。</summary>
        public bool AutoEventsEnabled { get; set; } = true;
        public CommuteDayPlan Plan { get; private set; }
        /// <summary>出發那天的第幾分鐘（可能超過 1440）。</summary>
        public int CommuteMinute { get; private set; }
        /// <summary>電車目前所在（或最近離開）的站。</summary>
        public int Station { get; private set; }
        public bool AtStation { get; private set; }
        public bool TrainArrived { get; private set; }
        public string LastMessage { get; private set; } = string.Empty;
        public string Summary { get; private set; } = string.Empty;
        /// <summary>這一天剛發生的結局，正顯示在畫面上（按 E 之後換成當天總結）；沒有就是 None。</summary>
        public Ending EndingOnScreen { get; private set; }
        /// <summary>
        /// 她今天在不在你搭的這班車、這節車廂：她的行程排到同一班（<see cref="CommuteDayPlan.HeroineRides"/>），而且沒有在躲你、
        /// 沒有因為結局離開這條線（<see cref="RouteDirector.CanShareTrain"/>，出發時決定，當天不變）。
        /// </summary>
        public bool HeroineOnTrain => Plan != null && Plan.HeroineRides && _sheSharesTrain;
        /// <summary>今天她有沒有答應和你一起走（同行，Core 的 <see cref="Company"/>；星期六是那一天的約）。</summary>
        public bool Accompanied => Today >= 0 && _root != null && _root.State.Company.IsWith(CharacterIds.Heroine, Today);

        /// <summary>
        /// 今天是哪一天：通勤時是出發那天（末班車過了午夜也不變），星期六是那一天（第八批第三波）；沒有在跑時是 -1。
        /// </summary>
        public int Today => Plan != null ? Plan.Day : _saturday != null ? _saturday.Day : -1;

        /// <summary>現在的時段（只給地點的開放時間、背景人物多寡用）：通勤時照班次；星期六當成準時下班（白天、傍晚）。</summary>
        public DeparturePeriod PeriodNow => Plan != null ? Plan.Period : DeparturePeriod.OnTime;
        public bool LastSaveSucceeded { get; private set; }
        public IReadOnlyList<LocationExit> Exits => _exits;
        public bool HasTimetable => _timetable != null;
        public Timetable Timetable => _timetable;
        public CommuteSchedule HeroineSchedule => _heroineSchedule;

        /// <summary>
        /// 出發的月台上，還有幾秒電車進站（現實時間，只是把已經有的時間算出來給畫面用：月台上的列車什麼時候開始進站，見 PlatformTrain）。
        /// 已經進站是 0；不在出發的月台等車時是無限大。事件或對話進行中時間停住，這個值也停住。
        /// </summary>
        public float SecondsUntilTrain
        {
            get
            {
                if (Phase != CommutePhase.OriginPlatform || Plan == null) return float.PositiveInfinity;
                if (TrainArrived) return 0f;
                return Mathf.Max(0f, (DepartureMinuteNow - CommuteMinute) * RealSecondsPerGameMinute - _realSeconds);
            }
        }

        /// <summary>
        /// 搭乘中停在站上時，這一站還停幾秒（現實時間，只是把已經有的時間算出來給畫面用：車廂裡的門什麼時候關，見 CarDoors）。
        /// 住家站要等你下車，是無限大；不在站上是 0。事件或對話進行中時間停住，這個值也停住。
        /// </summary>
        public float StopSecondsLeft
        {
            get
            {
                if (Phase != CommutePhase.Riding || !AtStation || Plan == null) return 0f;
                if (Station == Plan.HomeStation) return float.PositiveInfinity;
                return Mathf.Max(0f, _stopTimer);
            }
        }

        /// <summary>
        /// 搭乘中、兩站之間：還有幾秒到下一站（現實時間，只是把已經有的時間算出來給聲音用：快到站的提示音、到站前行駛聲慢慢變小，見 CommuteAudio）。
        /// 停在站上、不在搭乘中是無限大。事件或對話進行中時間停住，這個值也停住。（M5 第七批：唯讀，不改行為）
        /// </summary>
        public float SecondsUntilNextStation
        {
            get
            {
                if (Phase != CommutePhase.Riding || AtStation || Plan == null || Station + 1 >= Plan.StationCount) return float.PositiveInfinity;
                return Mathf.Max(0f, (ArrivalMinuteNow(Station + 1) - CommuteMinute) * RealSecondsPerGameMinute - _realSeconds);
            }
        }

        public void Init(GameRoot root)
        {
            _root = root;
            Current = this;
            var content = root.Content;
            if (content != null && content.timetable != null)
            {
                _timetable = new Timetable(content.timetable.ToData());
                if (content.heroineSchedule != null) _heroineSchedule = new CommuteSchedule(content.heroineSchedule.ToData(), _timetable);
            }
            root.Locations.Entered += OnEntered;
            // 第八批第三波：去處表照資料來（venues.json ∩ 內容清單裡登記的 Public 地點）；車上找她聊也接意圖層（對她揮手）
            RefreshDateTable();
            if (root.Router != null) root.Router.IntentHandled += OnIntentHandled;
            // 整趟通勤（月台、車上、下車後一直到睡覺）的事件（包括除錯觸發）都用出發那天和班次的時段：
            // 末班車過了午夜才下車，路口的道別、來你家還是算出發那天（原本只有月台和車上，下車後會算成隔天）。
            // 星期六（第八批第三波）：那一天，時段當成準時下班
            root.Events.CommuteDay = () => Today >= 0 && Phase != CommutePhase.Off && Phase != CommutePhase.ChooseDeparture
                    && Phase != CommutePhase.DaySummary
                ? (Today, PeriodNow)
                : ((int, DeparturePeriod)?)null;
            // 第八批 W4-A（日常）：她在車上睡著的時候，任何事件裡同意閘門都是關的（R8 的保險；睡著的那一段自己也會設）
            root.Events.IsAsleep = id => id == CharacterIds.Heroine && HeroineDozing;
            // 約會的去處（M5 第五批）：台詞的 go_to／can_go／open_spots 在執行時的檢查（登記過的 Public 地點、在約會地點表裡、現在開著，R17），
            // 和台詞讀場景的兩個函式（held_drink：你手上的飲料；watching：你看著哪一種魚）。照 period() 的做法由這裡接進對話，
            // 對話那一層不直接找場景物件。玩家（桌面／VR）切換之後照樣讀得到新的鏡頭。
            if (root.Dialogue != null)
            {
                root.Dialogue.DestinationCheck = (id, period) =>
                    DateSpots.WhyNotDestination(id, root.Content != null ? root.Content.FindLocation(id) : null, period);
                root.Dialogue.HeldDrinkProvider = () => ParkDrinkCan.HeldBy(root.Router);
                root.Dialogue.WatchingProvider = () => FishGaze.Watching(PlayerCamera());
                // M5 第六批（餐廳、電影院）：台詞讀場景的事實用一個通用的提供者（my_dish、her_dish：進行中的 E17 兩個人點了什麼；
                // screen_mood：這個地點的銀幕現在的氣氛），見 DateSpots.SceneFact
                root.Dialogue.SceneFactProvider = name => DateSpots.SceneFact(name, root.Events != null ? root.Events.ActiveScript : null, LocationRoot.Current);
            }
        }

        /// <summary>玩家的鏡頭（VR 是頭盔）；切換桌面／VR 時舊的玩家可能已經刪掉，那時候是 null。</summary>
        Camera PlayerCamera()
        {
            IPlayerRig rig = _root != null ? _root.Rig : null;
            if (rig == null || (rig is UnityEngine.Object unityObject && unityObject == null)) return null;
            return rig.Camera;
        }

        // ---- 開始、選下班時間 ----

        /// <summary>開始通勤：從選下班時間開始（通勤場景開機時、除錯面板 F9）。</summary>
        public void Begin()
        {
            if (_timetable == null)
            {
                Say("內容清單沒有路線與班表，沒辦法開始通勤");
                return;
            }
            _root.Locations.HeroineFilter = HeroineAllowedIn;
            _root.Locations.HeroineSeat = HeroineSeatFor;
            _root.Locations.HeroineSpawn = HeroineSpawnFor;
            EnterChooseDeparture();
        }

        void EnterChooseDeparture()
        {
            // 第八批 W4-A（日常）：昨天的日常收掉（星期六也一樣：星期六沒有日常）
            ClearDaily();
            // 第八批第三波：有「她的事」的資料時，星期六是可以玩的一天（沒有資料時照舊跳過，時鐘根本不會停在星期六）
            RefreshDateTable();
            if (SaturdayIsPlayable(_root.State.Clock.Day))
            {
                EnterSaturday();
                return;
            }
            _saturday = null;
            _departureMenuSuspended = false;
            Phase = CommutePhase.ChooseDeparture;
            Plan = null;
            EndingOnScreen = Ending.None;
            ClearExits();
            _root.State.Company.End();
            _root.Locations.RefreshHeroine();
            // 第八批 W4-B（nights）：末班車睡過頭（E5）的那一天，她早上傳「今天要搭末班車了」（取代平常的訊息）
            ReceiveNightsHint();
            ReceiveTodaysMessage();
            ChooseAsync();
        }

        async void ChooseAsync()
        {
            var ids = new List<string>();
            var labels = new List<string>();
            // 讀檔重新開始之後不再問一次「繼續」（不然選了又會讀同一份存檔）
            bool canContinue = !_offeredContinue && !_root.LoadedFromSave && SaveSlot.Exists;
            SaveData saved = canContinue ? SaveSlot.Read(out _) : null;
            if (saved != null)
            {
                ids.Add("continue");
                labels.Add($"繼續上次的進度（第 {saved.day + 1} 天）");
            }
            _offeredContinue = true;
            GameClock clock = _root.State.Clock;
            foreach (DepartureData d in _timetable.Departures)
            {
                ids.Add(d.id);
                labels.Add($"{PeriodName(d.period)}　{GameClock.Format(d.departureMinute)} 發車　可以花的錢 +{Yen(_root.State.Story.Rules.IncomeFor(d.period))}{NotebookNote(clock.Weekday, d.id)}");
            }
            Say($"第 {clock.Day + 1} 天（第 {clock.Day / 7 + 1} 週星期{WeekdayName(clock.Weekday)}）：今天搭哪一班回家？（數字鍵選擇；錢包 {Yen(_root.State.Story.Money)}）" + PlanNote());
            _choosing?.Cancel();
            _choosing = new CancellationTokenSource();
            int choice;
            try
            {
                choice = await _root.Dialogue.View.ChooseAsync(labels, _choosing.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            if (this == null || Phase != CommutePhase.ChooseDeparture || choice < 0) return;
            if (ids[choice] == "continue") ContinueFromSave(saved);
            else StartDay(ids[choice]);
        }

        /// <summary>通勤筆記：這個星期幾搭過這一班幾次、其中幾次遇到她（沒搭過就不寫）。</summary>
        string NotebookNote(Weekday weekday, string departureId)
        {
            _root.State.Phone.Tally(weekday, departureId, out int rides, out int met);
            return rides == 0 ? string.Empty : $"（星期{WeekdayName(weekday)}搭過 {rides} 次，遇到她 {met} 次）";
        }

        /// <summary>
        /// 她今天的訊息（交換聯絡方式之後）：今天搭哪個時段（朋友）、哪一班（曖昧以上），或今天不搭。同一天只傳一次；
        /// 她在躲你、或已經離開這條線時不傳。傳不傳由存檔種子和日期決定（<see cref="PhoneLog.HintFor"/>）。
        /// </summary>
        void ReceiveTodaysMessage()
        {
            GameState state = _root.State;
            int day = state.Clock.Day;
            if (_heroineSchedule == null || state.Phone.HasMessage(day, CharacterIds.Heroine)) return;
            if (!state.Route.CanShareTrain(CharacterIds.Heroine)) return;
            DepartureData hers = _heroineSchedule.DepartureOn(state.Seed, day);
            HintKind kind = PhoneLog.HintFor(state.Seed, day, state.Relationships.StageOf(CharacterIds.Heroine), hers != null, state.Route.Settings);
            string text = PhoneTexts.Hint(kind, hers, day);
            if (text.Length > 0) state.Phone.AddMessage(day, CharacterIds.Heroine, text);
        }

        /// <summary>讀存檔、重新載入場景（開機時 GameRoot 用存檔的狀態，通勤從存檔的那一天開始）。</summary>
        void ContinueFromSave(SaveData saved)
        {
            GameRoot.PendingLoad = saved;
            SceneManager.LoadScene(gameObject.scene.name);
        }

        /// <summary>選了一班車：決定今天的計畫（她搭不搭同一班），到公司站的月台等車。測試可以直接呼叫。</summary>
        public void StartDay(string departureId)
        {
            _choosing?.Cancel();
            _departureMenuSuspended = false;
            int day = _root.State.Clock.Day;
            Plan = new CommuteDayPlan(_timetable, _heroineSchedule, _root.State.Seed, day, departureId);
            // 第八批 W4-B（nights）：E5 的那一天，她累、本來加班的話，加班拖到末班車（只換這一天）
            NightsAdjustPlan(day, departureId);
            RollMood(day);
            // 第八批 W4-A（日常）：今天她在做的小事、雨、誤點……照種子決定（沒有她的事的資料時什麼都沒有）
            ResetDaily(day);
            // 她今天會不會出現在你這節車廂：出發時決定，當天不變（躲你的那幾天、結局之後離開這條線，都不會）
            _sheSharesTrain = _root.State.Route.CanShareTrain(CharacterIds.Heroine);
            _root.State.Company.End();
            _saturday = null;
            ResetFlowDay();
            _dateTried = false;
            _dateLeaveHinted = false;
            E14BarShift.ResetFlow(); // E14：新的一天，一日店長的流程歸零
            _farewellTried = false;
            _visitTried = false;
            _sheIsLeaving = false;
            _dateSpotToday = null;
            _dateScoreToday = null;
            EndingOnScreen = Ending.None;
            CommuteMinute = Math.Max(0, Plan.Departure.departureMinute - PlatformLeadMinutes);
            // 一天的開始直接設定時鐘（新遊戲開機時時鐘是 18:40，選了 18:40 的車要回到 18:37 在月台等）；之後時間只往前走
            (int startDay, int startMinute) = Plan.ToClock(CommuteMinute);
            _root.State.Clock.Set(startDay, startMinute);
            Station = Plan.OriginStation;
            AtStation = false;
            TrainArrived = false;
            _segmentEventTried = false;
            _platformEventTried = false;
            _realSeconds = 0f;
            _root.Locations.PassengerSeedDay = Plan.Day;
            _root.Passengers.SetTargetDensity(DensityFor(Plan.Period));
            // 第八批（early）：她今天不在你這一班的話，挑好今天一個人的回家路上的那一段（沒有她的事的資料時什麼都沒有）
            ResetEarly(day);
            Go(CommutePhase.OriginPlatform, PlatformId, LocationRoot.DefaultSpawnId);
            Say($"公司站的月台：等 {GameClock.Format(Plan.Departure.departureMinute)} 的電車。");
        }

        /// <summary>她今天的心情（DESIGN.md §2.5：每天重新決定；同一份存檔、同一天結果相同）。</summary>
        void RollMood(int day)
        {
            _root.State.Relationships.SetMood(CharacterIds.Heroine, DailyMood.Roll(_root.State.Seed, day, CharacterIds.Heroine));
        }

        // ---- 每一幀 ----

        void Update()
        {
            switch (Phase)
            {
                case CommutePhase.ChooseDeparture:
                    // 第八批第三波：手機傳訊息（事件）的時候選班次的選單先收起來，說完之後再出現
                    if (_departureMenuSuspended && !Busy())
                    {
                        _departureMenuSuspended = false;
                        ChooseAsync();
                    }
                    break;
                case CommutePhase.OriginPlatform:
                    // 第八批 W4-A（日常）：她今天很糟（這一天月台巧遇不再另外發生）、誤點、觀察
                    if (UpdateDailyPlatform()) break;
                    // 第八批（early）：她不在這一班：一個人的那一段、要不要直接回家
                    if (UpdateEarlyPlatform()) break;
                    if (TryPlatformEvent()) break;
                    // 第八批第三波：日曆上的日子（她的生日：你知道而且遇到她）
                    if (TryStartCalendarEvent()) break;
                    if (!TrainArrived && !Busy()) Tick(DepartureMinuteNow);
                    if (!TrainArrived && CommuteMinute >= DepartureMinuteNow) TrainArrives();
                    break;
                case CommutePhase.Riding:
                    // 第八批 W4-B（nights）：末班車睡過頭（E5）：她問能不能靠一下、答應之後的睡著、機廠、救援
                    if (UpdateNightsRide()) break;
                    // 第八批 W4-A（日常）：到住家站時叫醒睡著的她、下雨的共傘；觀察
                    if (UpdateDailyRide()) break;
                    // 第八批（early）：她不在這一班：車上的那一段、要不要直接回家
                    if (UpdateEarlyRide()) break;
                    if (TryStartCalendarEvent()) break;
                    UpdateRide();
                    UpdateTrainChat();
                    break;
                case CommutePhase.Cafe:
                    UpdateActivity();
                    UpdateCafe();
                    break;
                case CommutePhase.Shift:
                    UpdateShift();
                    break;
                case CommutePhase.Saturday:
                    UpdateSaturdayMenu();
                    break;
                case CommutePhase.Shopping:
                    UpdateActivity();
                    break;
                case CommutePhase.Farewell:
                    UpdateFarewell();
                    break;
                case CommutePhase.Street:
                    // 第八批 W4-A（日常）：一起撐傘走到路口的那一段
                    if (UpdateDailyStreet()) break;
                    // 第八批（early）：她不在這一班：出站後街上的那一段；選了直接回家的話，演完就回到家
                    if (UpdateEarlyStreet()) break;
                    UpdateStreetGuide();
                    break;
                case CommutePhase.Elevator:
                    // 第八批 W4-B（nights）：電梯受困（E6）：走到一半停住、受困的那一段、救援
                    if (UpdateNightsElevator()) break;
                    if (_elevatorTimer > 0f)
                    {
                        _elevatorTimer -= Time.deltaTime;
                        if (_elevatorTimer <= 0f) Go(CommutePhase.Room, RoomId, LocationRoot.DefaultSpawnId);
                    }
                    break;
                case CommutePhase.Room:
                    UpdateRoom();
                    break;
                case CommutePhase.DaySummary:
                    // 按 E「睡覺」的那一幀，總結畫面才剛出現：同一個 E 不能順便把它關掉
                    if (Time.frameCount <= _summaryShownFrame) break;
                    Keyboard kb = Keyboard.current;
                    if (kb != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                    {
                        // 有結局時先看結局，再按一次才是當天總結
                        if (EndingOnScreen != Ending.None) DismissEnding();
                        else ContinueToNextDay();
                    }
                    break;
            }
            UpdateWalkThroughExits();
            UpdateScenery();
            // 第八批 thread：章的過場（播完之後收尾；序章、讀舊存檔之後補播現在這一章）
            UpdateChapters();
        }

        /// <summary>面向車門站到門前這麼久（秒，遊戲時間）就上（下）車。</summary>
        public const float WalkThroughDwellSeconds = 0.35f;
        /// <summary>車門開到這個程度（0–1）以上才能走進去；按 E 不受這個限制（到站的那一刻就可以按）。</summary>
        public const float WalkThroughDoorOpenness = 0.8f;

        /// <summary>
        /// 走進車門就上（下）車（2026-12-10）：有 <see cref="LocationExit.WalkThrough"/> 的出入口，玩家面向它站到門前一下子就等於按了。
        /// 事件、對話、換地點進行中不算；月台上要等看得到的車門開得差不多了才算。
        /// </summary>
        void UpdateWalkThroughExits()
        {
            if (_exits.Count == 0 || Busy()) return;
            IPlayerRig rig = _root != null ? _root.Rig : null;
            if (rig == null || rig.Body == null || rig.Camera == null) return;
            if (Phase == CommutePhase.OriginPlatform)
            {
                PlatformTrain train = _root.Location != null ? _root.Location.GetComponentInChildren<PlatformTrain>() : null;
                if (train != null && train.DoorOpenness < WalkThroughDoorOpenness) return;
            }
            else if (Phase == CommutePhase.Riding)
            {
                CarDoors doors = _root.Location != null ? _root.Location.GetComponentInChildren<CarDoors>() : null;
                if (doors != null && doors.Openness < WalkThroughDoorOpenness) return;
            }
            // 站的位置用「頭的正下方」：VR 的人會在自己的房間裡走動，頭不一定在玩家根物件的正上方
            Vector3 head = rig.Camera.transform.position, look = rig.Camera.transform.forward;
            var feet = new Vector3(head.x, rig.Body.position.y, head.z);
            for (int i = 0; i < _exits.Count; i++)
            {
                LocationExit exit = _exits[i];
                if (exit == null || !exit.TickWalkThrough(feet, look, Time.deltaTime, WalkThroughDwellSeconds)) continue;
                exit.OnPressed();
                return; // 按下去之後出入口的清單可能已經換掉了
            }
        }

        /// <summary>事件或對話進行中：時間停住（電車在兩站之間時不會到站，到站時不會開走）。</summary>
        bool Busy()
        {
            return _root.State.ActiveEvent != null || _root.Dialogue.IsRunning || _root.Locations.IsTransitioning;
        }

        /// <summary>時間往前走（現實時間換算成遊戲分鐘），最多走到 limit。</summary>
        void Tick(int limit)
        {
            _realSeconds += Time.deltaTime;
            while (_realSeconds >= RealSecondsPerGameMinute && CommuteMinute < limit)
            {
                _realSeconds -= RealSecondsPerGameMinute;
                CommuteMinute++;
                SetClock();
            }
        }

        void UpdateRide()
        {
            if (Busy()) return;
            if (AtStation)
            {
                if (Station == Plan.HomeStation) return; // 住家站：等你下車
                _stopTimer -= Time.deltaTime;
                if (_stopTimer <= 0f) Depart();
                return;
            }
            TrySegmentEvent();
            if (_root.State.ActiveEvent != null) return;
            int next = ArrivalMinuteNow(Station + 1);
            Tick(next);
            if (CommuteMinute >= next) ArriveAt(Station + 1);
        }

        // ---- 自動事件 ----

        /// <summary>
        /// 月台：她也在等同一班車時，擲一次月台的時段（例如月台巧遇）。要等換地點完成、她真的站在月台上才擲，
        /// 不然這一天的機會會在她出現之前就用掉；電車進站後就不擲了。開始了事件時回傳 true（時間停住，事件結束才進站）。
        /// </summary>
        bool TryPlatformEvent()
        {
            if (_platformEventTried || TrainArrived) return false;
            if (!AutoEventsEnabled || !HeroineOnTrain)
            {
                _platformEventTried = true;
                return false;
            }
            if (Busy() || CharacterActor.Find(CharacterIds.Heroine) == null) return false; // 還沒準備好：下一幀再試
            _platformEventTried = true;
            bool started = _root.Events.TrySelectAndStart(Plan.PlatformSlotId, Plan.Day, Plan.Period, IsAutoEvent, out string message);
            LastMessage = message;
            return started && _root.State.ActiveEvent != null;
        }

        /// <summary>搭乘：這一段（兩站之間）擲一次。前面的段已經發生過事件也照樣擲，每個事件照自己的冷卻。</summary>
        void TrySegmentEvent()
        {
            if (_segmentEventTried) return;
            _segmentEventTried = true;
            if (!AutoEventsEnabled) return;
            // 第八批 W4-A（日常）：她睡著的這一趟不會有任何事件（R8：睡著的人不能被問任何事）
            if (HeroineDozing) return;
            // 第八批 W4-B（nights）：末班車睡過頭（E5）條件都符合的那一天，電車離開第二站之後自己開始
            if (TryStartNightOnSegment()) return;
            _root.Events.TrySelectAndStart(Plan.SegmentSlotId(Station), Plan.Day, Plan.Period, IsAutoEvent, out string message);
            LastMessage = message;
        }

        // ---- 電車 ----

        void TrainArrives()
        {
            TrainArrived = true;
            AddBoardExit();
            Say("電車進站了：面向開著的車門走過去就上車（對準車門按 E 也可以）。");
        }

        void Board()
        {
            Station = Plan.OriginStation;
            AtStation = true;
            _stopTimer = StationStopSeconds;
            Go(CommutePhase.Riding, CarId, LocationRoot.DefaultSpawnId);
        }

        void Depart()
        {
            AtStation = false;
            _segmentEventTried = false;
            _scenery = _root.Location != null ? _root.Location.GetComponentInChildren<WindowScenery>() : null;
            Say($"往{Plan.StationName(Plan.HomeStation)}方向，下一站：{Plan.StationName(Station + 1)}。");
            // 第八批 W4-A（日常）：雨從電車上開始下；離開出發的那一站時，她累、坐著的日子可能睡著
            DailyOnDepart();
        }

        void ArriveAt(int station)
        {
            Station = station;
            AtStation = true;
            _stopTimer = StationStopSeconds;
            CommuteMinute = Math.Max(CommuteMinute, ArrivalMinuteNow(station));
            SetClock();
            if (station == Plan.HomeStation)
            {
                AddAlightExits();
                Say($"{Plan.StationName(station)}到了：面向開著的車門走過去就下車（對準車門按 E 也可以）。");
            }
            else Say($"{Plan.StationName(station)}到了。");
        }

        /// <summary>窗外街景在站上停下來、開車後再加速（現實時間約 2 秒的平滑）。</summary>
        void UpdateScenery()
        {
            if (Phase != CommutePhase.Riding)
            {
                _scenery = null;
                return;
            }
            if (_scenery == null && _root.Location != null)
            {
                _scenery = _root.Location.GetComponentInChildren<WindowScenery>();
                if (_scenery != null && _scenery.speed > 0.1f) _sceneryCruise = _scenery.speed;
            }
            if (_scenery == null) return;
            float target = AtStation ? 0f : _sceneryCruise;
            _scenery.speed = Mathf.Lerp(_scenery.speed, target, 1f - Mathf.Exp(-Time.deltaTime / 1.2f));
        }

        // ---- 換地點與出入口 ----

        void Go(CommutePhase phase, string locationId, string spawnId)
        {
            LocationDefinition definition = _root.Content != null ? _root.Content.FindLocation(locationId) : null;
            if (definition == null)
            {
                Say($"內容清單裡沒有地點 {locationId}");
                return;
            }
            CommutePhase previous = Phase;
            Phase = phase;
            // 出入口要等確定換得了地點才清掉：被拒絕時（事件還沒結束、手上拿著東西）出入口要留著，不然會卡在原地
            if (!_root.Locations.TryEnter(definition, spawnId, out string why))
            {
                Phase = previous;
                Say("現在不能離開：" + why);
                return;
            }
            ClearExits();
        }

        void OnEntered(LocationRoot location)
        {
            ClearExits();
            _floorButton = null;
            _streetGuide = null;
            _streetGuidePending = false;
            switch (Phase)
            {
                case CommutePhase.OriginPlatform:
                    if (TrainArrived) AddBoardExit();
                    if (HeroineOnTrain) Say("月台上，她也在等同一班車。");
                    else if (Plan.HeroineRides && _root.State.Route.AvoidanceOf(CharacterIds.Heroine) == Avoidance.OtherCar)
                        Say("她站在月台的另一頭，沒有往這邊看。");
                    break;
                case CommutePhase.Riding:
                    if (AtStation && Station == Plan.HomeStation) AddAlightExits();
                    break;
                case CommutePhase.HomePlatform:
                    AddExit("出站", location, LocationRoot.DefaultSpawnId, back: 1.0f, height: 1.2f, size: new Vector3(1.8f, 2.4f, 0.4f), OnExitStation);
                    Say(Accompanied ? "她和你一起下車了。出站：樓梯在月台中間。" : "出站：樓梯在月台中間。");
                    break;
                case CommutePhase.Cafe:
                    // 約會的地點（約會地點表）：出口在 start 正後方（表裡每個地點同一個合約）；提示照地點說（咖啡廳、餐廳是對面，長椅、電影院是旁邊）
                    AddExit("離開", location, LocationRoot.DefaultSpawnId, back: 1.0f, height: 1.2f, size: new Vector3(1.4f, 2.4f, 0.4f), OnLeaveCafe);
                    Say(SpotOrCafe(location).ArrivalHint, StreetHintSeconds);
                    BeginDateHere(location);
                    // 第八批第三波：活動點的標記（第二件事、新去處的每一件事、百貨的櫃位）
                    CreateMarkers(location);
                    break;
                case CommutePhase.Shift:
                    AddExit("離開", location, LocationRoot.DefaultSpawnId, back: 1.0f, height: 1.2f, size: new Vector3(1.4f, 2.4f, 0.4f), OnLeaveShift);
                    BeginShiftHere();
                    break;
                case CommutePhase.Shopping:
                    AddExit("離開", location, LocationRoot.DefaultSpawnId, back: 1.0f, height: 1.2f, size: new Vector3(1.4f, 2.4f, 0.4f), OnLeaveShopping);
                    CreateMarkers(location);
                    Say(_shopThenOuting ? FlowTexts.StoreIntroThenHer : FlowTexts.StoreIntroAlone, StreetHintSeconds);
                    break;
                case CommutePhase.Saturday:
                    // 選單等淡入結束才擺（RequestSaturdayMenu）
                    RequestSaturdayMenu();
                    break;
                case CommutePhase.Farewell:
                    // 道別的事件在 UpdateFarewell 開始（等換地點結束、她站好）；事件結束之後才有「回家」
                    break;
                case CommutePhase.Street:
                    // 第八批 W4-A（日常）：一起撐傘走到路口的那一天，先跑雨天的那一段（UpdateDailyStreet），她回家之後才是一個人回家的路
                    if (!UmbrellaWalkPending) BeginStreet(location, withHer: Accompanied);
                    break;
                case CommutePhase.Elevator:
                    foreach (PressButton b in location.GetComponentsInChildren<PressButton>())
                        if (b.InteractableName == HomeFloorButton) _floorButton = b;
                    if (_floorButton != null) _floorButton.Pressed += OnFloorPressed;
                    Say($"按 {HomeFloorButton}。");
                    break;
                case CommutePhase.Room:
                    AddBedExit(location);
                    Say(HeroineIsHere() ? "到家了。她跟著你進門。" : "到家了：對準床按 E 睡覺，結束今天。");
                    break;
            }
            // 第八批 W4-A（日常）：海報、她在做的小事、販賣機、雨、找她聊天的提示（沒有她的事的資料時什麼都不做）
            DailyOnEntered(location);
            // 第八批 W4-B（nights）：受困的電梯、救援之後的電梯、機廠的車廂
            NightsOnEntered(location);
            // 第八批（early）：一個人的回家路（月台、街上的那一段什麼時候開始）
            EarlyOnEntered(location);
        }

        /// <summary>街道：放「回家」的出入口。一個人時提示公寓在哪裡、看你往哪走；和她一起時已經站在公寓門口。</summary>
        void BeginStreet(LocationRoot location, bool withHer)
        {
            AddExit("回家", location, "apartment_entrance", back: 1.0f, height: 1.2f, size: new Vector3(1.4f, 2.4f, 0.4f), OnGoHome);
            if (withHer)
            {
                Say("公寓到了：自動門在你背後，按 E 一起進去。", StreetHintSeconds);
                return;
            }
            Say(StreetHint, StreetHintSeconds);
            // 玩家放好、換地點結束之後才開始看他往哪走（見 UpdateStreetGuide）
            _streetGuidePending = true;
        }

        /// <summary>她現在是不是在這個地點（場景裡啟用中的她）。</summary>
        static bool HeroineIsHere() => CharacterActor.Find(CharacterIds.Heroine) != null;

        // ---- 下車後的分支（M5 第四批）----

        /// <summary>今天的同行計畫（她答應一起去哪裡）；沒有就是 null。</summary>
        CompanionPlan CompanionToday()
        {
            CompanionPlan plan = _root.State.Company.Current;
            return plan != null && Today >= 0 && plan.CharacterId == CharacterIds.Heroine && plan.Day == Today ? plan : null;
        }

        /// <summary>
        /// 這個地點在約會地點表裡的那一筆。不在表裡時（正常的流程不會發生：出站時只會帶到表裡的地點）當成咖啡廳，維持原本的行為。
        /// </summary>
        static DateSpot SpotOrCafe(LocationRoot location)
        {
            DateSpot spot = location != null ? DateSpots.Find(location.Id) : null;
            return spot ?? DateSpots.Cafe;
        }

        /// <summary>現在所在的約會地點（<see cref="CommutePhase.Cafe"/> 這個階段用）。</summary>
        DateSpot CurrentDateSpot() => SpotOrCafe(_root.Location);

        /// <summary>
        /// 約會的地點（約會地點表：咖啡廳、公園、水族館、餐廳、電影院）：你在那個地點的 date_seat_player 坐下（咖啡廳是她對面，長椅是她旁邊），
        /// 那個地點的約會事件就開始（只試一次；她不在場、或事件開始不了時不會卡住，照樣可以離開）。
        /// </summary>
        void UpdateCafe()
        {
            // 星期六和她出門（第八批第三波）：到了之後先跑一小段（旁白帶過路程、她說一兩句），再開始約會
            if (TryStartSaturdayArrival()) return;
            // 日曆上的日子（特展、上映、她的生日）：進場之後跑那一天的節點（一次）
            if (TryStartCalendarEvent()) return;
            if (_dateTried)
            {
                // 一日店長（E14）：約會裡你答應了她的提議時，約會結束之後接著進行（開店、事件、收店）；進行中這裡不做別的事
                // （只在咖啡廳有作用：別的約會地點沒有吧台，CafeBar.Current 是 null）
                if (E14BarShift.Drive(_root)) return;
                // 約會結束了：提示一次怎麼離開（你還坐著）
                if (!_dateLeaveHinted && !Busy())
                {
                    _dateLeaveHinted = true;
                    // 第八批第三波：還可以再一起做一件事（舊去處的第二件）時，提示後面加一句（沒有資料、沒有標記時是空字串）
                    if (_root.Router.IsSeated) Say(CurrentDateSpot().LeaveHint + NextActivityNote(), StreetHintSeconds);
                }
                return;
            }
            if (Busy()) return;
            if (!HeroineIsHere())
            {
                _dateTried = true; // 她不在（例如沒有同行就被帶到這裡）：沒有約會，可以直接離開
                return;
            }
            // 新的去處（第八批第三波）：沒有坐下的事件，約會由活動點組成；做完第一件事之後才算（UpdateActivity）
            if (!CurrentDateSpot().HasSitDownEvent) return;
            if (!(_root.Router.CurrentSeat is SeatSpot seat) || seat.name != CurrentDateSpot().PlayerSeatName) return;
            StartDate();
        }

        void StartDate()
        {
            // 新的去處（第八批第三波）：沒有坐下的事件，直接開始第一個還沒做的活動點（除錯的 F9、機器人玩家）
            if (!CurrentDateSpot().HasSitDownEvent)
            {
                StartFirstActivity();
                return;
            }
            _dateTried = true;
            // 第八批：你坐下就是做了這個去處的那件事（咖啡廳是幫她點；StoryHooks 的對照表），約會離開時一起評分
            StoryState story = _root.State.Story;
            if (story.CurrentDate != null) story.DoActivity(StoryHooks.MainActivity(story.CurrentDate.VenueId));
            if (!_root.Events.TryStartIgnoringChance(CurrentDateSpot().EventId, out string why))
                Say("（約會的事件沒有開始：" + why + "）");
        }

        /// <summary>
        /// 到了約會的地點、她也在（同行）：開始一次約會（Core 的 StoryState.BeginDate：付這個去處的錢，不夠就她請客；選這個地方本身算用上她喜歡這裡的事）。
        /// 一天一次；沒有同行（例如除錯換過來）時不算約會。
        /// </summary>
        void BeginDateHere(LocationRoot location)
        {
            StoryState story = _root.State.Story;
            if (!Accompanied || location == null || story.CurrentDate != null || _dateScoreToday != null) return;
            DateSession date = story.BeginDate(location.Id, Today);
            if (date.SheTreated) Say($"（錢不夠付這裡的錢：她說今天她請客。錢包 {Yen(story.Money)}）", StreetHintSeconds);
        }

        /// <summary>
        /// 約會結束（離開約會的地點；一天結束時還沒離開也算）：評分、加好感、留回憶、揭曉做過的事（Core 的 StoryState.FinishDate），
        /// 畫面上說一句結果（照等級：普通、開心、難忘）。沒有進行中的約會時什麼都不做。
        /// </summary>
        void FinishDateIfAny()
        {
            DateScore score = _root.State.Story.FinishDate();
            if (score == null) return;
            _dateScoreToday = score;
            Say(DateResultLine(score), StreetHintSeconds);
        }

        /// <summary>約會結束時的那一句話（照等級；多了回憶、多知道了她的事也說）。測試也用這個檢查。</summary>
        public string DateResultLine(DateScore score)
        {
            if (score == null) return string.Empty;
            string line = score.Tier == DateTier.Unforgettable ? "今天的事，她大概會記很久。"
                : score.Tier == DateTier.Happy ? "她今天很開心。" : "她今天看起來很放鬆。";
            StoryState story = _root.State.Story;
            var notes = new List<string>();
            foreach (string id in score.NewMemories)
            {
                MemoryInfo memory = story.Catalog.Memory(id);
                string title = memory != null && memory.Title.Length > 0 ? memory.Title : null;
                // 程式產生的回憶（照片、送了她想要的東西）不在資料表裡：標題記在那一筆回憶上（2026-12-10：原本印出代號）
                if (title == null)
                    foreach (MemoryRecord record in story.Memories)
                        if (record != null && record.id == id && !string.IsNullOrEmpty(record.title)) title = record.title;
                notes.Add("相簿多了一張：" + (title ?? id));
            }
            if (score.Revealed.Count > 0) notes.Add($"筆記本多了 {score.Revealed.Count} 件她的事");
            return notes.Count == 0 ? line : line + "（" + string.Join("；", notes) + "）";
        }

        void OnLeaveCafe()
        {
            if (Phase != CommutePhase.Cafe) return;
            if (E14BarShift.InProgress)
            {
                Say("還在當店長：先按吧台檯面上的鈴收工。"); // E14 進行中不能直接走
                return;
            }
            if (!_dateTried && HeroineIsHere())
            {
                Say(CurrentDateSpot().WaitHint);
                return;
            }
            // 先確定現在換得了地點，才結束約會（評分是收不回來的）：對話還在進行、正在換地點的時候按了離開，
            // 不能先把約會結算掉、活動的狀態清掉，然後才被擋下來。2026-12-10 實機試玩抓到的：活動的對話說到一半按了離開，
            // 約會提早結束（後面「記得」的選項不算分）、活動做完的提示沒有出現、之後的圓圈都說「這裡要和她一起來才能做」。
            string blocked = _root.Locations.WhyNotNow();
            if (blocked != null)
            {
                Say("現在不能離開：" + blocked);
                return;
            }
            // 離開約會的地點：約會結束、評分（第八批）；路人的人數回到這個時段平常的樣子
            FinishDateIfAny();
            LeaveActivities();
            _root.Passengers.SetTargetDensity(DensityFor(PeriodNow));
            // 星期六：回到街上時天已經黑了（時鐘往後調；平日不動）
            SetSaturdayClock(FlowSpec.SaturdayEveningMinute);
            // 有同行才有「送她到路口」；沒有的話（例如除錯跳過）直接回到街上
            if (Accompanied) Go(CommutePhase.Farewell, StreetId, HomeStreetSpec.JunctionSpawnId);
            else Go(CommutePhase.Street, StreetId, LocationRoot.DefaultSpawnId);
        }

        /// <summary>
        /// 送她到路口：換地點結束、她站好之後開始道別的事件（只試一次）；事件結束之後，她答應來你家就一起到公寓門口，
        /// 不然她回家（淡出淡入），你從路口自己走回去。
        /// </summary>
        void UpdateFarewell()
        {
            if (Busy() || _sheIsLeaving) return;
            if (!_farewellTried)
            {
                _farewellTried = true;
                if (HeroineIsHere() && !_root.Events.TryStartIgnoringChance(E9Farewell.EventId, out string why))
                    Say("（道別的事件沒有開始：" + why + "）");
                if (_root.State.ActiveEvent != null) return;
            }
            AfterFarewell();
        }

        void AfterFarewell()
        {
            CompanionPlan plan = CompanionToday();
            if (plan != null && plan.DestinationId == RoomId)
            {
                // 她答應來你家：兩個人一起到公寓門口（路上用淡出淡入帶過）
                Go(CommutePhase.Street, StreetId, HomeStreetSpec.ApartmentEntranceSpawnId);
                return;
            }
            SheGoesHome(() =>
            {
                Phase = CommutePhase.Street;
                if (_root.Location != null) BeginStreet(_root.Location, withHer: false);
            });
        }

        /// <summary>
        /// 她回家了：畫面淡出、同行結束、她離開、淡入，然後做 then。她坐著的話先讓她站起來（座位才會空出來）。
        /// 讓她離開不需要任何人同意，所以這裡直接結束同行。
        /// </summary>
        void SheGoesHome(Action then)
        {
            _sheIsLeaving = true;
            void Leave()
            {
                CharacterActor heroine = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
                if (heroine != null && heroine.Body != null && heroine.Body.IsSeated) heroine.Body.StandUp(animate: false);
                _root.State.Company.End();
                _root.Locations.RefreshHeroine();
                _sheIsLeaving = false;
                then?.Invoke();
            }
            if (!_root.Locations.TryBlink(Leave, out _)) Leave();
        }

        /// <summary>
        /// 你的住處：她跟著進門時，開始「來你家」的事件（只試一次）；事件結束之後她回家，你才能睡覺。
        /// </summary>
        void UpdateRoom()
        {
            if (Busy() || _sheIsLeaving || !HeroineIsHere()) return;
            if (!_visitTried)
            {
                _visitTried = true;
                if (!_root.Events.TryStartIgnoringChance(E13Visit.EventId, out string why))
                    Say("（來你家的事件沒有開始：" + why + "）");
                if (_root.State.ActiveEvent != null) return;
            }
            SheGoesHome(() => Say("她回去了。對準床按 E 睡覺，結束今天。"));
        }

        void AddBoardExit()
        {
            LocationRoot location = _root.Location;
            if (location == null || location.Definition == null || location.Definition.id != PlatformId) return;
            // 「下車後站的位置」面向月台內側，車門在它背後的月台邊緣
            int first = _exits.Count;
            AddExit("上車", location, "from_train", back: 0.85f, height: 1.15f, size: new Vector3(1.4f, 2.3f, 0.3f), Board);
            if (_exits.Count == first) return;
            // 2026-12-10：原本只有上面這一道門能上車，使用者走到別的開著的門按 E 沒有反應。
            // 停在可走區段的每一道門都放一個（位置＝上面那一個沿著月台平移到每一道門的中心）；每一個都可以直接走進去。
            LocationExit original = _exits[first];
            original.WalkThrough = true;
            var box = original.GetComponent<BoxCollider>();
            float originalZ = StationPlatformSpec.FromTrainPosition.z;
            foreach (float doorZ in StationPlatformSpec.BoardingDoorZs())
            {
                if (Mathf.Abs(doorZ - originalZ) < 0.01f) continue;
                Vector3 center = original.transform.position + location.transform.TransformVector(new Vector3(0f, 0f, doorZ - originalZ));
                LocationExit exit = LocationExit.Create(location.transform, "上車", center, box != null ? box.size : new Vector3(1.4f, 2.3f, 0.3f));
                exit.transform.rotation = original.transform.rotation;
                exit.WalkThrough = true;
                exit.Pressed += Board;
                _exits.Add(exit);
            }
        }

        void AddAlightExits()
        {
            LocationRoot location = _root.Location;
            if (location == null || location.Definition == null || location.Definition.id != CarId) return;
            // 只有月台那一側的門會開（TrainExteriorSpec.PlatformSide），「下車」只放在那一側的門
            int side = TrainExteriorSpec.PlatformSide;
            foreach (float door in TrainCarSpec.DoorCenters)
            {
                Vector3 center = new Vector3(side * (TrainCarSpec.HalfWidth - 0.12f), 1.0f, door);
                LocationExit exit = LocationExit.Create(location.transform, "下車", center, new Vector3(0.2f, 1.9f, TrainCarSpec.DoorWidth - 0.1f));
                exit.WalkThrough = true;
                exit.Pressed += Alight;
                _exits.Add(exit);
            }
        }

        void AddBedExit(LocationRoot location)
        {
            HisRoomSpec.Footprint bed = HisRoomSpec.Bed;
            Vector3 center = new Vector3((bed.XMin + bed.XMax) / 2f, bed.Height + 0.12f, (bed.ZMin + bed.ZMax) / 2f);
            LocationExit exit = LocationExit.Create(location.transform, "睡覺", center, new Vector3(bed.XMax - bed.XMin, 0.24f, bed.ZMax - bed.ZMin));
            exit.Pressed += Sleep;
            _exits.Add(exit);
        }

        /// <summary>在某個出生點附近放出入口：出生點背後 back 公尺、高 height 公尺。</summary>
        void AddExit(string label, LocationRoot location, string spawnId, float back, float height, Vector3 size, Action onPressed)
        {
            LocationSpawnPoint spawn = location.FindSpawnOrDefault(spawnId);
            if (spawn == null) return;
            Vector3 forward = spawn.Facing * Vector3.forward;
            Vector3 center = spawn.Position - forward * back + Vector3.up * height;
            LocationExit exit = LocationExit.Create(location.transform, label, center, size);
            exit.transform.rotation = spawn.Facing;
            exit.Pressed += onPressed;
            _exits.Add(exit);
        }

        void ClearExits()
        {
            foreach (LocationExit exit in _exits)
                if (exit != null) Destroy(exit.gameObject);
            _exits.Clear();
            if (_floorButton != null) _floorButton.Pressed -= OnFloorPressed;
            _floorButton = null;
        }

        void Alight()
        {
            if (Phase != CommutePhase.Riding || !AtStation || Station != Plan.HomeStation) return;
            Go(CommutePhase.HomePlatform, PlatformId, "from_train");
        }

        void OnExitStation()
        {
            // 第八批 W4-A（日常）：她答應一起撐傘：兩個人走到路口
            if (TryUmbrellaExit()) return;
            CompanionPlan plan = CompanionToday();
            DateSpot spot = plan != null ? DateSpots.Find(plan.DestinationId) : null;
            if (spot != null && _root.Content != null && _root.Content.FindLocation(spot.LocationId) != null)
            {
                // 約會的地點（約會地點表）：背景人物照那個地點和時段（咖啡廳不會像尖峰的電車那樣坐滿；換地點失敗時下面的 Go 不會動到人數以外的東西）
                _root.Passengers.SetTargetDensity(spot.DensityFor(Plan.Period));
                Go(CommutePhase.Cafe, spot.LocationId, LocationRoot.DefaultSpawnId);
                if (Phase == CommutePhase.Cafe) _dateSpotToday = spot.LocationId;
            }
            else if (plan != null && plan.DestinationId == RoomId)
                Go(CommutePhase.Street, StreetId, HomeStreetSpec.ApartmentEntranceSpawnId);
            // 第八批第三波：她沒有和你同行、百貨（下班後開著）有登記時，多一個選擇「回家／去百貨逛逛」（第一個照舊是回家）
            else if (plan == null && StoreAvailable(saturday: false))
                AskHomeOrStoreAsync();
            else
                Go(CommutePhase.Street, StreetId, LocationRoot.DefaultSpawnId);
        }

        void OnGoHome() => Go(CommutePhase.Elevator, ElevatorId, LocationRoot.DefaultSpawnId);

        void OnFloorPressed()
        {
            // 第八批 W4-B（nights）：電梯困住的這一段按樓層沒有用
            if (NightsBlocksFloorButton()) return;
            if (Phase != CommutePhase.Elevator || _elevatorTimer > 0f) return;
            _elevatorTimer = ElevatorRideSeconds;
            Say("電梯往上……");
        }

        void Sleep()
        {
            if (Phase != CommutePhase.Room) return;
            // 第八批 thread：今天跨過了一個階段 → 先播這一章的過場，播完才結束這一天
            if (ChapterBeforeSleep()) return;
            string why = _root.Locations.WhyNotNow();
            if (why == null && HeroineIsHere()) why = "她還在，先陪她";
            if (why != null)
            {
                Say("現在不能睡：" + why);
                return;
            }
            EndDay();
        }

        // ---- 一天結束 ----

        void EndDay()
        {
            ClearExits();
            // 第八批第三波：星期六沒有班次（Plan 是 null）——沒有上班的收入、不記通勤筆記、不更新戒心和結局（那些照通勤日算）
            bool saturday = Plan == null && _saturday != null;
            int day = Today;
            GameState state = _root.State;
            // 第八批：約會還沒結束就一起結束（評分）；今天的收入照下班的時段入帳
            FinishDateIfAny();
            if (!saturday) state.Story.EarnWorkday(day, Plan.Period);
            // 同行只在當天有效（R11）；通勤筆記記下今天搭哪班、有沒有遇到她；更新戒心、檢查結局；她晚上的訊息
            state.Company.End();
            Ending ending = Ending.None;
            if (!saturday)
            {
                state.Phone.RecordRide(day, Plan.Departure.id, HeroineOnTrain);
                ending = state.Route.EndDay(CharacterIds.Heroine, day);
            }
            // 星期六的約：今天約好了卻沒去（在家休息、打工…）→ 約取消、她晚上傳一則訊息；已經過了的約清掉
            SettleSaturdayPlan(day);
            // 今天是她的生日、你卻不知道：隔天她會淡淡地提一句
            SettleBirthday(day);
            ReceiveNightMessage(day, ending);
            Summary = BuildSummary();
            // 第八批 thread：當天總結的最前面多一段「〈章的標題〉　下一步：……」（平日、星期六都有）
            Summary = WithChapterLine(Summary);
            EndingOnScreen = ending;
            // 隔天：出發那天的下一個通勤日（末班車過了午夜也一樣，不會跳過一天；週末照設定跳過）。
            // 第八批第三波：有「她的事」的資料時，星期五之後是星期六（可以玩的一天）；星期六之後是星期一
            (int nextDay, int nextMinute) = NextDayAfter(day, saturday);
            state.Clock.Set(nextDay, nextMinute);
            LastSaveSucceeded = false;
            if (_root.State.ActiveEvent == null)
            {
                try
                {
                    SaveSlot.Write(_root.State.Capture());
                    LastSaveSucceeded = true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("存檔失敗：" + e.Message);
                }
            }
            Phase = CommutePhase.DaySummary;
            _summaryShownFrame = Time.frameCount;
            Say(LastSaveSucceeded ? "已存檔。按 E 進入隔天。" : "沒有存檔。按 E 進入隔天。");
            // 結局畫面是桌面的 IMGUI；提示也說一聲（VR 的對話面板看得到提示，完整的 VR 結局畫面之後再做）
            if (ending != Ending.None) Say(EndingTexts.Title(ending) + "（按 E 繼續）", StreetHintSeconds);
        }

        /// <summary>
        /// 她晚上傳的訊息（朋友以上）：照今天發生的事挑一則。今天的同意結果從同意紀錄裡找（事件 id 裡有「@d第幾天#」）。
        /// 壞結局、她在躲你的時候不傳。
        /// </summary>
        void ReceiveNightMessage(int day, Ending ending)
        {
            GameState state = _root.State;
            if (ending == Ending.Bad || ending == Ending.Normal) return;
            if (state.Relationships.StageOf(CharacterIds.Heroine) < RelationshipStage.Friends) return;
            if (!state.Route.CanShareTrain(CharacterIds.Heroine)) return;
            string text = null;
            // 第八批 W4-A（日常）：每一則訊息的種類（回覆的選項、隔天她接的那一句照這個）
            string kind = null;
            void Set(string t, string k)
            {
                text = t;
                kind = k;
            }
            string marker = $"@d{day}#";
            foreach (ConsentResolution r in state.Consent.Log)
            {
                if (r.CharacterId != CharacterIds.Heroine || r.EventInstanceId == null || !r.EventInstanceId.Contains(marker)) continue;
                switch (r.RequestId)
                {
                    case "confess":
                        if (r.IsAccepted) Set(PhoneTexts.AfterConfession, DailyTexts.NightKinds.ConfessYes);
                        else if (r.IsRefusalByCharacter) Set(PhoneTexts.AfterConfessionNotYet, DailyTexts.NightKinds.ConfessNotYet);
                        break;
                    case "come_over":
                        if (r.IsAccepted) Set(PhoneTexts.AfterVisit, DailyTexts.NightKinds.Visit);
                        break;
                    case "first_date":
                        if (text != null) break;
                        if (r.IsAccepted) Set(PhoneTexts.AfterFirstDate, DailyTexts.NightKinds.FirstDate);
                        else if (r.IsRefusalByCharacter) Set(PhoneTexts.AfterInviteRefused, DailyTexts.NightKinds.InviteRefused);
                        break;
                    case "go_out":
                        // 再約一次：照今天去的約會地點說（咖啡廳是原本的 PhoneTexts.AfterDate；公園、水族館的話在約會地點表）
                        if (text != null) break;
                        if (r.IsAccepted) Set((DateSpots.Find(_dateSpotToday) ?? DateSpots.Cafe).NightMessage(day), DailyTexts.NightKinds.Date);
                        else if (r.IsRefusalByCharacter) Set(PhoneTexts.AfterInviteRefused, DailyTexts.NightKinds.InviteRefused);
                        break;
                    case "exchange_contacts":
                        if (text == null && r.IsAccepted) Set(PhoneTexts.AfterContacts, DailyTexts.NightKinds.Contacts);
                        break;
                    case StoryState.SaturdayRequestId:
                        // 第八批第三波：她答應了這個星期六（約好的去處寫在訊息裡）
                        if (text != null) break;
                        if (r.IsAccepted && state.Story.SaturdayPlanAgreedDay == day && state.Story.SaturdayPlanDay > day)
                            Set(FlowTexts.SaturdayAgreedMessage(VenueName(state.Story.SaturdayPlanVenue)), DailyTexts.NightKinds.SaturdayAgreed);
                        else if (r.IsRefusalByCharacter) Set(PhoneTexts.AfterInviteRefused, DailyTexts.NightKinds.InviteRefused);
                        break;
                }
            }
            string saturdayText = SaturdayNightMessage(day, text);
            if (saturdayText != text) Set(saturdayText, IsSaturdayToday && _saturday.Summary.MissedDate ? DailyTexts.NightKinds.SaturdayNoShow : DailyTexts.NightKinds.Date);
            // 第八批 W4-A（日常）：今天沒有特別的事件時，照今天的日常傳一則（她睡著了、你請她喝的、下雨……；什麼都沒有的晚上偶爾也傳）
            if (text == null && !IsSaturdayToday) (text, kind) = DailyNightMessage(day);
            if (text != null)
            {
                state.Phone.AddMessage(day, CharacterIds.Heroine, text);
                if (state.Story.RequirementsActive) state.Story.RecordNightMessage(day, kind ?? DailyTexts.NightKinds.Plain);
            }
        }

        /// <summary>結局畫面按 E：換成當天總結。</summary>
        public void DismissEnding()
        {
            EndingOnScreen = Ending.None;
            _summaryShownFrame = Time.frameCount;
        }

        string BuildSummary()
        {
            if (Plan == null && _saturday != null) return BuildSaturdaySummary();
            var sb = new StringBuilder();
            GameClock clock = _root.State.Clock;
            sb.AppendLine($"第 {Plan.Day + 1} 天（{WeekdayName(GameClock.WeekdayOf(Plan.Day))}）結束");
            sb.AppendLine($"搭的車：{PeriodName(Plan.Period)} {GameClock.Format(Plan.Departure.departureMinute)} 發車，{GameClock.Format(ArrivalMinuteNow(Plan.HomeStation))} 到{Plan.StationName(Plan.HomeStation)}" +
                (DelayNow > 0 ? $"（誤點 {DelayNow} 分鐘）" : string.Empty));
            Avoidance avoidance = _root.State.Route.AvoidanceOf(CharacterIds.Heroine);
            sb.AppendLine(HeroineOnTrain ? "她今天搭同一班車。"
                : _root.State.Route.Ending == Ending.Normal || avoidance == Avoidance.Gone ? "她不再搭這條線了。"
                : Plan.HeroineRides && !_sheSharesTrain ? "她今天搭同一班，但上了別節車廂。"
                : Plan.HeroineDeparture == null ? "她今天沒有搭這條線。" : "她今天搭別的班次。");
            if (avoidance == Avoidance.OtherCar) sb.AppendLine("她好像在躲你：換了車廂。給她一點空間。");
            else if (avoidance == Avoidance.OtherTrain) sb.AppendLine("她好像在躲你：改搭別的班次了。");
            RelationshipState r = _root.State.Relationships.Get(CharacterIds.Heroine);
            sb.AppendLine(RelationshipSummary.Line(_root.State, Homebound.Runtime.Collection.CollectionTracker.DayStart(_root.State, Plan.Day))); // collect1：今天的變化、說得出口的條件（r 照舊留著）
            AppendStorySummary(sb);
            int events = 0;
            foreach (EventFireRecord record in _root.State.Events.History)
            {
                if (record.day != Plan.Day) continue;
                // 月台上「她今天不在這一班」那一句只是直接回家的入口，不算今天發生的事件（一個人的那一段照算）
                if (record.eventId == EarlyLife.HomeEventId) continue;
                events++;
            }
            sb.Append($"今天發生的事件：{events} 個");
            return sb.ToString();
        }

        /// <summary>當天總結的第八批那幾行：今天的收支和錢包、約會的結果、多知道的她的事、相簿多的回憶。</summary>
        void AppendStorySummary(StringBuilder sb)
        {
            DayReport report = _root.State.Story.ReportFor(Today);
            sb.AppendLine($"錢：今天收入 +{Yen(report.Income)}　支出 −{Yen(report.Spent)}　錢包 {Yen(report.Balance)}");
            if (_dateScoreToday != null)
            {
                VenueInfo venue = _root.State.Story.Catalog.Venue(_dateScoreToday.VenueId);
                string name = venue != null && venue.Name.Length > 0 ? venue.Name : _dateScoreToday.VenueId;
                sb.AppendLine($"約會：{name}——{DateScore.TierName(_dateScoreToday.Tier)}（{DateResultLine(_dateScoreToday)}）");
            }
            if (report.NewFacts.Count > 0) sb.AppendLine($"筆記本：今天多知道了 {report.NewFacts.Count} 件她的事（{string.Join("、", report.NewFacts)}）");
            if (report.NewMemories.Count > 0) sb.AppendLine($"相簿：{string.Join("、", report.NewMemories)}");
            // 第八批第三波：今天送的禮物、包包、星期六的約
            AppendFlowSummary(sb, Today);
            // 第八批 W4-A（日常）：今天注意到的、請她喝的、小事件、雨、誤點
            AppendDailySummary(sb);
        }

        /// <summary>錢的寫法（例如 2,000 圓）。</summary>
        public static string Yen(int amount) => amount.ToString("N0", CultureInfo.InvariantCulture) + " 圓";

        // ---- 車上聊天（第八批）----

        /// <summary>
        /// 車上聊天：她在車上、聊得來以上、今天還沒在車上聊過（<see cref="TrainChat.WhyNotNow"/>），準心對著她、兩手空空時，
        /// 畫面上出現「[E] 找她聊天」，按 E 開始。不是碰她：只是一段對話的入口（R13 的白名單照舊；路由器那邊空手對著她按 E 還是沒有動作）。
        /// </summary>
        void UpdateTrainChat()
        {
            _trainChatAimed = false;
            if (Busy() || GamePause.BlocksGameplayInput || _root.Events.ActiveScript != null) return;
            DesktopInput desktop = _root.Desktop;
            if (desktop == null || !desktop.IsCursorLocked || desktop.InDialogue) return;
            if (!(desktop.Aimed is ICharacterTarget target) || target.CharacterId != CharacterIds.Heroine) return;
            if (_root.Router.HeldIn(HandSide.Right) != null || _root.Router.HeldIn(HandSide.Left) != null) return;
            if (TrainChat.WhyNotNow(_root.Events) != null) return;
            _trainChatAimed = true;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame) TryStartTrainChat(out _);
        }

        /// <summary>車上找她聊（按 E 的那一下；測試直接呼叫）。不能聊時回傳 false 和原因。</summary>
        public bool TryStartTrainChat(out string why)
        {
            why = Phase != CommutePhase.Riding ? "不在搭乘中" : null;
            if (why != null) return false;
            _trainChatAimed = false;
            // 第八批 W4-B（nights）：末班車睡過頭（E5）的那一天，走到她旁邊是她問能不能靠一下
            if (TryStartNightOnTrain(out why)) return true;
            return _root.Events.TryStartTrainChat(out why);
        }

        /// <summary>準心正對著車上的她、可以找她聊（畫面上有「[E] 找她聊天」）。</summary>
        public bool TrainChatPromptVisible => _trainChatAimed;

        /// <summary>進入隔天（總結畫面按 E；測試直接呼叫）。</summary>
        public void ContinueToNextDay()
        {
            if (Phase != CommutePhase.DaySummary) return;
            EndingOnScreen = Ending.None;
            Summary = string.Empty;
            EnterChooseDeparture();
        }

        // ---- 給測試和除錯面板 ----

        /// <summary>推進時間 minutes 分鐘（測試用，不等真實時間）：月台上會讓電車進站，搭乘時會一站一站到站。</summary>
        public void AdvanceMinutes(int minutes)
        {
            for (int i = 0; i < minutes; i++)
            {
                if (Phase == CommutePhase.OriginPlatform && !TrainArrived)
                {
                    if (UpdateDailyPlatform() || TryPlatformEvent() || Busy()) return;
                    CommuteMinute++;
                    SetClock();
                    if (CommuteMinute >= DepartureMinuteNow) TrainArrives();
                }
                else if (Phase == CommutePhase.Riding)
                {
                    // 第八批 W4-B（nights）：末班車睡過頭（E5）答應之後，時間由那個事件推
                    if (NightsHoldsRide()) return;
                    if (Busy()) return;
                    if (AtStation)
                    {
                        if (Station == Plan.HomeStation) return;
                        Depart();
                    }
                    TrySegmentEvent();
                    if (_root.State.ActiveEvent != null) return;
                    CommuteMinute++;
                    SetClock();
                    if (CommuteMinute >= ArrivalMinuteNow(Station + 1)) ArriveAt(Station + 1);
                }
                else return;
            }
        }

        /// <summary>
        /// 除錯面板 Shift+F9：選班次的時候，把日期跳到期限那一天（看結局用；已經過了期限、已經有結局、或不是在選班次時什麼都不做）。
        /// 只改日期：關係、戒心都不動，那一天照樣要玩完，結局照真的規則算。
        /// </summary>
        public bool DebugJumpToDeadline()
        {
            GameState state = _root.State;
            int deadline = state.Route.Settings.DeadlineDay;
            if (Phase != CommutePhase.ChooseDeparture || state.Route.HasEnded || state.Clock.Day >= deadline)
            {
                Say("現在不能跳到期限那一天（要在選班次的時候，而且還沒到期限、還沒有結局）");
                return false;
            }
            state.Clock.Set(deadline, NextDayStartMinute);
            EnterChooseDeparture();
            return true;
        }

        /// <summary>除錯面板 F9：沒開始就開始；否則跳到下一步（不經過出入口，但事件、對話進行中照樣不能換地點）。</summary>
        public void SkipPhase()
        {
            switch (Phase)
            {
                case CommutePhase.Off: Begin(); break;
                case CommutePhase.ChooseDeparture: StartDay(_timetable.Departures[0].id); break;
                case CommutePhase.OriginPlatform:
                    if (!TrainArrived) AdvanceMinutes(PlatformLeadMinutes + 1);
                    else Board();
                    break;
                case CommutePhase.Riding:
                    if (AtStation && Station == Plan.HomeStation) Alight();
                    else AdvanceMinutes(24 * 60);
                    break;
                case CommutePhase.HomePlatform: OnExitStation(); break;
                case CommutePhase.Cafe:
                    // 還沒約會就先開始約會的事件（不用真的走過去坐下）；約會結束（或她不在）之後才離開
                    if (!_dateTried && HeroineIsHere() && !Busy()) StartDate();
                    else OnLeaveCafe();
                    break;
                case CommutePhase.Farewell: break; // 道別的事件自己會開始、結束之後自己會往下走
                case CommutePhase.Street: OnGoHome(); break;
                case CommutePhase.Elevator: OnFloorPressed(); break;
                case CommutePhase.Room: Sleep(); break; // 她還在時不能睡：來你家的事件自己會開始，結束後她回家
                case CommutePhase.DaySummary: ContinueToNextDay(); break;
                // 第八批第三波：星期六的選單在畫面上（用選項選）；打工中按 F9 是收工，收工之後是離開；逛百貨按 F9 是離開
                case CommutePhase.Saturday: break;
                case CommutePhase.Shift:
                    if (ShiftRunning) EndShift();
                    else OnLeaveShift();
                    break;
                case CommutePhase.Shopping: OnLeaveShopping(); break;
            }
        }

        /// <summary>
        /// 車上她坐不坐（2026-12-06：比較空的電車上她會坐著，你可以選擇坐她旁邊）：加班、末班車坐著，準時下班的尖峰站著。
        /// 位子用存檔種子＋那天決定（同一天每次都一樣），只挑左右兩邊都還有座位的位子，所以兩邊都可以坐她旁邊；
        /// 乘客之後才排，會在她周圍留空（PassengerCrowd）。
        /// </summary>
        SeatSpot HeroineSeatFor(LocationRoot location)
        {
            if (Today < 0 || location == null || location.Definition == null) return null;
            // 她已經坐在這個地點的某個位子上（例如切換桌面／VR 之後重新放她、來你家時她坐在沙發上）：維持原來的位子，不換位子
            CharacterActor heroine = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            SeatSpot current = heroine != null && heroine.Body != null ? heroine.Body.Seat : null;
            if (current != null && current.transform.IsChildOf(location.transform)) return current;
            // 約會的地點（約會地點表）：她坐在約會的那個位子（咖啡廳是約會那一桌靠牆的位子，M5 第四批；公園、水族館是約會長椅的那一格）
            DateSpot spot = DateSpots.Find(location.Definition.id);
            if (spot != null)
            {
                // 新的去處（第八批第三波）沒有約會的座位：她站在 heroine_start（和你一起到的）
                if (string.IsNullOrEmpty(spot.HeroineSeatName)) return null;
                foreach (SeatSpot dateSeat in location.GetComponentsInChildren<SeatSpot>())
                    if (dateSeat.name == spot.HeroineSeatName) return dateSeat;
                return null;
            }
            if (Plan == null || location.Definition.id != CarId) return null;
            if (DensityFor(Plan.Period) == PassengerDensity.Crowded) return null;
            SeatSpot[] seats = location.GetComponentsInChildren<SeatSpot>();
            var candidates = new List<SeatSpot>();
            foreach (SeatSpot seat in seats)
                if (!seat.IsOccupied && NeighbourSeats(seat, seats) >= 2) candidates.Add(seat);
            if (candidates.Count == 0) return null;
            var rng = DeterministicRandom.For(_root.State.Seed, Plan.Day, "heroine_seat");
            return candidates[rng.NextInt(0, candidates.Count)];
        }

        /// <summary>同一排、緊鄰的座位有幾個（左右各算一個）。</summary>
        static int NeighbourSeats(SeatSpot seat, SeatSpot[] all)
        {
            int count = 0;
            foreach (SeatSpot other in all)
            {
                if (other == seat || Vector3.Dot(other.FacingDirection, seat.FacingDirection) < 0.9f) continue;
                Vector3 d = other.SeatCenter - seat.SeatCenter;
                d.y = 0f;
                if (d.magnitude > 0.3f && d.magnitude < 0.65f && Mathf.Abs(Vector3.Dot(d.normalized, seat.FacingDirection)) < 0.3f) count++;
            }
            return count;
        }

        /// <summary>
        /// 她在不在這個地點：只在她今天搭的那一班出現（出發的月台、車廂）。下車之後預設各自回家；
        /// 她今天答應一起走（同行）時，照同行的目的地一路在場：住家站月台 → 咖啡廳 → 路口；答應來你家時是公寓門口 → 電梯 → 你的住處。
        /// 同行的目的地本身她一定在（不管流程走到哪一步），所以你的內容層可以用自己的同意請求（設好 companionDestination）
        /// 把她帶到自己的地點。Private 地點另外還要同行的目的地就是那裡才進得去（LocationSwitcher.HeroineMayEnterPrivate，R17）。
        /// </summary>
        bool HeroineAllowedIn(LocationRoot location)
        {
            if (location == null || location.Definition == null) return false;
            // 星期六（第八批第三波）：沒有班次；她只在那一天的約（同行）帶她去的地方，而且沒有在躲你、沒有離開這條線
            if (Plan == null)
            {
                if (_saturday == null || !_root.State.Route.CanShareTrain(CharacterIds.Heroine)) return false;
            }
            else if (!HeroineOnTrain) return false;
            string id = location.Definition.id;
            // 第八批 W4-B（nights）：受困的電梯、機廠的車廂
            if (NightsHeroineAllowed(id, out bool night)) return night;
            if (Phase == CommutePhase.OriginPlatform) return id == PlatformId;
            if (Phase == CommutePhase.Riding) return id == CarId;
            CompanionPlan plan = CompanionToday();
            if (plan == null) return false;
            // 同行的目的地：她一定在（咖啡廳、你的住處；你的內容層自己的地點也一樣——只要她答應的請求有設那個目的地）
            if (id == plan.DestinationId) return true;
            // 去目的地路上經過的公共地點
            switch (Phase)
            {
                case CommutePhase.HomePlatform: return id == PlatformId;
                case CommutePhase.Farewell: return id == StreetId;
                case CommutePhase.Street: return id == StreetId && plan.DestinationId == RoomId;
                case CommutePhase.Elevator: return id == ElevatorId && plan.DestinationId == RoomId;
                default: return false;
            }
        }

        /// <summary>她在這個地點站哪一個出生點（同一個地點有好幾個時）；回傳 null 就用第一個。</summary>
        string HeroineSpawnFor(LocationRoot location)
        {
            switch (Phase)
            {
                case CommutePhase.HomePlatform: return HeroineAlightSpawnId;
                case CommutePhase.Farewell: return HomeStreetSpec.HeroineJunctionSpawnId;
                // 第八批 W4-A（日常）：一起撐傘走到路口的那一天，她在路口
                case CommutePhase.Street: return UmbrellaWalkPending ? HomeStreetSpec.HeroineJunctionSpawnId : HomeStreetSpec.HeroineEntranceSpawnId;
                default: return null;
            }
        }

        void SetClock()
        {
            (int day, int minute) = Plan.ToClock(CommuteMinute);
            if (day > _root.State.Clock.Day || (day == _root.State.Clock.Day && minute >= _root.State.Clock.MinuteOfDay))
                _root.State.Clock.Set(day, minute);
        }

        void Say(string text, float seconds = HintSeconds)
        {
            LastMessage = text;
            if (_root != null && _root.Dialogue != null && _root.Dialogue.View != null) _root.Dialogue.View.ShowHint(text, seconds);
        }

        // ---- 街上「回家」的提示 ----

        /// <summary>
        /// 街上：看玩家往哪走，必要時再提示一次（<see cref="StreetGuide"/>）。事件、對話進行中或換地點時不算時間、不提示。
        /// 目標是「回家」出入口前的出生點（apartment_entrance，公寓大樓的自動門前）。
        /// </summary>
        void UpdateStreetGuide()
        {
            if (Busy()) return;
            Vector3? player = PlayerPosition();
            if (player == null) return;
            if (_streetGuidePending)
            {
                _streetGuidePending = false;
                LocationSpawnPoint entrance = _root.Location != null ? _root.Location.FindSpawn(HomeStreetSpec.ApartmentEntranceSpawnId) : null;
                _streetGuide = entrance != null ? new StreetGuide(entrance.Position, player.Value) : null;
            }
            if (_streetGuide == null) return;
            switch (_streetGuide.Tick(Time.deltaTime, player.Value))
            {
                case StreetGuide.Reminder.StillFar:
                    Say(StreetHintStillFar, StreetHintSeconds);
                    break;
                case StreetGuide.Reminder.WrongWay:
                    Say(StreetHintWrongWay, StreetHintSeconds);
                    break;
            }
        }

        /// <summary>玩家站的位置：VR 用頭盔的位置（房間尺度移動時身體的原點不會跟著走），桌面用攝影機。</summary>
        Vector3? PlayerPosition()
        {
            IPlayerRig rig = _root != null ? _root.Rig : null;
            if (rig == null || (rig is UnityEngine.Object unityObject && unityObject == null)) return null; // 切換桌面／VR 時舊的玩家可能已經刪掉
            if (rig.Camera != null) return rig.Camera.transform.position;
            return rig.Body != null ? rig.Body.position : (Vector3?)null;
        }

        /// <summary>
        /// 街上「回家」的提示什麼時候再說一次（只看位置和時間，測試可以直接餵資料；距離只看水平方向）：
        /// <list type="bullet">
        /// <item>走到玄關前（<see cref="ArrivedMeters"/> 以內：已經站在門前的步道上）之後就不再提示。只是從路上經過門口不算，
        /// 走過頭到路的盡頭還會再提示。</item>
        /// <item>往反方向走：離玄關比走過最近的時候遠了 <see cref="AwayMeters"/>，提示「往車站的反方向」，之後從那裡重新算。</item>
        /// <item>一直沒有走近：上次提示之後過了 <see cref="RepeatSeconds"/>，而且最近 <see cref="StallSeconds"/> 都沒有更接近玄關，再提示一次。
        /// 一直往大樓走的人（再慢也一樣）不會被打擾。</item>
        /// <item>兩次提示至少隔 <see cref="MinGapSeconds"/>（進入街道時的那一次也算）。</item>
        /// </list>
        /// </summary>
        public sealed class StreetGuide
        {
            public const float ArrivedMeters = 2f;
            public const float AwayMeters = 6f;
            public const float RepeatSeconds = 40f;
            public const float StallSeconds = 12f;
            public const float MinGapSeconds = 10f;
            /// <summary>比走過最近的距離再近這麼多才算有進展（原地轉身、晃一下不算）。</summary>
            const float ProgressMeters = 0.5f;

            public enum Reminder
            {
                None,
                /// <summary>一陣子都沒有走近。</summary>
                StillFar,
                /// <summary>越走越遠。</summary>
                WrongWay,
            }

            readonly Vector3 _goal;
            float _best;
            float _sinceHint;
            float _sinceProgress;

            /// <summary>走到玄關附近了（之後不再提示）。</summary>
            public bool Arrived { get; private set; }

            /// <summary>goal 是玄關前的位置，player 是開始時玩家的位置（進入街道時剛說過一次提示）。</summary>
            public StreetGuide(Vector3 goal, Vector3 player)
            {
                _goal = goal;
                _best = Distance(player);
                Arrived = _best <= ArrivedMeters;
            }

            /// <summary>過了 deltaSeconds 秒、玩家在 player：這一次要不要提示、提示哪一種。</summary>
            public Reminder Tick(float deltaSeconds, Vector3 player)
            {
                if (Arrived) return Reminder.None;
                _sinceHint += deltaSeconds;
                _sinceProgress += deltaSeconds;
                float d = Distance(player);
                if (d <= ArrivedMeters)
                {
                    Arrived = true;
                    return Reminder.None;
                }
                if (d < _best - ProgressMeters)
                {
                    _best = d;
                    _sinceProgress = 0f;
                }
                if (_sinceHint < MinGapSeconds) return Reminder.None;
                if (d > _best + AwayMeters)
                {
                    _best = d;
                    _sinceHint = 0f;
                    _sinceProgress = 0f;
                    return Reminder.WrongWay;
                }
                if (_sinceHint >= RepeatSeconds && _sinceProgress >= StallSeconds)
                {
                    _sinceHint = 0f;
                    return Reminder.StillFar;
                }
                return Reminder.None;
            }

            float Distance(Vector3 p) => new Vector2(p.x - _goal.x, p.z - _goal.z).magnitude;
        }

        public static PassengerDensity DensityFor(DeparturePeriod period)
        {
            switch (period)
            {
                case DeparturePeriod.OnTime: return PassengerDensity.Crowded;
                case DeparturePeriod.Overtime: return PassengerDensity.Some;
                default: return PassengerDensity.Few;
            }
        }

        /// <summary>咖啡廳的客人人數：傍晚和加班的時段「有空位」，末班車之後「人很少」。</summary>
        public static PassengerDensity CafeDensityFor(DeparturePeriod period)
        {
            return period == DeparturePeriod.LastTrain ? PassengerDensity.Few : PassengerDensity.Some;
        }

        public static string PeriodName(DeparturePeriod period)
        {
            switch (period)
            {
                case DeparturePeriod.OnTime: return "準時下班";
                case DeparturePeriod.Overtime: return "加班";
                default: return "末班車";
            }
        }

        public static string StageName(RelationshipStage stage)
        {
            switch (stage)
            {
                case RelationshipStage.Recognized: return "認得臉";
                case RelationshipStage.Acquaintance: return "點頭之交";
                case RelationshipStage.Chatting: return "聊得來";
                case RelationshipStage.Friends: return "朋友";
                case RelationshipStage.Dating: return "曖昧";
                default: return "戀人";
            }
        }

        public static string PhaseName(CommutePhase phase)
        {
            switch (phase)
            {
                case CommutePhase.ChooseDeparture: return "選班次";
                case CommutePhase.OriginPlatform: return "公司站月台";
                case CommutePhase.Riding: return "搭乘中";
                case CommutePhase.HomePlatform: return "住家站月台";
                case CommutePhase.Cafe: return "約會的地點";
                case CommutePhase.Farewell: return "送她到路口";
                case CommutePhase.Street: return "回家的路上";
                case CommutePhase.Elevator: return "公寓電梯";
                case CommutePhase.Room: return "他的住處";
                case CommutePhase.DaySummary: return "當天總結";
                case CommutePhase.Saturday: return "星期六（在家）";
                case CommutePhase.Shift: return "咖啡廳打工";
                case CommutePhase.Shopping: return "百貨的禮品樓層";
                default: return "沒有開始";
            }
        }

        static string WeekdayName(Weekday weekday)
        {
            switch (weekday)
            {
                case Weekday.Monday: return "一";
                case Weekday.Tuesday: return "二";
                case Weekday.Wednesday: return "三";
                case Weekday.Thursday: return "四";
                case Weekday.Friday: return "五";
                case Weekday.Saturday: return "六";
                default: return "日";
            }
        }

        void OnGUI()
        {
            if ((_trainChatAimed || _dozeAimed) && Phase == CommutePhase.Riding)
            {
                Vector2 s = UiScale.Apply();
                var prompt = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
                prompt.normal.textColor = Color.white;
                // 第八批 W4-A（日常）：她睡著的時候不能找她聊天（R8），提示寫「她睡著了」
                GUI.Label(new Rect(s.x / 2f - 300f, s.y / 2f + 20f, 600f, 30f), _dozeAimed ? DailyTexts.DozePrompt : "[E] 找她聊天", prompt);
            }
            if (Phase != CommutePhase.DaySummary || string.IsNullOrEmpty(Summary)) return;
            Vector2 screen = UiScale.Apply();
            var style = new GUIStyle(GUI.skin.box)
            {
                fontSize = 18,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                padding = new RectOffset(20, 20, 16, 16),
            };
            float w = Mathf.Min(screen.x * 0.6f, 900f);
            if (EndingOnScreen != Ending.None)
            {
                style.fontSize = 20;
                string text = EndingText(EndingOnScreen) + "\n\n（按 E 繼續）";
                float eh = Mathf.Max(300f, style.CalcHeight(new GUIContent(text), w));
                GUI.Box(new Rect((screen.x - w) / 2f, (screen.y - eh) / 2f, w, eh), text, style);
                return;
            }
            float h = Mathf.Max(260f, style.CalcHeight(new GUIContent(Summary + "\n\n（按 E 進入隔天）"), w));
            GUI.Box(new Rect((screen.x - w) / 2f, (screen.y - h) / 2f, w, h), Summary + "\n\n（按 E 進入隔天）", style);
        }

        /// <summary>結局畫面的文字（標題、內文、之後能不能繼續玩）。測試也用這個檢查。</summary>
        public string EndingText(Ending ending)
        {
            if (ending == Ending.None) return string.Empty;
            RelationshipStage stage = _root != null ? _root.State.Route.EndingStage : RelationshipStage.Recognized;
            return EndingTexts.Title(ending) + "\n\n" + EndingTexts.Body(ending, stage) + "\n\n" + EndingTexts.Afterword(ending);
        }

        void OnDestroy()
        {
            _choosing?.Cancel();
            if (_root != null && _root.Locations != null) _root.Locations.Entered -= OnEntered;
            if (_root != null && _root.Router != null) _root.Router.IntentHandled -= OnIntentHandled;
            UnhookShift();
            ClearExits();
            if (Current == this) Current = null;
        }
    }
}
