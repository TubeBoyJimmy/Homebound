using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 約會的活動點、百貨的櫃位（第八批第三波，flow；BRIEF 第 2、4 點）。
    /// <list type="bullet">
    /// <item>到了去處、她也在（同行）：地點裡每個活動點（venues.json 有這件事的）放一個標記（<see cref="ActivityMarker"/>）。舊的五個去處：
    /// 坐下開始的那一件照舊（不放標記），第二件（公園的散步、水族館的水母廳）走標記；咖啡廳「你沖給她」照舊由一日店長接。</item>
    /// <item>對準標記按 E：淡出 → 兩個人就位（活動點的兩個位置和朝向；有座位名稱的就坐下）→ 淡入 → Core 的 DoActivity（活動的錢照 venues.json，
    /// 不夠就不能選、說差多少）→ 這件事的對話、話題的一輪、要不要拿出準備的禮物（<see cref="FlowActivityEvent"/>）。</item>
    /// <item>一次約會最多做兩件事（StoryRules.maxActivitiesPerDate）；第三個標記提示「今天差不多了」。沒有約會座位的新去處，做完第一件事之後才可以離開。</item>
    /// <item>百貨的三個櫃位（gift_corner、book_corner、sweets_counter）：一個人逛時按 E 是看看賣什麼（買不起的變灰並寫差多少；關係還不到的不列）；
    /// 和她一起逛時第一次按是一起逛那個櫃位（活動），之後再按是買東西。</item>
    /// <item>拍照的幫手用：<see cref="CurrentActivitySpot"/>（活動進行中在哪個活動點），約會進行中 State.Story.CurrentDate 不是空的。</item>
    /// </list>
    /// 兩個檢查：只有對話和就位（各站各的位置、各坐各的座位；就位時你離她至少 <see cref="FlowSpec.ActivityMinApart"/> 公尺，不會被放進她的個人空間，R13）；
    /// 背景人物只是背景（R15）；公共地點只有聊天（R17）。沒有「她的事」的資料時不放任何標記。
    /// </summary>
    public sealed partial class CommuteLoop
    {
        ActivityMarkerSet _markerSet;
        ActivitySpot _pendingSpot;
        string _pendingActivity = string.Empty;
        ActivitySpot _activitySpot;
        bool _activityEventStarted;

        /// <summary>電玩場所拍貼機的活動 id，和「照片印出來了」那一段的節點（Dialogue/Story/Activities.yarn）。</summary>
        public const string PhotoBoothActivity = "photo_booth";
        public const string PhotoBoothPrintNode = "Act_arcade_photo_booth_print";

        /// <summary>拍貼機分三步：聊到倒數（Chat）→ 真的拍一張（Shooting，拍照模式自己淡出淡入）→ 照片印出來的那一段（Print）。</summary>
        enum BoothStage { None, Chat, Shooting, Print }
        BoothStage _boothStage;
        bool _boothShotDone;
        CancellationTokenSource _counterChoosing;

        /// <summary>活動進行中（就位的淡出開始到那件事的對話結束）在哪個活動點；沒有是 null。拍照的幫手用。</summary>
        public ActivitySpot CurrentActivitySpot => _activitySpot != null ? _activitySpot : _pendingSpot;

        /// <summary>活動進行中做的是哪一件事（活動 id）；沒有是空字串。</summary>
        public string CurrentActivityId => CurrentActivitySpot != null ? CurrentActivitySpot.ActivityId : string.Empty;

        /// <summary>這個地點的活動標記（沒有就是空的）。測試、除錯看。</summary>
        public IReadOnlyList<ActivityMarker> ActivityMarkers => _markerSet != null ? _markerSet.Markers : (IReadOnlyList<ActivityMarker>)Array.Empty<ActivityMarker>();

        /// <summary>離開去處時：沒收尾的活動點狀態清掉（拍照的幫手看到的「現在在哪個活動點」也跟著清掉）。</summary>
        /// <summary>剛才坐著做的那件事的活動點（你站起來之後，人不在它旁邊就帶回它的站位；見 <see cref="UpdateReturnFromSeat"/>）。</summary>
        ActivitySpot _seatedSpot;

        void LeaveActivities()
        {
            _seatedSpot = null;
            _pendingSpot = null;
            _pendingActivity = string.Empty;
            _activitySpot = null;
            _activityEventStarted = false;
            _boothStage = BoothStage.None;
            _boothShotDone = false;
        }

        void ResetActivityState()
        {
            _counterChoosing?.Cancel();
            _markerSet = null;
            _seatedSpot = null;
            _pendingSpot = null;
            _pendingActivity = string.Empty;
            _activitySpot = null;
            _activityEventStarted = false;
            _boothStage = BoothStage.None;
            _boothShotDone = false;
        }

        /// <summary>
        /// 進入約會的去處（她在場）或一個人逛百貨時：放活動點的標記。約會：venues.json 裡這個去處有的事（舊去處坐下的那一件、一日店長的那一件除外）；
        /// 一個人：只有百貨的櫃位。沒有資料時什麼都不放。新的去處蓋出來卻一個活動點都沒有時，記下來（之後不再列出），這一次可以直接離開。
        /// </summary>
        void CreateMarkers(LocationRoot location)
        {
            ResetActivityState();
            StoryState story = _root.State.Story;
            if (location == null || !story.Catalog.HasStoryLayer) return;
            string venueId = location.Id;
            VenueInfo venue = story.Catalog.Venue(venueId);
            bool date = Phase == CommutePhase.Cafe && story.CurrentDate != null && story.CurrentDate.VenueId == venueId;
            string main = StoryHooks.MainActivity(venueId);
            int usable = 0;
            foreach (ActivitySpot spot in ActivitySpot.All(location.transform))
            {
                if (spot == null || spot.PlayerStand == null || spot.HeroineStand == null) continue;
                string id = spot.ActivityId;
                if (id == main || id == StoryHooks.BaristaActivity) continue;
                bool counter = venueId == ShopCounters.DepartmentStore && ShopCounters.IsCounter(id);
                bool activity = date && venue != null && venue.Activity(id) != null;
                if (!counter && !activity) continue;
                if (_markerSet == null) _markerSet = ActivityMarkerSet.Create(location.transform);
                ActivityMarker marker = _markerSet.Add(spot, string.Empty);
                marker.IsShopCounter = counter;
                marker.Pressed += OnMarkerPressed;
                if (activity) usable++;
            }
            DateSpot dateSpot = DateSpots.Find(venueId);
            if (date && dateSpot != null && !dateSpot.HasSitDownEvent && usable == 0)
            {
                DateSpots.MarkWithoutSpots(venueId);
                _dateTried = true;
                Say("這裡還沒有可以一起做的事（地點裡沒有活動點）。可以回到入口，對準出口按 E 離開。", StreetHintSeconds);
            }
            RefreshMarkers();
        }

        /// <summary>每個標記的提示和亮暗：可以做的（名稱和花費）、做過的、今天差不多了、櫃位（看看賣什麼）。</summary>
        void RefreshMarkers()
        {
            if (_markerSet == null) return;
            StoryState story = _root.State.Story;
            DateSession date = story.CurrentDate;
            bool withHer = Phase == CommutePhase.Cafe && date != null && HeroineIsHere();
            VenueInfo venue = date != null ? story.Catalog.Venue(date.VenueId) : null;
            int max = story.Rules.maxActivitiesPerDate;
            foreach (ActivityMarker marker in _markerSet.Markers)
            {
                if (marker == null) continue;
                ActivityInfo activity = venue != null ? venue.Activity(marker.ActivityId) : null;
                string name = activity != null && activity.Name.Length > 0 ? activity.Name : marker.Spot.DisplayName;
                string counterName = ShopCounters.CounterName(marker.ActivityId, marker.Spot.DisplayName);
                bool canDoActivity = withHer && activity != null && !date.Did(marker.ActivityId) && date.Activities.Count < max;
                if (marker.IsShopCounter && !canDoActivity)
                {
                    marker.SetLabel(FlowTexts.CounterLabel(counterName));
                    marker.SetDim(false, _markerSet.Bright, _markerSet.Dimmed);
                }
                else if (!withHer || activity == null)
                {
                    marker.SetLabel(name);
                    marker.SetDim(true, _markerSet.Bright, _markerSet.Dimmed);
                }
                else if (date.Did(marker.ActivityId))
                {
                    marker.SetLabel(FlowTexts.ActivityDoneLabel(name));
                    marker.SetDim(true, _markerSet.Bright, _markerSet.Dimmed);
                }
                else if (date.Activities.Count >= max)
                {
                    marker.SetLabel(FlowTexts.ActivityEnoughLabel(name));
                    marker.SetDim(true, _markerSet.Bright, _markerSet.Dimmed);
                }
                else
                {
                    marker.SetLabel(FlowTexts.ActivityLabel(name, activity.Cost));
                    marker.SetDim(false, _markerSet.Bright, _markerSet.Dimmed);
                }
            }
        }

        /// <summary>坐下的那一件做完、還可以再一起做一件事時，離開的提示後面加的那一句（沒有就是空字串）。</summary>
        string NextActivityNote()
        {
            if (_markerSet == null) return string.Empty;
            StoryState story = _root.State.Story;
            DateSession date = story.CurrentDate;
            if (date == null || date.Activities.Count >= story.Rules.maxActivitiesPerDate || !HeroineIsHere()) return string.Empty;
            VenueInfo venue = story.Catalog.Venue(date.VenueId);
            foreach (ActivityMarker marker in _markerSet.Markers)
            {
                if (marker == null || marker.IsShopCounter) continue;
                ActivityInfo activity = venue != null ? venue.Activity(marker.ActivityId) : null;
                if (activity == null || date.Did(marker.ActivityId)) continue;
                return FlowTexts.ActivityStillOpen(activity.Name.Length > 0 ? activity.Name : marker.Spot.DisplayName);
            }
            return string.Empty;
        }

        /// <summary>按了活動點的標記（經過意圖路由器的按壓）。</summary>
        void OnMarkerPressed(ActivityMarker marker)
        {
            if (marker == null || Busy() || _pendingSpot != null || _activitySpot != null) return;
            StoryState story = _root.State.Story;
            DateSession date = story.CurrentDate;
            bool withHer = Phase == CommutePhase.Cafe && date != null && HeroineIsHere();
            if (!withHer)
            {
                if (marker.IsShopCounter) OpenCounter(marker);
                else Say(FlowTexts.ActivityNeedsHer);
                return;
            }
            string id = marker.ActivityId;
            ActivityInfo activity = story.Catalog.Venue(date.VenueId)?.Activity(id);
            string name = activity != null && activity.Name.Length > 0 ? activity.Name : marker.Spot.DisplayName;
            int max = story.Rules.maxActivitiesPerDate;
            if (activity == null || date.Did(id) || date.Activities.Count >= max)
            {
                if (marker.IsShopCounter) OpenCounter(marker);
                else if (activity != null && date.Did(id)) Say(FlowTexts.AlreadyDid(name));
                else Say(FlowTexts.EnoughForToday(max), StreetHintSeconds);
                return;
            }
            if (!story.CanAfford(activity.Cost))
            {
                Say(FlowTexts.ActivityCannotAfford(name, activity.Cost, activity.Cost - story.Money));
                return;
            }
            BeginActivity(marker.Spot);
        }

        /// <summary>開始一件事：淡出時兩個人就位，淡入之後（<see cref="UpdateActivity"/>）付錢、開始那件事的對話。</summary>
        void BeginActivity(ActivitySpot spot)
        {
            _pendingSpot = spot;
            _pendingActivity = spot.ActivityId;
            if (!_root.Locations.TryBlink(() => PlaceForActivity(spot), out _)) PlaceForActivity(spot);
        }

        /// <summary>
        /// 新的去處沒有坐下的事件：開始第一個還沒做、付得起的活動點（除錯的 F9、機器人玩家「每個選單選第一個」）。都不行時讓你可以離開。
        /// </summary>
        void StartFirstActivity()
        {
            if (Busy() || _pendingSpot != null || _activitySpot != null) return;
            StoryState story = _root.State.Story;
            DateSession date = story.CurrentDate;
            if (date != null && HeroineIsHere() && date.Activities.Count < story.Rules.maxActivitiesPerDate)
            {
                VenueInfo venue = story.Catalog.Venue(date.VenueId);
                foreach (ActivityMarker marker in ActivityMarkers)
                {
                    ActivityInfo activity = venue != null ? venue.Activity(marker.ActivityId) : null;
                    if (activity == null || date.Did(activity.Id) || !story.CanAfford(activity.Cost)) continue;
                    BeginActivity(marker.Spot);
                    return;
                }
            }
            _dateTried = true;
        }

        /// <summary>每一幀（約會的去處、百貨）：淡入之後開始那件事；那件事的對話結束之後收尾（標記、提示、可以離開了）。</summary>
        void UpdateActivity()
        {
            UpdateReturnFromSeat();
            if (_boothStage == BoothStage.Shooting)
            {
                // 拍貼機：等那一張拍完、存好，再接「照片印出來了」的那一段。
                // 拍到一半被打斷（暫停、離開）時拍照模式不會通知（它把自己的流程整個停掉）：拍照模式回到平常了，也算結束。
                Photo.PhotoMode shooting = Photo.PhotoMode.Current;
                bool stillShooting = shooting != null && shooting.State != Photo.PhotoMode.ModeState.Idle;
                if ((!_boothShotDone && stillShooting) || Busy()) return;
                _boothShotDone = false;
                _boothStage = BoothStage.Print;
                StartBoothPrint();
                return;
            }
            if (_pendingSpot != null)
            {
                if (Busy()) return;
                ActivitySpot spot = _pendingSpot;
                string id = _pendingActivity;
                _pendingSpot = null;
                _pendingActivity = string.Empty;
                StartActivityEvent(spot, id);
                return;
            }
            if (_activitySpot == null || !_activityEventStarted || _root.State.ActiveEvent != null || Busy()) return;
            if (_boothStage == BoothStage.Chat)
            {
                // 拍貼機的第一段說完（倒數）：真的拍一張，歸進這次約會的照片回憶。那件事還沒結束（_activitySpot 留著）。
                _activityEventStarted = false;
                _boothShotDone = false;
                Photo.PhotoMode photo = Photo.PhotoMode.Current;
                // 合照（collect2）：倒數之前她要先答應一起進去拍。她說今天不要（<<booth_skip>>）、或沒有答應：這一次不拍、不印，
                // 那件事照樣算做過，話題和禮物照常接在後面（第二段只跑後面那兩樣）
                bool skip = Photo.PhotoMode.BoothSkipRequested || photo == null || !photo.TogetherGrantedHere();
                Photo.PhotoMode.BoothSkipRequested = false;
                if (skip)
                {
                    _boothStage = BoothStage.Print;
                    StartBoothPrint(printed: false);
                    return;
                }
                _boothStage = BoothStage.Shooting;
                string why = string.Empty;
                if (photo == null || !photo.TryTakeDuoBoothPhoto(null, ok => _boothShotDone = true, out why))
                {
                    // 拍不了（例如 VR、沒有拍照模式）：不拍，照樣接第二段
                    if (!string.IsNullOrEmpty(why)) Debug.Log("拍貼機這一次沒有真的拍照：" + why);
                    _boothShotDone = true;
                }
                return;
            }
            _boothStage = BoothStage.None;
            _activitySpot = null;
            _activityEventStarted = false;
            AfterActivity();
        }

        /// <summary>
        /// 拍貼機的第二段：「照片印出來了」。開不起來（例如她不在了）就照常收尾。話題和禮物接在這一段後面。
        /// printed 是 false（她說今天不要，沒有拍）：不跑「印出來了」的那一段，只接話題和禮物。
        /// </summary>
        void StartBoothPrint(bool printed = true)
        {
            FlowActivityEvent.PendingNode = printed ? PhotoBoothPrintNode : string.Empty;
            FlowActivityEvent.PendingActivity = PhotoBoothActivity;
            FlowActivityEvent.SkipExtras = false;
            if (HeroineIsHere() && _activitySpot != null
                && _root.Events.TryStartScripted(FlowActivityEvent.Definition, typeof(FlowActivityEvent), DialogueEvent.HeroineMustBePresent, out _))
            {
                _activityEventStarted = true;
                return;
            }
            FlowActivityEvent.PendingNode = string.Empty;
            FlowActivityEvent.PendingActivity = string.Empty;
            _boothStage = BoothStage.None;
            _activitySpot = null;
            _activityEventStarted = false;
            AfterActivity();
        }

        bool HasDialogueNode(string node)
        {
            DialogueHost dialogue = _root.Dialogue;
            return dialogue != null && dialogue.Project != null && System.Array.IndexOf(dialogue.Project.NodeNames, node) >= 0;
        }

        void StartActivityEvent(ActivitySpot spot, string activityId)
        {
            StoryState story = _root.State.Story;
            DateSession date = story.CurrentDate;
            if (date == null || !HeroineIsHere()) return;
            ActivityInfo activity = story.Catalog.Venue(date.VenueId)?.Activity(activityId);
            if (!story.DoActivity(activityId))
            {
                int cost = activity != null ? activity.Cost : 0;
                Say(FlowTexts.ActivityCannotAfford(activity != null ? activity.Name : activityId, cost, cost - story.Money));
                return;
            }
            FlowActivityEvent.PendingNode = activity != null ? activity.Node : string.Empty;
            FlowActivityEvent.PendingActivity = activityId;
            // 拍貼機分兩段（有第二段的節點時）：第一段只聊到倒數，話題和禮物放到第二段後面
            _boothStage = activityId == PhotoBoothActivity && HasDialogueNode(PhotoBoothPrintNode) ? BoothStage.Chat : BoothStage.None;
            // 合照（collect2）：大頭貼兩個人都入鏡，男主角的模型趁聊天的時候先在背景載
            if (_boothStage == BoothStage.Chat)
            {
                Photo.PhotoMode.BoothSkipRequested = false;
                Protagonist.ProtagonistBody.Current?.Preload();
            }
            FlowActivityEvent.SkipExtras = _boothStage == BoothStage.Chat;
            _activitySpot = spot;
            if (_root.Events.TryStartScripted(FlowActivityEvent.Definition, typeof(FlowActivityEvent), DialogueEvent.HeroineMustBePresent, out string why))
            {
                _activityEventStarted = true;
                // 沒有約會座位的去處：一起做了一件事，就可以離開（事件進行中本來就不能換地點）
                if (!CurrentDateSpot().HasSitDownEvent) _dateTried = true;
                return;
            }
            _activitySpot = null;
            _boothStage = BoothStage.None;
            FlowActivityEvent.SkipExtras = false;
            Debug.LogWarning("活動點的對話沒有開始：" + why);
            AfterActivity();
        }

        /// <summary>
        /// 一件事做完：標記更新；新的去處做完第一件事就可以離開。舊的去處還沒坐下的話（例如公園先散步），她回到約會的座位等你。
        /// </summary>
        void AfterActivity()
        {
            StoryState story = _root.State.Story;
            DateSpot spot = CurrentDateSpot();
            if (!spot.HasSitDownEvent) _dateTried = true;
            if (spot.HasSitDownEvent && !_dateTried)
            {
                // 坐下的那一件還沒做：她回到約會的座位（淡出淡入），提示照原本的「她在等你」
                if (!_root.Locations.TryBlink(() => _root.Locations.RefreshHeroine(), out _)) _root.Locations.RefreshHeroine();
                RefreshMarkers();
                Say(spot.WaitHint, StreetHintSeconds);
                return;
            }
            RefreshMarkers();
            int done = story.CurrentDate != null ? story.CurrentDate.Activities.Count : 0;
            Say(done >= story.Rules.maxActivitiesPerDate ? FlowTexts.ActivityAfterLast : FlowTexts.ActivityAfterFirst, StreetHintSeconds);
        }

        /// <summary>
        /// 兩個人就位（畫面是黑的時候）：你站到（或坐到）活動點上你的位置、面向它要看的東西；她站到（或坐到）她的位置。
        /// 你離她太近時沿著兩個人的連線往外移（R13：不會把你放進她的個人空間）。她沒有模型（膠囊）時不會坐，站在她的位置。
        /// </summary>
        void PlaceForActivity(ActivitySpot spot)
        {
            if (spot == null) return;
            InteractionRouter router = _root.Router;
            if (router.IsSeated) router.Submit(Intent.Stand());
            LocationRoot location = _root.Location;
            SeatSpot playerSeat = FindSeat(location, spot.PlayerSeatName);
            Vector3 herPosition = spot.HeroineStand.position;
            _seatedSpot = null;
            if (playerSeat != null && !playerSeat.IsOccupied)
            {
                _root.Rig.PlaceAt(playerSeat.StandPosition, Quaternion.LookRotation(playerSeat.FacingDirection, Vector3.up));
                router.Submit(Intent.Sit(playerSeat));
                _seatedSpot = spot;
            }
            else _root.Rig.PlaceAt(SafePlayerPosition(spot.PlayerStand.position, herPosition), spot.PlayerStand.rotation);

            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her == null) return;
            SeatSpot herSeat = FindSeat(location, spot.HeroineSeatName);
            if (her.Body != null) her.Body.ResetToStanding();
            if (herSeat != null && her.Body != null && !herSeat.IsOccupied)
            {
                her.Body.SitOn(herSeat, animate: false);
                return;
            }
            her.transform.SetPositionAndRotation(herPosition, spot.HeroineStand.rotation);
        }

        /// <summary>
        /// 坐著做的那件事做完之後，你站起來的那一刻：人如果不在活動點旁邊（座位在別的佈景裡，例如摩天輪的車廂），
        /// 淡出、把兩個人帶回活動點的站位、淡入。座位就在活動點旁邊的（攤位旁的長椅）不用帶。還坐著的時候不動：想多待一下可以。
        /// <para>2026-12-10 實機試玩抓到的：摩天輪上的對話說完，站起來還是在車廂裡，出口和別的圓圈都在廣場上，走不出去。</para>
        /// </summary>
        void UpdateReturnFromSeat()
        {
            if (_seatedSpot == null || _activitySpot != null || _pendingSpot != null || Busy()) return;
            if (_root.Router.IsSeated) return;
            ActivitySpot spot = _seatedSpot;
            _seatedSpot = null;
            if (spot == null || _root.Rig == null || _root.Rig.Body == null) return;
            Vector3 away = _root.Rig.Body.position - spot.PlayerStand.position;
            away.y = 0f;
            if (away.magnitude <= FlowSpec.ReturnFromSeatDistance) return;
            if (!_root.Locations.TryBlink(() => ReturnToStand(spot), out _)) ReturnToStand(spot);
        }

        /// <summary>兩個人回到活動點的站位（畫面是黑的時候）：她站起來、站到她的位置；你站到你的位置（離她不會太近，R13）。</summary>
        void ReturnToStand(ActivitySpot spot)
        {
            if (spot == null) return;
            Vector3 herPosition = spot.HeroineStand.position;
            _root.Rig.PlaceAt(SafePlayerPosition(spot.PlayerStand.position, herPosition), spot.PlayerStand.rotation);
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her == null) return;
            if (her.Body != null) her.Body.ResetToStanding();
            her.transform.SetPositionAndRotation(herPosition, spot.HeroineStand.rotation);
        }

        /// <summary>你的位置：離她至少 <see cref="FlowSpec.ActivityMinApart"/> 公尺（水平）；太近就沿著連線往外移。</summary>
        public static Vector3 SafePlayerPosition(Vector3 player, Vector3 her)
        {
            Vector3 away = player - her;
            away.y = 0f;
            float distance = away.magnitude;
            if (distance >= FlowSpec.ActivityMinApart) return player;
            Vector3 direction = distance > 1e-4f ? away / distance : Vector3.right;
            Vector3 moved = her + direction * FlowSpec.ActivityMinApart;
            return new Vector3(moved.x, player.y, moved.z);
        }

        static SeatSpot FindSeat(LocationRoot location, string name)
        {
            if (location == null || string.IsNullOrEmpty(name)) return null;
            foreach (SeatSpot seat in location.GetComponentsInChildren<SeatSpot>())
                if (seat.name == name) return seat;
            return null;
        }

        // ---- 百貨的櫃位 ----

        /// <summary>看看這個櫃位賣什麼：列出東西（買不起的變灰並寫差多少；關係還不到的不列），選了就買（Core 的 Buy）。</summary>
        void OpenCounter(ActivityMarker marker)
        {
            if (marker == null || Busy()) return;
            OpenCounterAsync(marker.ActivityId, ShopCounters.CounterName(marker.ActivityId, marker.Spot.DisplayName));
        }

        async void OpenCounterAsync(string counterId, string counterName)
        {
            StoryState story = _root.State.Story;
            RelationshipStage stage = _root.State.Relationships.StageOf(CharacterIds.Heroine);
            var items = new List<ItemInfo>();
            foreach (ItemInfo item in ShopCounters.ItemsAt(story.Catalog, counterId))
                if (item.MinStage <= stage) items.Add(item);
            if (items.Count == 0)
            {
                Say(FlowTexts.NothingHere(counterName));
                return;
            }
            // 買得起的在前面（照資料的順序；穩定的排序），買不起的變灰、寫差多少，最後是「不買了」
            items = System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderBy(items, i => story.CanAfford(i.Price) ? 0 : 1));
            Say(FlowTexts.CounterPrompt(counterName, story.Money, story.Inventory.Count), FlowSpec.LongHintSeconds);
            _counterChoosing?.Cancel();
            _counterChoosing = new CancellationTokenSource();
            CancellationToken token = _counterChoosing.Token;
            // 一頁最多九格。東西多的時候分頁：每一頁最後都是「看其他的東西」和「不買了」——「不買了」不能被擠到看不見的地方
            // （2026-12-10 實機試玩：禮品區九樣東西，進了選單就只能買）。
            bool paged = items.Count > ShopCounters.ItemsWithoutPaging;
            int pages = paged ? (items.Count + ShopCounters.ItemsPerPage - 1) / ShopCounters.ItemsPerPage : 1;
            int page = 0;
            while (true)
            {
                int first = paged ? page * ShopCounters.ItemsPerPage : 0;
                int count = paged ? Math.Min(ShopCounters.ItemsPerPage, items.Count - first) : items.Count;
                var labels = new List<string>();
                var enabled = new List<bool>();
                for (int i = first; i < first + count; i++)
                {
                    ItemInfo item = items[i];
                    bool afford = story.CanAfford(item.Price);
                    labels.Add(afford ? FlowTexts.ItemLabel(item.Name, item.Price) : FlowTexts.ItemShortLabel(item.Name, item.Price, item.Price - story.Money));
                    enabled.Add(afford);
                }
                if (paged)
                {
                    labels.Add(FlowTexts.MoreItems(page + 1, pages));
                    enabled.Add(true);
                }
                // collect1：給自己的那一樣（知道她第一年做的筆記本之後才有；買了收進收藏，不是禮物、不改她的數值）
                KeepsakeData self = Homebound.Runtime.Collection.KeepsakeShop.ForCounter(_root.State, ShopCounters.DepartmentStore, counterId);
                if (self != null)
                {
                    labels.Add(Homebound.Runtime.Collection.KeepsakeShop.Label(_root.State, self));
                    enabled.Add(story.CanAfford(self.price));
                }
                labels.Add(FlowTexts.NotBuying);
                enabled.Add(true);
                int choice;
                try
                {
                    choice = await _root.Dialogue.View.ChooseAsync(labels, token, enabled);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                if (this == null || choice < 0 || token.IsCancellationRequested) return;
                if (choice < count)
                {
                    Buy(items[first + choice]);
                    return;
                }
                if (paged && choice == count)
                {
                    page = (page + 1) % pages;
                    continue;
                }
                if (self != null && choice == count + (paged ? 1 : 0))
                {
                    string bought = Homebound.Runtime.Collection.KeepsakeShop.Buy(_root.State, self, Today >= 0 ? Today : _root.State.Clock.Day, ShopCounters.DepartmentStore);
                    if (bought != null) Say(bought, FlowSpec.LongHintSeconds);
                    return;
                }
                return; // 不買了
            }
        }

        /// <summary>買一樣東西（錢夠才買得到；Core 的 Buy）。買了記在今天的總結裡。</summary>
        bool Buy(ItemInfo item)
        {
            StoryState story = _root.State.Story;
            if (!story.CanAfford(item.Price))
            {
                Say(FlowTexts.CannotAfford(item.Name, item.Price - story.Money));
                return false;
            }
            if (!story.Buy(item.Id, Today >= 0 ? Today : _root.State.Clock.Day)) return false;
            _boughtToday.Add(item.Name);
            if (_saturday != null) _saturday.Summary.Bought.Add(item.Name);
            Say(FlowTexts.Bought(item.Name, item.Price, story.Inventory.Count), FlowSpec.LongHintSeconds);
            return true;
        }

        /// <summary>測試、除錯用：在這個櫃位買第一樣買得起的東西（和選單選了它一樣）。回傳買了什麼（沒有是 null）。</summary>
        public string BuyFirstAffordableAt(string counterId)
        {
            StoryState story = _root.State.Story;
            RelationshipStage stage = _root.State.Relationships.StageOf(CharacterIds.Heroine);
            foreach (ItemInfo item in ShopCounters.ItemsAt(story.Catalog, counterId))
                if (item.MinStage <= stage && story.CanAfford(item.Price) && Buy(item)) return item.Id;
            return null;
        }
    }
}
