using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 日常的小事（第八批 W4-A daily；BRIEF 第 1–6 點）：讓沒有約會的那四十幾天，每天不一樣。規則在 Core 的 <see cref="DailyLife"/>、數字在 <see cref="StoryRules"/>。
    /// <list type="bullet">
    /// <item><b>觀察</b>：她每天在月台或車上做一件小事（盯著海報、看窗外、捧著熱可可、搓手、數站、看鑰匙、看書）。你看著她一會兒（準心對著她
    /// <see cref="StoryRules.observeSeconds"/> 秒，在 1–8 公尺外；太近不算，R13）→ 一句旁白、知道那件事（筆記本多一行）。不用按鍵、不打斷移動。
    /// 一天一次、看到了就結束：她注意到你在看，看回來、點個頭（熟了之後說一句），然後收起手上的東西。</item>
    /// <item><b>請她喝一罐</b>：公司站月台的自動販賣機（按鈕面板「自動販賣機」）。她在月台時按下去，先問她要不要（她可以婉拒）、選一罐、付錢、拿給她。一天一次。</item>
    /// <item><b>三個小事件</b>：她在車上睡著了（累、坐著的日子；R8）、她今天很糟（壓力大的日子，在月台上）、列車誤點（每兩週一次左右，晚五分鐘）。</item>
    /// <item><b>她晚上的訊息</b>：照今天發生的小事傳一則（沒有特別的事的晚上偶爾也傳）；手機的訊息頁可以回，隔天她會接一句（Daily_Followup）。</item>
    /// <item><b>下雨和共傘</b>（每兩週一兩天）：雨從電車上開始下；住家站的車門打開時，你有傘、她沒有（或反過來）→ 要不要一起撐 → 同行走到路口。</item>
    /// <item><b>她在看的書</b>：車上的小事之一（觀察到之後，才問得出「你在看什麼書？」）。</item>
    /// <item>第一次玩的人：她在車上、可以找她聊的時候，上車後提示一次怎麼找她聊天（聊過一次之後就不再提）。</item>
    /// </list>
    /// <b>沒有「她的事」的資料時這裡什麼都不做</b>（現有的測試都是這樣跑的）。有資料、但自動事件關著時（測試只看流程時），會照種子發生的那些（她在做的小事、
    /// 雨、誤點、睡著、今天很糟、平常的晚上的訊息）也不做——測試要看的時候用 <see cref="DailyForce"/> 指定。玩家自己按的（販賣機、回訊息）有資料就可以。
    /// 兩個檢查：全部只有對話和外觀，沒有接觸（R13；遞東西是白名單）；其他人只是背景，沒有任何「被看到」的判斷（R15）。
    /// </summary>
    public sealed partial class CommuteLoop
    {
        /// <summary>請她喝一罐的同意請求（Content/ConsentRequests/OfferDrink.asset）。</summary>
        public const string OfferDrinkRequestId = "offer_drink";
        /// <summary>要不要一起撐傘的同意請求（Content/ConsentRequests/ShareUmbrella.asset；同行到街上的路口為止）。</summary>
        public const string ShareUmbrellaRequestId = "share_umbrella";

        /// <summary>測試、除錯用：下一次 <see cref="StartDay"/> 的日常照這個來（沒有給的那一項照種子）。設了就算自動事件關著也會發生。</summary>
        public sealed class DailyForcing
        {
            /// <summary>她今天在做的小事（facts 的 id，例如 counts_stations）；null 照種子、空字串＝今天沒有。</summary>
            public string Habit;
            public bool? Rain;
            public bool? Delay;
            public bool? SheHasUmbrella;
            public bool? Doze;
            public bool? BadDay;
            public bool? PlainNight;
            /// <summary>她今天的心情（測試用：一天開始時就決定，和遊戲裡一樣在她出現在月台之前）。</summary>
            public Mood? Mood;
        }

        /// <summary>今天的日常：一天開始時照種子決定的那些，和今天實際發生了什麼（當天總結、她晚上的訊息照這個）。</summary>
        public sealed class DailyDay
        {
            public int Day;
            /// <summary>照種子發生的那些（她在做的小事、雨、誤點、睡著、今天很糟、平常的晚上的訊息）今天會不會有：有她的事的資料、自動事件開著（或測試指定了）。</summary>
            public bool Active;
            public HabitInfo Habit;
            public bool Rainy;
            public int DelayMinutes;
            public bool SheHasUmbrella;
            public bool DozeRoll;
            public bool BadDayRoll;
            public bool? PlainNight;

            // ---- 今天發生了什麼 ----
            public bool Observed;
            /// <summary>她今天在做的那件小事開始過了沒（結束了就是結束了，不會再開始）。</summary>
            public bool HabitStarted;
            /// <summary>你看著她的時候，她注意到了（看回來、點頭或說一句）。</summary>
            public bool Noticed;
            /// <summary>這次觀察知道的那件事（本來就知道的是空字串）。</summary>
            public string ObservedFact = string.Empty;
            public string Drink = string.Empty;
            public bool Dozing;
            public bool DozeDone;
            public bool WokeHer;
            public bool BadDayStarted;
            public string BadDayChoice = string.Empty;
            public bool DelayAnnounced;
            public bool DelayChatDone;
            public bool DelayChatted;
            public bool UmbrellaTried;
            public bool UmbrellaWalk;
            public bool UmbrellaWalkStarted;
            public bool UmbrellaWalkDone;
            public bool RainOnTrain;
            public bool ChatHintShown;
            public bool FollowupHeard;
            /// <summary>今天發生的小事（給人看的一句話；當天總結、五天的表用）。</summary>
            public readonly List<string> Notes = new List<string>();
        }

        /// <summary>測試、除錯用（見 <see cref="DailyForcing"/>）。</summary>
        public DailyForcing DailyForce { get; set; }
        /// <summary>今天的日常（通勤日才有；星期六、還沒開始時是 null）。</summary>
        public DailyDay Daily { get; private set; }
        /// <summary>她今天在做的那件小事（場景裡的樣子）；沒有是 null。</summary>
        public DailyHabitView HabitView => _habitView;
        /// <summary>現在這個地點的雨；沒有是 null。</summary>
        public DailyRain Rain => _rain;
        /// <summary>她手上那一罐你請的飲料（場景裡的）；沒有是 null。</summary>
        public GameObject DrinkProp => _drinkProp;
        /// <summary>月台上現在貼著的海報（場景裡的）。</summary>
        public IReadOnlyList<GameObject> Posters => _posters;
        /// <summary>她現在是不是在車上睡著了（R8：這時候不能找她聊天、不會有別的事件、同意閘門關閉）。</summary>
        public bool HeroineDozing => Daily != null && Daily.Dozing;
        /// <summary>準心正對著睡著的她（畫面上提示「她睡著了」）。</summary>
        public bool DozePromptVisible => _dozeAimed;

        DailyHabitView _habitView;
        DailyRain _rain;
        GameObject _drinkProp;
        PressButton _vending;
        readonly List<GameObject> _posters = new List<GameObject>();
        float _watchSeconds;
        float _noticeAt = -1f;
        float _habitEndAt = -1f;
        bool _dozeAimed;

        /// <summary>今天誤點了幾分鐘（電車照這個晚進站、晚到每一站）。</summary>
        int DelayNow => Plan != null && Daily != null && Daily.Active ? Daily.DelayMinutes : 0;
        /// <summary>今天電車真的進站的時間（誤點的話晚 <see cref="DelayNow"/> 分鐘）。</summary>
        int DepartureMinuteNow => Plan.Departure.departureMinute + DelayNow;
        /// <summary>今天電車真的到第 station 站的時間。</summary>
        int ArrivalMinuteNow(int station) => Plan.ArrivalMinute(station) + DelayNow;

        RelationshipStage HerStage => _root.State.Relationships.StageOf(CharacterIds.Heroine);
        Mood HerMood => _root.State.Relationships.Get(CharacterIds.Heroine).mood;

        // =====================================================================
        // 一天開始、結束
        // =====================================================================

        /// <summary>選班次的畫面（新的一天還沒開始）：昨天的日常收掉。</summary>
        void ClearDaily()
        {
            EndHabitView();
            ClearDrinkProp();
            Daily = null;
            _watchSeconds = 0f;
            _noticeAt = -1f;
            _habitEndAt = -1f;
            _dozeAimed = false;
        }

        /// <summary>選了一班車（<see cref="StartDay"/>，她今天的心情已經決定）：照種子決定今天的日常。</summary>
        void ResetDaily(int day)
        {
            ClearDaily();
            StoryState story = _root.State.Story;
            DailyForcing f = DailyForce;
            if (f != null && f.Mood.HasValue && story.RequirementsActive) _root.State.Relationships.SetMood(CharacterIds.Heroine, f.Mood.Value);
            var d = new DailyDay { Day = day };
            d.Active = story.RequirementsActive && (AutoEventsEnabled || f != null);
            if (d.Active)
            {
                int seed = _root.State.Seed;
                StoryRules rules = story.Rules;
                RelationshipStage stage = HerStage;
                if (f != null && f.Habit != null) d.Habit = f.Habit.Length > 0 ? DailyLife.Habit(f.Habit) : null;
                else d.Habit = stage >= RelationshipStage.Acquaintance ? DailyLife.HabitToday(seed, day, story, stage) : null;
                d.Rainy = f?.Rain ?? DailyLife.IsRainy(seed, day, rules);
                bool delay = f?.Delay ?? DailyLife.DelayMinutes(seed, day, rules) > 0;
                d.DelayMinutes = delay ? Math.Max(0, rules.delayMinutes) : 0;
                d.SheHasUmbrella = f?.SheHasUmbrella ?? DailyLife.SheHasUmbrella(seed, day);
                d.DozeRoll = f?.Doze ?? DailyLife.Dozes(seed, day, rules);
                d.BadDayRoll = f?.BadDay ?? DailyLife.BadDayShows(seed, day, rules);
                d.PlainNight = f?.PlainNight;
            }
            Daily = d;
        }

        // =====================================================================
        // 進入地點
        // =====================================================================

        /// <summary>進入地點之後（OnEntered 的最後）：海報、她在做的小事、販賣機、雨、找她聊天的提示。</summary>
        void DailyOnEntered(LocationRoot location)
        {
            _habitView = null; // 舊的跟著舊地點刪掉了
            _rain = null;
            _posters.Clear();
            _vending = null;
            _watchSeconds = 0f;
            _dozeAimed = false;
            DailyDay d = Daily;
            if (location == null) return;
            if (Phase != CommutePhase.OriginPlatform && Phase != CommutePhase.Riding && Phase != CommutePhase.HomePlatform) ClearDrinkProp();
            if (d == null) return;
            switch (Phase)
            {
                case CommutePhase.OriginPlatform:
                    HookVending(location);
                    if (!d.Active) return;
                    PlacePosters(location, d.Day);
                    if (BadDayToday()) PlaceHerAwayForBadDay();
                    else StartHabitView(location, DailyPlace.Platform);
                    if (d.DelayMinutes > 0) d.Notes.Add($"列車誤點：晚 {d.DelayMinutes} 分鐘");
                    break;
                case CommutePhase.Riding:
                    if (!d.Active) return;
                    if (!d.Dozing) StartHabitView(location, DailyPlace.Train);
                    if (d.Rainy && d.RainOnTrain) _rain = DailyRain.Create(location, DailyRain.Where.Train);
                    ShowTrainChatHint();
                    break;
                case CommutePhase.HomePlatform:
                    if (!d.Active || !d.Rainy) return;
                    _rain = DailyRain.Create(location, DailyRain.Where.Platform);
                    Say(DailyTexts.RainHomePlatform + LastMessage);
                    break;
                case CommutePhase.Street:
                    if (!d.Active || !d.Rainy) return;
                    Camera cam = PlayerCamera();
                    _rain = DailyRain.Create(location, DailyRain.Where.Street, cam != null ? cam.transform : null);
                    break;
            }
        }

        /// <summary>她今天在做的小事（在這個地方做的話）：她在場、今天還沒看到、手上沒有你請的飲料（拿東西的那幾種）。</summary>
        void StartHabitView(LocationRoot location, DailyPlace place)
        {
            DailyDay d = Daily;
            if (d == null || d.Habit == null || d.Habit.Place != place || d.Observed || !HeroineOnTrain) return;
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her == null) return;
            if (_drinkProp != null && HoldsSomething(d.Habit.Pose)) return;
            _habitView = DailyHabitView.Begin(location, d.Habit, her);
            if (_habitView != null) d.HabitStarted = true;
        }

        /// <summary>她的模型晚一點才載入好（開機的第一天）：她在場了才開始那件小事（每一幀試一次；開始過一次就不再試——結束了就是結束了）。</summary>
        void RetryHabitView(DailyPlace place)
        {
            DailyDay d = Daily;
            if (_habitView != null || d == null || d.HabitStarted || d.Observed || d.Habit == null || d.Habit.Place != place || _root.Locations.IsTransitioning) return;
            if (place == DailyPlace.Train && d.Dozing) return;
            if (place == DailyPlace.Platform && (d.BadDayStarted || BadDayToday())) return;
            StartHabitView(_root.Location, place);
        }

        static bool HoldsSomething(HabitPose pose) => pose == HabitPose.HoldCan || pose == HabitPose.Keys || pose == HabitPose.Book || pose == HabitPose.RubHands;

        void EndHabitView()
        {
            if (_habitView != null)
            {
                _habitView.End();
                Destroy(_habitView.gameObject);
            }
            _habitView = null;
        }

        /// <summary>月台的海報（公司站；樓梯井外牆上）：水母特展、那部電影、冬裝的廣告，照日曆貼著的那幾張。</summary>
        void PlacePosters(LocationRoot location, int day)
        {
            StoryCatalog catalog = _root.State.Story.Catalog;
            foreach (string poster in DailyLife.PostersOn(day, catalog))
            {
                Vector3 center = location.transform.TransformPoint(DailySpec.PosterCenter(DailyHabitView.PosterIndex(poster)));
                _posters.Add(DailyProps.Poster(location.transform, poster, center, location.transform.TransformDirection(DailySpec.PosterNormal)));
            }
        }

        // =====================================================================
        // 每一幀
        // =====================================================================

        /// <summary>公司站的月台（<see cref="TryPlatformEvent"/> 之前）：她今天很糟、誤點、觀察。開始了事件時回傳 true（時間停住）。</summary>
        bool UpdateDailyPlatform()
        {
            DailyDay d = Daily;
            if (d == null || !d.Active || Plan == null) return false;
            UpdateHabitTimers();
            if (Busy()) return false;
            // 她今天很糟：月台巧遇這一天不再另外發生（同一個月台的那一段，就是這一段；她一出現在月台就開始，比月台巧遇的骰子早一步）
            if (!d.BadDayStarted && !TrainArrived && BadDayToday() && HeroineIsHere())
            {
                d.BadDayStarted = true;
                _platformEventTried = true;
                PlaceHerAwayForBadDay();
                d.Notes.Add("她今天很糟：站在比平常遠的地方，沒有看手機");
                if (StartDailyEvent(DailyBadDayEvent.Definition, typeof(DailyBadDayEvent))) return true;
            }
            // 誤點：到月台一分鐘之後廣播；原本該進站的時間到了，她在的話聊幾句，不在的話一句旁白
            if (d.DelayMinutes > 0 && !TrainArrived)
            {
                if (!d.DelayAnnounced && CommuteMinute >= Plan.Departure.departureMinute - PlatformLeadMinutes + 1)
                {
                    d.DelayAnnounced = true;
                    if (AudioService.Current != null) AudioService.Current.Play(Sounds.CarArrival);
                    Say(DailyTexts.DelayAnnounce, StreetHintSeconds);
                }
                if (d.DelayAnnounced && !d.DelayChatDone && CommuteMinute >= Plan.Departure.departureMinute)
                {
                    d.DelayChatDone = true;
                    if (HeroineOnTrain && HeroineIsHere())
                    {
                        if (StartDailyEvent(DailyDelayEvent.Definition, typeof(DailyDelayEvent))) return true;
                    }
                    else Say(DailyTexts.DelayAlone);
                }
            }
            RetryHabitView(DailyPlace.Platform);
            UpdateObservation();
            return false;
        }

        /// <summary>搭乘中（<see cref="UpdateRide"/> 之前）：到住家站時叫醒她、下雨的共傘；雨絲照車速斜；觀察。開始了事件時回傳 true。</summary>
        bool UpdateDailyRide()
        {
            DailyDay d = Daily;
            UpdateDozePrompt();
            if (d == null || !d.Active || Plan == null) return false;
            UpdateHabitTimers();
            if (_rain != null) _rain.SetTrainMotion(AtStation ? 0f : (_scenery != null ? _scenery.speed : _sceneryCruise));
            if (Busy()) return false;
            if (AtStation && Station == Plan.HomeStation)
            {
                if (d.Dozing && !d.DozeDone)
                {
                    d.DozeDone = true;
                    if (StartDailyEvent(DailyDozeEvent.Definition, typeof(DailyDozeEvent))) return true;
                    SheWokeUp(); // 事件開始不了：她自己醒來（沒有懲罰）
                }
                if (!d.UmbrellaTried && UmbrellaToday())
                {
                    d.UmbrellaTried = true;
                    if (StartDailyEvent(DailyUmbrellaEvent.Definition, typeof(DailyUmbrellaEvent))) return true;
                }
            }
            RetryHabitView(DailyPlace.Train);
            UpdateObservation();
            return false;
        }

        /// <summary>街上：她答應一起撐傘的那一天，到了路口跑雨天的那一段，然後她回家、你從路口走回去。進行中回傳 true（這一幀不做別的事）。</summary>
        bool UpdateDailyStreet()
        {
            DailyDay d = Daily;
            if (d == null || !d.UmbrellaWalk || d.UmbrellaWalkDone) return false;
            if (Busy() || _sheIsLeaving) return true;
            if (!d.UmbrellaWalkStarted)
            {
                d.UmbrellaWalkStarted = true;
                if (HeroineIsHere() && StartDailyEvent(DailyUmbrellaWalkEvent.Definition, typeof(DailyUmbrellaWalkEvent))) return true;
            }
            d.UmbrellaWalkDone = true;
            SheGoesHome(() =>
            {
                Phase = CommutePhase.Street;
                if (_root.Location != null) BeginStreet(_root.Location, withHer: false);
            });
            return true;
        }

        /// <summary>她答應一起撐傘、出站之後要走到路口（街上她站在路口，不在公寓門口）。</summary>
        bool UmbrellaWalkPending => Daily != null && Daily.UmbrellaWalk && !Daily.UmbrellaWalkDone;

        /// <summary>出站時：她答應一起撐傘（同行到街上）→ 兩個人走到路口（淡出淡入）。不是的話回傳 false，照原本的流程。</summary>
        bool TryUmbrellaExit()
        {
            CompanionPlan plan = CompanionToday();
            if (plan == null || plan.RequestId != ShareUmbrellaRequestId || plan.DestinationId != StreetId || Daily == null) return false;
            Daily.UmbrellaWalk = true;
            Go(CommutePhase.Street, StreetId, HomeStreetSpec.JunctionSpawnId);
            return true;
        }

        // =====================================================================
        // 觀察
        // =====================================================================

        void UpdateObservation()
        {
            DailyDay d = Daily;
            if (d == null || !d.Active || d.Observed || d.Dozing || _habitView == null || _habitView.Ended || Busy() || GamePause.BlocksGameplayInput)
            {
                _watchSeconds = 0f;
                return;
            }
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            Camera cam = PlayerCamera();
            if (her == null || cam == null) return;
            if (!IsWatching(cam.transform, HeadOf(her)))
            {
                // 移開一下子不會全部重來（準心晃一下很正常），但會慢慢退回去
                _watchSeconds = Mathf.Max(0f, _watchSeconds - Time.deltaTime);
                return;
            }
            _watchSeconds += Time.deltaTime;
            if (_watchSeconds >= (float)_root.State.Story.Rules.observeSeconds) Observe(her);
        }

        /// <summary>這個鏡頭現在是不是在看她（畫面中心離她的頭 <see cref="DailySpec.ObserveAngleDegrees"/> 度以內、水平距離在 1–8 公尺）。太近不算（R13）。</summary>
        public static bool IsWatching(Transform viewer, Vector3 head)
        {
            if (viewer == null) return false;
            Vector3 to = head - viewer.position;
            float flat = new Vector2(to.x, to.z).magnitude;
            if (flat < DailySpec.ObserveMinDistance || flat > DailySpec.ObserveMaxDistance) return false;
            return Vector3.Angle(viewer.forward, to) <= DailySpec.ObserveAngleDegrees;
        }

        /// <summary>她的頭的位置（有模型時是頭骨，膠囊時是根物件往上 <see cref="DailySpec.PlaceholderHeadHeight"/>）。</summary>
        public static Vector3 HeadOf(CharacterActor her) =>
            her.Gaze != null ? her.Gaze.HeadPosition : her.transform.position + Vector3.up * DailySpec.PlaceholderHeadHeight;

        /// <summary>看了她一會兒，注意到她在做的那件小事：一句旁白、知道那件事（一天一次）。過一下子她注意到你在看，看回來、點個頭（熟了之後說一句）。</summary>
        void Observe(CharacterActor her)
        {
            DailyDay d = Daily;
            d.Observed = true;
            _watchSeconds = 0f;
            string factId = _habitView.Habit.FactId;
            LearnResult learned = _root.State.Story.Learn(factId, Today, LearnWays.Observe);
            d.ObservedFact = learned.IsNew ? factId : string.Empty;
            string line = learned.IsNew ? DailyTexts.HabitLine(factId) + "（筆記本多了一行。）" : DailyTexts.HabitAgainLine(factId);
            d.Notes.Add((learned.IsNew ? "注意到：" : "又看到：") + DailyTexts.HabitLine(factId));
            Say(line, StreetHintSeconds);
            _noticeAt = Time.time + DailySpec.NoticeLineDelay;
            _habitEndAt = Time.time + DailySpec.HabitEndDelay;
        }

        void UpdateHabitTimers()
        {
            if (_noticeAt > 0f && Time.time >= _noticeAt && !Busy())
            {
                _noticeAt = -1f;
                CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
                if (her != null && !HeroineDozing)
                {
                    if (_habitView != null) _habitView.Noticed();
                    if (Daily != null) Daily.Noticed = true;
                    if (her.Gaze != null)
                    {
                        her.Gaze.IgnoreViewer = false;
                        her.Gaze.LookAtViewer(2.5f);
                    }
                    Say(DailyTexts.NoticedYou(HerStage, DailyLife.Variant(_root.State.Seed, Today, "notice", 3)));
                }
            }
            if (_habitEndAt > 0f && Time.time >= _habitEndAt)
            {
                _habitEndAt = -1f;
                EndHabitView();
            }
        }

        // =====================================================================
        // 請她喝一罐
        // =====================================================================

        void HookVending(LocationRoot location)
        {
            if (!_root.State.Story.RequirementsActive) return;
            foreach (PressButton b in location.GetComponentsInChildren<PressButton>())
            {
                if (b.InteractableName != PlatformFurniture.VendingButtonName) continue;
                _vending = b;
                b.Pressed += OnVendingPressed;
                return;
            }
        }

        void OnVendingPressed()
        {
            if (Phase != CommutePhase.OriginPlatform || Plan == null) return;
            TryOfferDrink(out _);
        }

        /// <summary>今天請她喝的那一罐（id）；還沒請是空字串。</summary>
        public string DrinkToday => Daily != null ? Daily.Drink : string.Empty;

        /// <summary>現在不能請她喝一罐的原因（畫面上那一句）；可以時是 null。</summary>
        public string WhyNotOfferDrink()
        {
            StoryState story = _root.State.Story;
            if (!story.RequirementsActive || Plan == null || Phase != CommutePhase.OriginPlatform || Busy()) return DailyTexts.VendingBusy;
            if (DrinkToday.Length > 0 || AskedToday(OfferDrinkRequestId, Today)) return DailyTexts.VendingDoneToday;
            if (!HeroineOnTrain || !HeroineIsHere()) return DailyTexts.VendingNotHere;
            if (HerStage < RelationshipStage.Acquaintance) return DailyTexts.VendingNotYet;
            if (_habitView != null && !_habitView.Ended && _habitView.Habit.Pose == HabitPose.HoldCan) return DailyTexts.VendingSheHasOne;
            if (!story.CanAfford(story.Rules.drinkPrice)) return DailyTexts.VendingCannotAfford(story.Rules.drinkPrice, story.Money);
            return null;
        }

        /// <summary>按了販賣機（測試直接呼叫）：可以的話開始「請她喝一罐」的那一段；不行時畫面上說一句原因、回傳 false。</summary>
        public bool TryOfferDrink(out string why)
        {
            why = WhyNotOfferDrink();
            if (why != null)
            {
                Say(why);
                return false;
            }
            if (StartDailyEvent(DailyDrinkEvent.Definition, typeof(DailyDrinkEvent))) return true;
            why = DailyTexts.VendingBusy;
            Say(why);
            return false;
        }

        /// <summary>
        /// 買一罐拿給她（對話指令 <c>&lt;&lt;buy_drink "cocoa"&gt;&gt;</c>）：只在這個事件裡她答應了 offer_drink 之後（R4）；付錢、販賣機掉罐子的聲音、她手上多一罐。
        /// 一天一罐。不能買時回傳 false（記一個警告）。
        /// </summary>
        public bool BuyDrink(DialogueBridge bridge, string drinkId)
        {
            if (bridge == null) return false;
            if (!DailyDrinks.Is(drinkId))
            {
                Debug.LogWarning($"buy_drink：不認得的飲料「{drinkId}」");
                return false;
            }
            if (AcceptedIn(bridge.Session.InstanceId, OfferDrinkRequestId) == null)
            {
                Debug.LogWarning("buy_drink：這個事件裡她沒有答應（R4），不能買給她");
                return false;
            }
            if (DrinkToday.Length > 0) return false;
            StoryState story = bridge.Session.Story;
            if (!story.TrySpend(bridge.Session.Day, story.Rules.drinkPrice, "請她喝了一罐" + DailyTexts.DrinkName(drinkId)))
            {
                Debug.LogWarning($"buy_drink：錢不夠（{story.Money} 圓）");
                return false;
            }
            if (Daily != null)
            {
                Daily.Drink = drinkId;
                Daily.Notes.Add("請她喝了一罐" + DailyTexts.DrinkName(drinkId));
            }
            PlayDailyClip("DailySounds/can_drop", _vending != null ? _vending.transform.position : (Vector3?)null, 0.5f);
            GiveDrinkProp(drinkId);
            return true;
        }

        /// <summary>她手上多了一罐（你請的）：拿著東西的那幾種小事先停下來（兩隻手只有兩隻）。</summary>
        void GiveDrinkProp(string drinkId)
        {
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her == null) return;
            if (_habitView != null && HoldsSomething(_habitView.Habit.Pose)) EndHabitView();
            ClearDrinkProp();
            _drinkProp = DailyProps.Can(her.transform, drinkId);
            CharacterHold.On(her).Hold(_drinkProp.transform, twoHands: true);
        }

        void ClearDrinkProp()
        {
            if (_drinkProp == null) return;
            CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            CharacterHold hold = her != null ? her.GetComponent<CharacterHold>() : null;
            if (hold != null && hold.Prop == _drinkProp.transform) hold.Release();
            Destroy(_drinkProp);
            _drinkProp = null;
        }

        // =====================================================================
        // 她睡著了（R8）
        // =====================================================================

        /// <summary>發車（Depart）的時候：雨從第幾站開始下；離開出發的那一站時，她累、坐著的日子可能睡著。</summary>
        void DailyOnDepart()
        {
            DailyDay d = Daily;
            if (d == null || !d.Active || Plan == null) return;
            if (d.Rainy && !d.RainOnTrain && Station >= Plan.OriginStation + DailySpec.RainStartsAfterStations)
            {
                d.RainOnTrain = true;
                d.Notes.Add("下雨了（從電車上開始下）");
                if (Phase == CommutePhase.Riding && _root.Location != null) _rain = DailyRain.Create(_root.Location, DailyRain.Where.Train);
                Say(DailyTexts.RainOnTrain);
            }
            if (Station != Plan.OriginStation || d.Dozing || d.DozeDone || !DozeToday()) return;
            StartDozing();
        }

        /// <summary>她今天會不會在車上睡著：照種子、她累、坐著、和你同一班、點頭之交以上。</summary>
        bool DozeToday()
        {
            DailyDay d = Daily;
            if (d == null || !d.Active || !d.DozeRoll || !HeroineOnTrain || HerMood != Mood.Tired || HerStage < RelationshipStage.Acquaintance) return false;
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her == null) return false;
            // 有模型時看她真的坐著；膠囊不會坐：照她今天該不該坐（不是尖峰，CommuteLoop.HeroineSeatFor）
            return her.Body != null ? her.Body.IsSeated : DensityFor(Plan.Period) != Passengers.PassengerDensity.Crowded;
        }

        void StartDozing()
        {
            DailyDay d = Daily;
            d.Dozing = true;
            d.Notes.Add("她在車上睡著了");
            EndHabitView();
            ClearDrinkProp();
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her != null)
            {
                if (her.Gaze != null)
                {
                    her.Gaze.IgnoreViewer = true;
                    her.Gaze.FocusPoint = her.transform.position + her.transform.forward * 0.5f + Vector3.up * 0.6f;
                }
                if (her.Blink != null) her.Blink.HoldClosed = true;
                if (her.Face != null) her.Face.SetExpression(FaceExpression.Relaxed);
            }
            Say(DailyTexts.DozeStarts, StreetHintSeconds);
        }

        /// <summary>她醒來了（叫醒她、或她自己在關門前驚醒；對話的 <c>&lt;&lt;event she_wakes&gt;&gt;</c>）：視線、眼睛、表情還原。</summary>
        public void SheWokeUp()
        {
            DailyDay d = Daily;
            if (d == null || !d.Dozing) return;
            d.Dozing = false;
            _dozeAimed = false;
            CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            if (her == null) return;
            if (her.Gaze != null)
            {
                her.Gaze.IgnoreViewer = false;
                her.Gaze.FocusPoint = null;
            }
            if (her.Blink != null) her.Blink.HoldClosed = false;
            if (her.Face != null) her.Face.SetExpression(FaceExpression.Neutral);
        }

        /// <summary>準心對著睡著的她：提示「她睡著了」（不能找她聊天）。</summary>
        void UpdateDozePrompt()
        {
            _dozeAimed = false;
            if (!HeroineDozing || Busy()) return;
            Player.DesktopInput desktop = _root.Desktop;
            if (desktop == null || !desktop.IsCursorLocked || desktop.InDialogue) return;
            _dozeAimed = desktop.Aimed is ICharacterTarget target && target.CharacterId == CharacterIds.Heroine;
        }

        // =====================================================================
        // 她今天很糟、下雨
        // =====================================================================

        /// <summary>她今天很糟會不會表現在月台上：照種子、她壓力大、和你同一班、點頭之交以上。</summary>
        bool BadDayToday()
        {
            DailyDay d = Daily;
            return d != null && d.Active && d.BadDayRoll && !d.BadDayStarted && HeroineOnTrain && HerMood == Mood.Stressed && HerStage >= RelationshipStage.Acquaintance;
        }

        /// <summary>她站得比平常遠一點：沿著月台往遠離樓梯口的方向退開（還在月台的可走範圍裡）。</summary>
        void PlaceHerAwayForBadDay()
        {
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            LocationRoot location = _root.Location;
            if (her == null || location == null || location.Definition == null || location.Definition.id != PlatformId) return;
            Vector3 local = StationPlatformSpec.HeroineWaitPosition + new Vector3(0f, 0f, -DailySpec.BadDayStepAway);
            her.transform.position = location.transform.TransformPoint(local);
        }

        /// <summary>今天到住家站時有沒有下雨的那一段：雨天、她和你同一班、在車上、聊得來以上、今天沒有別的同行（約會）、她沒有睡著。</summary>
        bool UmbrellaToday()
        {
            DailyDay d = Daily;
            return d != null && d.Active && d.Rainy && !d.DozeDone && HeroineOnTrain && HeroineIsHere() && HerStage >= RelationshipStage.Chatting
                && CompanionToday() == null;
        }

        // =====================================================================
        // 找她聊天的提示、對話指令接過來的地方
        // =====================================================================

        /// <summary>第一次玩的人不知道車上可以找她說話：她在車上、可以聊的時候，上車後提示一次（每天一次；聊過一次之後就不再提）。</summary>
        void ShowTrainChatHint()
        {
            DailyDay d = Daily;
            if (d == null || !d.Active || d.ChatHintShown || d.Dozing) return;
            foreach (EventFireRecord r in _root.State.Events.History)
                if (r.eventId == TrainChat.EventId) return;
            if (TrainChat.WhyNotNow(_root.Events) != null) return;
            d.ChatHintShown = true;
            Say(DailyTexts.TrainChatHint, StreetHintSeconds);
        }

        /// <summary>
        /// 小事件的加分（對話指令 <c>&lt;&lt;daily_bonus "wake"&gt;&gt;</c>）：數字照 StoryRules.DailyBonusFor、照每天的上限裁掉（Core 的 DailyBonus）。
        /// 順便記下今天發生了什麼（她晚上的訊息照這個）。
        /// </summary>
        public int DailyBonusFromDialogue(DialogueBridge bridge, string kind)
        {
            if (bridge == null) return 0;
            StoryState story = bridge.Session.Story;
            (int familiarity, int trust) = story.Rules.DailyBonusFor(kind);
            DailyDay d = Daily;
            if (d != null)
            {
                switch (kind)
                {
                    case "wake": d.WokeHer = true; d.Notes.Add("輕聲叫醒了她"); break;
                    case "quiet": d.BadDayChoice = "quiet"; d.Notes.Add("安靜地陪她等車"); break;
                    case "delay": d.DelayChatted = true; d.Notes.Add("誤點的五分鐘，和她聊了幾句"); break;
                    case "umbrella": d.Notes.Add("和她共撐一把傘走到路口"); break;
                }
            }
            if (familiarity == 0 && trust == 0)
            {
                Debug.LogWarning($"daily_bonus：不認得的種類「{kind}」");
                return 0;
            }
            return story.DailyBonus(bridge.Session.Day, familiarity, trust, kind);
        }

        /// <summary>她今天很糟的時候你選了什麼（對話指令 <c>&lt;&lt;bad_day_choice "talk"&gt;&gt;</c>；她晚上的訊息照這個）。</summary>
        public void BadDayChoice(string choice)
        {
            if (Daily == null || string.IsNullOrEmpty(choice)) return;
            Daily.BadDayChoice = choice;
            Daily.Notes.Add(choice == "talk" ? "陪她聊了點別的" : choice == "asked" ? "問她怎麼了" : choice);
        }

        bool StartDailyEvent(EventDefinition definition, Type script)
        {
            Func<EventRunner, string> whyNot = definition.requiresCharacterPresent ? DialogueEvent.HeroineMustBePresent : (Func<EventRunner, string>)null;
            if (_root.Events.TryStartScripted(definition, script, whyNot, out string why)) return true;
            Debug.Log($"日常的小事件 {definition.id} 沒有開始：{why}");
            return false;
        }

        /// <summary>播一個日常的音效（Resources 裡的檔；沒有檔、聲音服務靜音時不出聲）：音量照「音效」群組。</summary>
        static void PlayDailyClip(string resource, Vector3? at, float volume)
        {
            AudioService service = AudioService.Current;
            if (service == null || service.Muted) return;
            var clip = Resources.Load<AudioClip>(resource);
            if (clip == null) return;
            float v = volume * service.GroupVolume(SoundGroup.Effects);
            if (at.HasValue) AudioSource.PlayClipAtPoint(clip, at.Value, v);
            else if (Camera.main != null) AudioSource.PlayClipAtPoint(clip, Camera.main.transform.position, v);
        }

        // =====================================================================
        // 她晚上的訊息、當天總結
        // =====================================================================

        /// <summary>今天沒有特別的事件訊息時，照今天的日常傳一則（朋友以上；通勤日）。沒有的話回傳 (null, null)。</summary>
        (string text, string kind) DailyNightMessage(int day)
        {
            DailyDay d = Daily;
            if (d == null || !d.Active || Plan == null) return (null, null);
            string kind = null;
            if (d.UmbrellaWalkDone) kind = d.SheHasUmbrella ? DailyTexts.NightKinds.UmbrellaHers : DailyTexts.NightKinds.UmbrellaYours;
            else if (d.WokeHer) kind = DailyTexts.NightKinds.Woke;
            else if (d.BadDayChoice == "quiet") kind = DailyTexts.NightKinds.BadDayQuiet;
            else if (d.BadDayChoice == "talk") kind = DailyTexts.NightKinds.BadDayTalk;
            else if (d.BadDayChoice == "asked") kind = DailyTexts.NightKinds.BadDayAsked;
            else if (d.Drink.Length > 0) kind = d.Drink == DailyDrinks.Cocoa ? DailyTexts.NightKinds.DrinkCocoa : DailyTexts.NightKinds.DrinkOther;
            else if (d.DelayChatted) kind = DailyTexts.NightKinds.Delay;
            else if (d.PlainNight ?? DailyLife.PlainNightMessage(_root.State.Seed, day, _root.State.Story.Rules)) kind = DailyTexts.NightKinds.Plain;
            if (kind == null) return (null, null);
            return (DailyTexts.NightMessage(kind, day, HerStage), kind);
        }

        /// <summary>當天總結的那幾行：今天的日常（觀察到的、請她喝的、小事件、雨、誤點）。沒有的話什麼都不寫。</summary>
        void AppendDailySummary(StringBuilder sb)
        {
            DailyDay d = Daily;
            if (d == null || d.Notes.Count == 0) return;
            sb.AppendLine("今天：" + string.Join("；", d.Notes));
        }
    }
}
