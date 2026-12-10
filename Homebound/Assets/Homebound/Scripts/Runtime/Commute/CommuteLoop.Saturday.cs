using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 星期六、打工、一個人逛百貨（第八批第三波，flow；BRIEF 第 3、4、5 點）。
    /// <list type="bullet">
    /// <item><b>星期六變成可以玩的一天</b>（只有「她的事」有資料時；星期日照舊跳過）：星期五的當天總結之後，在你的住處選「今天要做什麼」——
    /// 和她出門（這個星期六約好了才有）／先去百貨再去找她／去站前的咖啡廳打工／一個人去百貨逛逛（百貨有登記才有）／在家休息（直接到星期一）。一天做一件。</item>
    /// <item><b>和她出門</b>：她在場一律照 Core 的同行（平日她答應的約，到了那一天才變成同行，綁那個去處、那一天；R11）。淡出 → 到去處，
    /// 一段旁白帶過路程 → 一般的約會（坐下、活動點）→ 離開 → 送她到路口（E9）→ 回家 → 當天總結（星期六沒有上班的收入）。</item>
    /// <item><b>放她鴿子</b>：約好了卻選了別的——不做懲罰的玩法，她晚上傳一則訊息、這個約取消，信任只減一點（StoryRules.saturdayNoShowTrust）。
    /// 選之前會先問一次「真的不去嗎」。</item>
    /// <item><b>打工</b>：咖啡廳的吧台（一日店長同一個開店的步驟）、點單（CafeOrders 的 Served）；她不在。最多 <see cref="FlowSpec.ShiftMaxOrders"/> 張點單，
    /// 隨時按鈴收工 → Core 的 EarnShift（照杯數和很好的杯數）。</item>
    /// <item><b>一個人逛百貨</b>：平日下車出站時（她沒有和你同行）多一個「去百貨逛逛」；星期六也可以。櫃位的東西照資料（<see cref="ShopCounters"/>）。</item>
    /// </list>
    /// 兩個檢查：這些流程都沒有接觸（打工只有吧台的器材；逛百貨她不在）；背景人物只是背景，沒有任何「被看到」的判斷（R15）。
    /// 沒有「她的事」的資料時，時鐘不會停在星期六，出站也不會多出選項：行為和以前完全一樣。
    /// </summary>
    public sealed partial class CommuteLoop
    {
        enum SaturdayChoice
        {
            Outing,
            ShopThenOuting,
            Shift,
            ShopAlone,
            Rest,
        }

        sealed class SaturdayDay
        {
            public int Day;
            public readonly FlowTexts.SaturdaySummary Summary = new FlowTexts.SaturdaySummary();
        }

        SaturdayDay _saturday;
        bool _saturdayArrivalPending;
        bool _saturdayArrivalHintPending;
        bool _shopThenOuting;
        CancellationTokenSource _saturdayChoosing;
        /// <summary>今天在百貨買了什麼（當天總結用）。</summary>
        readonly List<string> _boughtToday = new List<string>();

        bool _shiftOpenPending;
        bool _shiftRunning;
        int _shiftCups;
        int _shiftGreat;
        CafeOrders _shiftOrders;
        PressButton _shiftBell;

        bool _departureMenuSuspended;

        /// <summary>
        /// 手機傳訊息約星期六（事件）開始之前呼叫：選班次的選單先收起來（同一個對話框不能同時是兩個選單），
        /// 事件說完之後自動再出現（Update）。不在選班次的畫面時什麼都不做。
        /// </summary>
        public void SuspendDepartureMenu()
        {
            if (Phase != CommutePhase.ChooseDeparture) return;
            _choosing?.Cancel();
            _departureMenuSuspended = true;
        }

        /// <summary>今天是不是星期六（第八批第三波：沒有班次，在你的住處選要做什麼的那一天）。</summary>
        public bool IsSaturdayToday => Plan == null && _saturday != null;

        /// <summary>星期六的打工正在進行（開店之後、收工之前）。</summary>
        public bool ShiftRunning => _shiftRunning;
        /// <summary>這一次打工出了幾杯、其中幾杯很好（測試、除錯看）。</summary>
        public int ShiftCups => _shiftCups;
        public int ShiftGreatCups => _shiftGreat;

        /// <summary>這一天是不是可以玩的星期六：有「她的事」的資料、內容清單裡有你的住處。沒有資料時照舊跳過。</summary>
        bool SaturdayIsPlayable(int day)
        {
            if (_root == null || _root.State == null || !StoryState.IsSaturday(day)) return false;
            return _root.State.Story.RequirementsActive && _root.Content != null && _root.Content.FindLocation(RoomId) != null;
        }

        /// <summary>這一天結束之後的下一天：星期五之後是星期六（可以玩的話，從上午開始），其他照通勤日（星期六之後是星期一）。</summary>
        (int day, int minute) NextDayAfter(int day, bool saturday)
        {
            if (!saturday && SaturdayIsPlayable(day + 1)) return (day + 1, FlowSpec.SaturdayStartMinute);
            return (_root.State.Route.Settings.NextCommuteDay(day), NextDayStartMinute);
        }

        /// <summary>新的一天：第八批第三波的流程狀態歸零（活動點、打工、百貨）。</summary>
        void ResetFlowDay()
        {
            _saturdayArrivalPending = false;
            _saturdayArrivalHintPending = false;
            _shopThenOuting = false;
            _boughtToday.Clear();
            UnhookShift();
            _shiftOpenPending = false;
            _shiftRunning = false;
            _shiftCups = 0;
            _shiftGreat = 0;
            _calendarEventStarted = false;
            _calendarGiftAtStart = string.Empty;
            LastGift = null;
            ResetActivityState();
        }

        /// <summary>照現在的資料、內容清單整理去處表；有新登記的去處時，讓「再約一次」也選得到它。</summary>
        void RefreshDateTable()
        {
            if (_root == null || _root.State == null) return;
            if (DateSpots.Register(_root.State.Story.Catalog, _root.Content != null ? _root.Content.locations : null))
                DateSpots.ExtendInvites(_root.State.ConsentRequests);
        }

        // ---- 星期六 ----

        void EnterSaturday()
        {
            int day = _root.State.Clock.Day;
            _choosing?.Cancel();
            Phase = CommutePhase.Saturday;
            Plan = null;
            EndingOnScreen = Ending.None;
            Summary = string.Empty;
            ClearExits();
            _saturday = new SaturdayDay { Day = day };
            ResetFlowDay();
            _dateTried = false;
            _dateLeaveHinted = false;
            E14BarShift.ResetFlow();
            _farewellTried = false;
            _visitTried = false;
            _sheIsLeaving = false;
            _dateSpotToday = null;
            _dateScoreToday = null;
            _root.State.Company.End();
            RollMood(day);
            _root.Locations.PassengerSeedDay = day;
            StoryState story = _root.State.Story;
            // 她在躲你、或已經離開這條線（結局之後）：這個星期六的約取消，她傳來一則訊息（不扣分）
            if (story.HasSaturdayPlan(day) && !_root.State.Route.CanShareTrain(CharacterIds.Heroine))
            {
                story.ClearSaturdayPlan();
                _root.State.Phone.AddMessage(day, CharacterIds.Heroine, FlowTexts.PlanCancelledByHer);
            }
            if (story.HasSaturdayPlan(day)) _saturday.Summary.Venue = VenueName(story.SaturdayPlanVenue);
            _root.Locations.RefreshHeroine();
            _saturdayMenuPending = false;
            if (_root.Location != null && _root.Location.Definition != null && _root.Location.Definition.id == RoomId) RequestSaturdayMenu();
            else Go(CommutePhase.Saturday, RoomId, LocationRoot.DefaultSpawnId);
        }

        bool _saturdayMenuPending;
        string _saturdayMenuNotice;

        /// <summary>
        /// 擺出星期六的選單，但換地點（淡入）還沒結束時先等：選單在淡入時就出現的話，這時候選「出門」會被「正在換地點」擋掉、
        /// 選單又重擺一次，看起來像按了沒反應（2026-12-10：守護測試一看到選單就選，抓到的）。notice：要和選單的說明一起顯示的一句話
        /// （例如剛才為什麼不能出發；不然會被選單的說明蓋掉）。
        /// </summary>
        void RequestSaturdayMenu(string notice = null)
        {
            _saturdayMenuNotice = notice;
            if (_root.Locations != null && _root.Locations.IsTransitioning)
            {
                _saturdayMenuPending = true;
                return;
            }
            _saturdayMenuPending = false;
            ShowSaturdayMenu();
        }

        /// <summary>每一幀（星期六在家）：等著擺的選單，換地點結束之後擺出來。</summary>
        void UpdateSaturdayMenu()
        {
            if (!_saturdayMenuPending || (_root.Locations != null && _root.Locations.IsTransitioning)) return;
            _saturdayMenuPending = false;
            ShowSaturdayMenu();
        }

        /// <summary>星期六的選單（在你的住處）：一天做一件。約好了卻選了別的，先問一次。</summary>
        async void ShowSaturdayMenu()
        {
            if (Phase != CommutePhase.Saturday || _saturday == null) return;
            StoryState story = _root.State.Story;
            int day = _saturday.Day;
            DateSpot planned = story.HasSaturdayPlan(day) ? DateSpots.Find(story.SaturdayPlanVenue) : null;
            bool store = StoreAvailable(saturday: true);
            var choices = new List<SaturdayChoice>();
            var labels = new List<string>();
            if (planned != null)
            {
                choices.Add(SaturdayChoice.Outing);
                labels.Add(FlowTexts.OutingLabel(VenueName(planned.LocationId), story.VenueCost(planned.LocationId)));
                if (store && planned.LocationId != ShopCounters.DepartmentStore)
                {
                    choices.Add(SaturdayChoice.ShopThenOuting);
                    labels.Add(FlowTexts.ShopThenOutingLabel);
                }
            }
            if (_root.Content != null && _root.Content.FindLocation(CafeId) != null)
            {
                choices.Add(SaturdayChoice.Shift);
                labels.Add(FlowTexts.ShiftLabel(story.Rules.shiftPayPerCup, story.Rules.shiftPayGreatBonus));
            }
            if (store)
            {
                choices.Add(SaturdayChoice.ShopAlone);
                labels.Add(FlowTexts.ShopAloneLabel);
            }
            choices.Add(SaturdayChoice.Rest);
            labels.Add(FlowTexts.RestLabel);
            string notice = _saturdayMenuNotice;
            _saturdayMenuNotice = null;
            string prompt = FlowTexts.SaturdayPrompt(day, story.Money, planned != null ? VenueName(planned.LocationId) : null);
            Say(string.IsNullOrEmpty(notice) ? prompt : notice + "\n" + prompt, FlowSpec.LongHintSeconds);

            _saturdayChoosing?.Cancel();
            _saturdayChoosing = new CancellationTokenSource();
            CancellationToken token = _saturdayChoosing.Token;
            int index;
            try
            {
                index = await _root.Dialogue.View.ChooseAsync(labels, token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            if (this == null || Phase != CommutePhase.Saturday || index < 0 || index >= choices.Count) return;
            SaturdayChoice choice = choices[index];
            if (planned != null && choice != SaturdayChoice.Outing && choice != SaturdayChoice.ShopThenOuting)
            {
                // 放她鴿子之前先問一次（不是懲罰：只是讓你知道會發生什麼）
                Say(FlowTexts.NoShowConfirm(VenueName(planned.LocationId)), FlowSpec.LongHintSeconds);
                int confirm;
                try
                {
                    confirm = await _root.Dialogue.View.ChooseAsync(new[] { FlowTexts.NoShowBack, FlowTexts.NoShowAnyway }, token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                if (this == null || Phase != CommutePhase.Saturday || confirm < 0) return;
                if (confirm == 0) choice = SaturdayChoice.Outing;
            }
            DoSaturdayChoice(choice);
        }

        void DoSaturdayChoice(SaturdayChoice choice)
        {
            switch (choice)
            {
                case SaturdayChoice.Outing:
                    StartSaturdayOuting();
                    break;
                case SaturdayChoice.ShopThenOuting:
                    GoShopping(thenOuting: true);
                    break;
                case SaturdayChoice.Shift:
                    StartShift();
                    break;
                case SaturdayChoice.ShopAlone:
                    GoShopping(thenOuting: false);
                    break;
                default:
                    RestAtHome();
                    break;
            }
        }

        /// <summary>在家休息：直接結束這一天（到星期一）。測試、除錯也用。</summary>
        public void RestAtHome()
        {
            if (!IsSaturdayToday || (Phase != CommutePhase.Saturday && Phase != CommutePhase.Room)) return;
            _saturdayChoosing?.Cancel();
            _saturday.Summary.Rested = true;
            Phase = CommutePhase.Room;
            EndDay();
        }

        /// <summary>
        /// 和她出門：這一天的約變成同行（Core 的 BeginSaturdayOuting：只從平日她答應的約來，綁那個去處和這一天），淡出到那個去處。
        /// 到了之後先跑一小段（旁白帶過路程、她說一兩句；<see cref="FlowSaturdayArriveEvent"/>），再是一般的約會。
        /// </summary>
        void StartSaturdayOuting()
        {
            if (!IsSaturdayToday) return;
            StoryState story = _root.State.Story;
            int day = _saturday.Day;
            string venueId = story.SaturdayPlanVenue;
            DateSpot spot = story.HasSaturdayPlan(day) ? DateSpots.Find(venueId) : null;
            LocationDefinition definition = spot != null && _root.Content != null ? _root.Content.FindLocation(spot.LocationId) : null;
            string why = spot == null ? "這個星期六沒有約" : definition == null ? $"內容清單裡沒有 {venueId}"
                : !_root.State.Route.CanShareTrain(CharacterIds.Heroine) ? "她今天不能來" : _root.Locations.WhyNotNow();
            if (why != null)
            {
                Say("現在不能出發：" + why);
                if (Phase == CommutePhase.Saturday) RequestSaturdayMenu("現在不能出發：" + why);
                return;
            }
            if (story.BeginSaturdayOuting(_root.State.Company, day) == null)
            {
                Say("現在不能出發：約的資料對不上");
                return;
            }
            _saturday.Summary.Outing = true;
            _saturday.Summary.Venue = VenueName(spot.LocationId);
            _saturdayArrivalPending = true;
            _root.Passengers.SetTargetDensity(spot.DensityFor(DeparturePeriod.OnTime));
            SetSaturdayClock(FlowSpec.SaturdayVenueMinute(spot.LocationId));
            Go(CommutePhase.Cafe, spot.LocationId, LocationRoot.DefaultSpawnId);
            if (Phase == CommutePhase.Cafe) _dateSpotToday = spot.LocationId;
        }

        /// <summary>
        /// 星期六：把時鐘往後調到 minute（只往後、只在星期六；平日的時鐘照搭車的時間走）。
        /// 地點照時鐘選白天或晚上的樣子，所以換地點之前先調。
        /// </summary>
        void SetSaturdayClock(int minute)
        {
            if (!IsSaturdayToday) return;
            GameClock clock = _root.State.Clock;
            if (minute > clock.MinuteOfDay && minute < GameClock.MinutesPerDay) clock.Set(clock.Day, minute);
        }

        /// <summary>星期六到了去處：換地點結束、她站好之後，開始到了去處的那一小段（只一次）。進行中回傳 true（這一幀不做別的事）。</summary>
        bool TryStartSaturdayArrival()
        {
            if (_saturdayArrivalHintPending && !Busy())
            {
                // 旁白說完了：到了的提示再說一次（剛才和旁白同時出現，說完時多半已經消失了）
                _saturdayArrivalHintPending = false;
                Say(CurrentDateSpot().ArrivalHint, StreetHintSeconds);
            }
            if (!_saturdayArrivalPending) return false;
            if (Busy()) return true;
            _saturdayArrivalPending = false;
            if (!HeroineIsHere()) return false;
            if (_root.Events.TryStartScripted(FlowSaturdayArriveEvent.Definition, typeof(FlowSaturdayArriveEvent), DialogueEvent.HeroineMustBePresent, out string why))
                _saturdayArrivalHintPending = true;
            else Debug.LogWarning("星期六到了去處的那一段沒有開始：" + why);
            return true;
        }

        /// <summary>
        /// 一天結束時整理星期六的約：今天就是約好的星期六卻沒有出門 → 約取消、信任減一點（Core 的 MissSaturday）、她晚上傳一則訊息；
        /// 已經過了的約（例如讀了很舊的存檔）不扣分，直接清掉。
        /// </summary>
        void SettleSaturdayPlan(int day)
        {
            StoryState story = _root.State.Story;
            if (story.HasSaturdayPlan(day))
            {
                story.MissSaturday(day);
                if (_saturday != null) _saturday.Summary.MissedDate = true;
            }
            else if (story.SaturdayPlanDay >= 0 && story.SaturdayPlanDay < day) story.ClearSaturdayPlan();
        }

        /// <summary>星期六晚上她的訊息：放了她鴿子 → 那一則；一起出去了 → 照去處（今天沒有別的更重要的訊息時）。</summary>
        string SaturdayNightMessage(int day, string text)
        {
            if (!IsSaturdayToday) return text;
            if (_saturday.Summary.MissedDate) return FlowTexts.NoShowMessage(day);
            if (_saturday.Summary.Outing && text == null) return (DateSpots.Find(_dateSpotToday) ?? DateSpots.Cafe).NightMessage(day);
            return text;
        }

        string BuildSaturdaySummary()
        {
            var sb = new StringBuilder();
            int day = _saturday.Day;
            sb.AppendLine($"第 {day + 1} 天（星期六）結束");
            sb.AppendLine(FlowTexts.SaturdayDoneLine(_saturday.Summary));
            RelationshipState r = _root.State.Relationships.Get(CharacterIds.Heroine);
            sb.AppendLine(RelationshipSummary.Line(_root.State, Homebound.Runtime.Collection.CollectionTracker.DayStart(_root.State, day))); // collect1：和平日同一個函式
            AppendStorySummary(sb);
            int events = 0;
            foreach (EventFireRecord record in _root.State.Events.History)
                if (record.day == day) events++;
            sb.Append($"今天發生的事件：{events} 個");
            return sb.ToString();
        }

        /// <summary>當天總結的第八批第三波那幾行（有資料時才有內容）：今天送的禮物、包包、星期六的約。</summary>
        void AppendFlowSummary(StringBuilder sb, int day)
        {
            StoryState story = _root.State.Story;
            if (_boughtToday.Count > 0 && (_saturday == null || !_saturday.Summary.Shopped)) sb.AppendLine("買了：" + string.Join("、", _boughtToday));
            var gifts = new List<string>();
            foreach (GiftRecord g in story.Gifts)
                if (g.day == day) gifts.Add(ItemName(g.item) + (g.accepted ? "（她收下了）" : "（她說先放在你那裡）"));
            if (gifts.Count > 0) sb.AppendLine("禮物：" + string.Join("、", gifts));
            if (story.Inventory.Count > 0) sb.AppendLine($"包包：{story.Inventory.Count} 樣（{string.Join("、", InventoryNames())}）");
            if (story.SaturdayPlanDay > day) sb.AppendLine(FlowTexts.PlanLine(story.SaturdayPlanDay, VenueName(story.SaturdayPlanVenue)));
        }

        /// <summary>選班次的畫面上那一句（這個星期六約好了的話）。</summary>
        string PlanNote()
        {
            StoryState story = _root.State.Story;
            int today = _root.State.Clock.Day;
            return story.SaturdayPlanDay > today ? "　" + FlowTexts.PlanLine(story.SaturdayPlanDay, VenueName(story.SaturdayPlanVenue)) : string.Empty;
        }

        /// <summary>去處給人看的名稱：資料裡的名稱，沒有就用表裡的。</summary>
        public string VenueName(string venueId)
        {
            VenueInfo venue = _root != null ? _root.State.Story.Catalog.Venue(venueId) : null;
            if (venue != null && venue.Name.Length > 0) return venue.Name;
            DateSpot spot = DateSpots.Find(venueId);
            return spot != null ? spot.DisplayName : venueId ?? string.Empty;
        }

        string ItemName(string itemId)
        {
            ItemInfo item = _root.State.Story.Catalog.Item(itemId);
            return item != null ? item.Name : itemId;
        }

        List<string> InventoryNames()
        {
            var names = new List<string>();
            foreach (string id in _root.State.Story.Inventory) names.Add(ItemName(id));
            return names;
        }

        // ---- 打工 ----

        void StartShift()
        {
            if (_saturday != null) _saturday.Summary.Shift = true;
            _root.Passengers.SetTargetDensity(CafeDensityFor(DeparturePeriod.OnTime));
            SetSaturdayClock(FlowSpec.SaturdayShiftMinute);
            Go(CommutePhase.Shift, CafeId, LocationRoot.DefaultSpawnId);
        }

        void BeginShiftHere()
        {
            _shiftOpenPending = true;
            _shiftRunning = false;
            _shiftCups = 0;
            _shiftGreat = 0;
        }

        /// <summary>換地點結束之後開店（淡出的時候：吧台的矮門打開、器材歸位、收工的鈴放上去，你站到吧台裡面）。</summary>
        void UpdateShift()
        {
            if (!_shiftOpenPending || Busy()) return;
            _shiftOpenPending = false;
            if (CafeBar.Current == null || CafeBar.Current.Station == null)
            {
                Say("這裡沒有吧台，今天的打工做不了。到門口對準出口按 E 離開。");
                return;
            }
            if (!_root.Locations.TryBlink(OpenShiftBar, out _)) OpenShiftBar();
        }

        void OpenShiftBar()
        {
            E14BarShift.OpenBar(_root);
            HookShift();
            _shiftRunning = true;
            StoryRules rules = _root.State.Story.Rules;
            Say(FlowTexts.ShiftIntro(FlowSpec.ShiftMaxOrders, rules.shiftPayPerCup, rules.shiftPayGreatBonus), FlowSpec.LongHintSeconds);
        }

        void HookShift()
        {
            UnhookShift();
            _shiftOrders = CafeOrders.Current;
            if (_shiftOrders != null) _shiftOrders.Served += OnShiftServed;
            Transform bell = CafeBar.Current != null && CafeBar.Current.Station != null ? CafeBar.Current.Station.transform.Find(E14BarShift.BellName) : null;
            _shiftBell = bell != null ? bell.GetComponent<PressButton>() : null;
            if (_shiftBell != null) _shiftBell.Pressed += OnShiftBell;
        }

        void UnhookShift()
        {
            if (_shiftOrders != null) _shiftOrders.Served -= OnShiftServed;
            _shiftOrders = null;
            if (_shiftBell != null) _shiftBell.Pressed -= OnShiftBell;
            _shiftBell = null;
        }

        void OnShiftServed(DrinkResult result, SeatSpot seat, bool ordered) => RecordShiftCup(result, ordered);

        void OnShiftBell() => EndShift();

        /// <summary>
        /// 打工時出了一杯（點單的客人收下的那一杯才算；沒有點單、自己喝掉的不算）。做完最多的點單就自動收工。
        /// 由吧台的點單（CafeOrders.Served）呼叫；測試直接呼叫。
        /// </summary>
        public void RecordShiftCup(DrinkResult result, bool ordered)
        {
            if (!_shiftRunning || !ordered) return;
            _shiftCups++;
            if (result != null && result.Grade == DrinkGrade.Great) _shiftGreat++;
            if (_shiftCups >= FlowSpec.ShiftMaxOrders)
            {
                Say(FlowTexts.ShiftFull(FlowSpec.ShiftMaxOrders));
                EndShift();
            }
        }

        /// <summary>收工（按鈴、做完最多的點單、除錯的 F9）：照杯數入帳（Core 的 EarnShift），淡出收店，提示賺了多少。</summary>
        public void EndShift()
        {
            if (!_shiftRunning) return;
            _shiftRunning = false;
            UnhookShift();
            int cups = _shiftCups, great = _shiftGreat;
            int pay = _root.State.Story.EarnShift(Today, cups, great);
            if (_saturday != null)
            {
                _saturday.Summary.ShiftCups = cups;
                _saturday.Summary.ShiftGreat = great;
                _saturday.Summary.ShiftPay = pay;
            }
            void Close()
            {
                E14BarShift.CloseBar(_root);
                Say(FlowTexts.ShiftDone(cups, great, pay), FlowSpec.LongHintSeconds);
            }
            if (!_root.Locations.TryBlink(Close, out _)) Close();
        }

        void OnLeaveShift()
        {
            if (Phase != CommutePhase.Shift) return;
            if (_shiftRunning || _shiftOpenPending)
            {
                Say(FlowTexts.ShiftStillWorking);
                return;
            }
            _root.Passengers.SetTargetDensity(DensityFor(PeriodNow));
            SetSaturdayClock(FlowSpec.SaturdayEveningMinute);
            Go(CommutePhase.Street, StreetId, LocationRoot.DefaultSpawnId);
        }

        // ---- 一個人逛百貨 ----

        /// <summary>
        /// 百貨可以去嗎：有「她的事」的資料、內容清單裡有這個地點（Public）、資料裡這個時候開著（平日看 afterWork、星期六看 saturday）、
        /// 而且有在百貨賣的東西。百貨還沒進來的副本裡是 false（沒有多出來的選項）。
        /// </summary>
        public bool StoreAvailable(bool saturday)
        {
            if (_root == null || _root.State == null || _root.Content == null) return false;
            StoryState story = _root.State.Story;
            if (!story.RequirementsActive) return false;
            LocationDefinition definition = _root.Content.FindLocation(ShopCounters.DepartmentStore);
            if (definition == null || definition.privacy != LocationPrivacy.Public) return false;
            VenueInfo venue = story.Catalog.Venue(ShopCounters.DepartmentStore);
            if (venue == null || (saturday ? !venue.Saturday : !venue.AfterWork)) return false;
            foreach (ItemInfo item in story.Catalog.Items)
                if (item.Shop == ShopCounters.DepartmentStore) return true;
            return false;
        }

        /// <summary>下車出站、她沒有和你同行時：回家，或去百貨逛逛（第一個照舊是回家）。</summary>
        async void AskHomeOrStoreAsync()
        {
            Say(FlowTexts.ExitChoicePrompt);
            _choosing?.Cancel();
            _choosing = new CancellationTokenSource();
            int choice;
            try
            {
                choice = await _root.Dialogue.View.ChooseAsync(new[] { FlowTexts.ExitGoHome, FlowTexts.ExitGoShopping }, _choosing.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            if (this == null || Phase != CommutePhase.HomePlatform || choice < 0) return;
            if (choice == 1) GoShopping(thenOuting: false);
            else Go(CommutePhase.Street, StreetId, LocationRoot.DefaultSpawnId);
        }

        /// <summary>去百貨（一個人）：thenOuting 是星期六「先去百貨，再去找她」——離開百貨就去約好的地方。</summary>
        void GoShopping(bool thenOuting)
        {
            _shopThenOuting = thenOuting;
            if (_saturday != null) _saturday.Summary.Shopped = true;
            DateSpot store = DateSpots.Find(ShopCounters.DepartmentStore);
            _root.Passengers.SetTargetDensity(store != null ? store.DensityFor(PeriodNow) : PassengerDensity.Some);
            SetSaturdayClock(FlowSpec.SaturdayShoppingMinute);
            Go(CommutePhase.Shopping, ShopCounters.DepartmentStore, LocationRoot.DefaultSpawnId);
        }

        void OnLeaveShopping()
        {
            if (Phase != CommutePhase.Shopping) return;
            if (_shopThenOuting && IsSaturdayToday)
            {
                StartSaturdayOuting();
                return;
            }
            _root.Passengers.SetTargetDensity(DensityFor(PeriodNow));
            SetSaturdayClock(FlowSpec.SaturdayEveningMinute);
            Go(CommutePhase.Street, StreetId, LocationRoot.DefaultSpawnId);
        }

        // ---- 除錯面板（第八批第三波：驗收用）----

        /// <summary>
        /// 除錯面板 Ctrl+F9：選班次的時候，把日期跳到這個星期的星期六（有「她的事」的資料時）。只改日期：中間的日子不玩，數值都不動。
        /// </summary>
        public bool DebugJumpToSaturday()
        {
            int day = _root.State.Clock.Day;
            int saturday = StoryState.ComingSaturday(day);
            if (Phase != CommutePhase.ChooseDeparture || !SaturdayIsPlayable(saturday))
            {
                Say("現在不能跳到星期六（要在選班次的時候，而且有「她的事」的資料）");
                return false;
            }
            _choosing?.Cancel();
            _root.State.Clock.Set(saturday, FlowSpec.SaturdayStartMinute);
            EnterChooseDeparture();
            return true;
        }

        /// <summary>
        /// 除錯面板 Ctrl+F11：直接約好這個星期六（再按一次換下一個去處）。照樣走同意請求：開一個除錯用的事件、問她 saturday_date，
        /// 她不答應（心情、階段）時說原因，不繞過同意（R4）。回傳結果（面板上顯示）。
        /// </summary>
        public string DebugPlanSaturday()
        {
            GameState state = _root.State;
            StoryState story = state.Story;
            if (!story.RequirementsActive) return "沒有她的事的資料：星期六照舊跳過";
            if (state.ActiveEvent != null) return "有事件在進行";
            int day = Today >= 0 ? Today : state.Clock.Day;
            if (StoryState.IsSaturday(day) || GameClock.WeekdayOf(day) == Weekday.Sunday) return "要在平日約（現在是週末）";
            RefreshDateTable();
            var venues = new List<string>();
            foreach (DateSpot spot in DateSpots.Table)
                if (DateSpots.WhyNotSaturday(spot.LocationId, _root.Content != null ? _root.Content.FindLocation(spot.LocationId) : null, story.Catalog) == null)
                    venues.Add(spot.LocationId);
            if (venues.Count == 0) return "星期六沒有可以去的地方（venues.json 和內容清單）";
            int saturday = StoryState.ComingSaturday(day);
            int next = story.HasSaturdayPlan(saturday) ? (venues.IndexOf(story.SaturdayPlanVenue) + 1) % venues.Count : 0;
            var definition = new EventDefinition { id = "debug_plan_saturday", characterId = CharacterIds.Heroine, requiresCharacterPresent = false };
            EventSession session = state.BeginEvent(definition, day);
            ConsentResolution answer = session.Ask(StoryState.SaturdayRequestId);
            bool planned = answer.IsAccepted && story.PlanSaturday(answer, saturday, venues[next], day);
            session.End();
            if (!answer.IsAccepted) return $"她沒有答應（{DialogueBridgeOutcome(answer.Outcome)}）：先用 F5 換她的心情、Shift+F5 加數值，或先走到曖昧";
            return planned ? $"約好了：星期六（第 {saturday + 1} 天）和她去{VenueName(venues[next])}" : "Core 不接受這個約";
        }

        static string DialogueBridgeOutcome(ConsentOutcome outcome) => Homebound.Runtime.Dialogue.DialogueBridge.Describe(outcome);

        // ---- 車上找她聊：意圖層（第八批第三波）----

        /// <summary>
        /// 車上對她揮手（意圖路由器的「手勢」，桌面是 Q；VR 之後有手勢時也一樣）＝找她聊天。不是碰她（R13 的白名單裡本來就有手勢）。
        /// 按 E 的入口照舊（桌面的按鍵：路由器那邊空手對著她按 E 沒有意圖，所以 E 還是由這裡讀；見回報）。
        /// </summary>
        void OnIntentHandled(IntentResult result)
        {
            if (Phase != CommutePhase.Riding || result.Intent.Kind != IntentKind.Gesture) return;
            if (!(result.Intent.Target is ICharacterTarget character) || character.CharacterId != CharacterIds.Heroine) return;
            if (TrainChat.WhyNotNow(_root.Events) != null) return;
            TryStartTrainChat(out _);
        }
    }
}
