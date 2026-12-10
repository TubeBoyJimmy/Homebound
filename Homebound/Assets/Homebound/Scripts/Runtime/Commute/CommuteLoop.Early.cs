using System;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 一個人的回家路（第八批 early；說明書 tools-early/BRIEF.md 第 3 節）：<b>她今天不在你這一班</b>的平日，月台、車上、出站後的街上，
    /// 有機會出現一小段只有你的事。規則在 Core 的 <see cref="EarlyLife"/>（今天演哪一段、選項留下什麼），數字在 <see cref="StoryRules"/>，台詞在 Dialogue/Early/。
    /// <list type="bullet">
    /// <item><b>那一段</b>：一天開始時照種子挑好（<see cref="ResetEarly"/>）。月台的那一段在到月台一下子之後開始；車上的在離開第一站之後（最晚到住家站、下車之前）；
    /// 街上的在出站一下子之後。每一段都是一個事件（事件 id 一段一個：發生紀錄記著上一次是哪一天，兩個禮拜內不重複），事件進行中時間停住。</item>
    /// <item><b>直接回家</b>：她不在的那一天，月台上（或車上那一段之後）問一句要不要直接回家（Early_GoHomeAsk；第一個選項照舊等車）。
    /// 選了的話，一句旁白帶過，直接到家（你的住處，對準床按 E 結束今天）；那一天街上還有那一段時，先到街上演完再回家——<b>不跳過任何會發生的事</b>。
    /// 她在你這一班時不會出現這個選擇。</item>
    /// <item><b>遇到她的時候</b>：聊天的開場（Daily_Followup 的最後一行 detour 到 Early_Followup：月台巧遇、加班巧遇、車上聊天、誤點的閒聊）
    /// 你說起前幾天看到的事（她回一兩句），或問她要不要你帶的小東西（同意請求 offer_snack，她可以說不要）。一天一次。</item>
    /// </list>
    /// 只有「她的事」有資料、自動事件開著（或測試用 <see cref="EarlyForce"/> 指定）時才有；現有的測試照舊（自動事件關著）。
    /// 兩個檢查：這些段落裡她不在場，沒有任何對她的詢問、沒有接觸；其他人只是背景，沒有任何「被看到」的判斷。
    /// </summary>
    public sealed partial class CommuteLoop
    {
        /// <summary>測試、除錯用：下一次 <see cref="StartDay"/> 演哪一段。設了就算自動事件關著也會有。</summary>
        public sealed class EarlyForcing
        {
            /// <summary>段落 id（EarlyLife.Segments）；null 照種子、空字串＝今天沒有那一段（還是會問要不要直接回家）。</summary>
            public string Segment;
        }

        /// <summary>今天的一個人的回家路（通勤日才有；星期六、還沒開始時是 null）。</summary>
        public sealed class EarlyDay
        {
            public int Day;
            /// <summary>有她的事的資料、自動事件開著（或測試指定了）。</summary>
            public bool Active;
            /// <summary>她今天不在你這一班（而且沒有在躲你、沒有離開這條線）：這一天才有那一段、才問要不要直接回家。</summary>
            public bool Alone;
            /// <summary>今天的那一段（沒有是 null）。</summary>
            public EarlySegment Segment;
            public bool SegmentStarted;
            /// <summary>月台上那一下（那一段，或「她今天不在這一班」那一句）開始過了沒。</summary>
            public bool PlatformStarted;
            /// <summary>你選了直接回家（對話結束之後才換地點）。</summary>
            public bool GoHomeChosen;
            /// <summary>這一天是直接回家的（街上那一段演完就回到家）。</summary>
            public bool FastHome;
            public bool GoHomeDone;
            public float ReadyAt = -1f;
            /// <summary>今天在那一段選了哪一個選項（id；沒有是空字串）。</summary>
            public string Chosen = string.Empty;
            /// <summary>今天遇到她時，已經說過（或問過）了：一天一次。</summary>
            public bool FollowupDone;
            /// <summary>今天遇到她時說了什麼：seed（前幾天看到的事）、offer（問她要不要你帶的東西）。</summary>
            public string FollowupKind = string.Empty;
            /// <summary>今天拿出來問她的那一樣東西（id；她收下或說今天先不要之後，台詞照這個寫）。</summary>
            public string OfferedItem = string.Empty;
            /// <summary>collect1：今天說過（或問過）的那一次是哪一個事件（同一次開場，收藏的那一段就不演）。</summary>
            public string FollowupInstance = string.Empty;
        }

        /// <summary>測試、除錯用（見 <see cref="EarlyForcing"/>）。</summary>
        public EarlyForcing EarlyForce { get; set; }
        /// <summary>今天的一個人的回家路。</summary>
        public EarlyDay Early { get; private set; }

        // =====================================================================
        // 一天開始（StartDay 呼叫）
        // =====================================================================

        /// <summary>選了一班車、她在不在這一班已經決定之後：收掉過期的（說不出口的話、放太久的東西），她不在的話挑好今天的那一段。</summary>
        void ResetEarly(int day)
        {
            StoryState story = _root.State.Story;
            EarlyForcing f = EarlyForce;
            var e = new EarlyDay { Day = day };
            e.Active = Plan != null && story.RequirementsActive && (AutoEventsEnabled || f != null);
            if (e.Active)
            {
                string expired = EarlyLife.Expire(_root.State.Relationships, day, story.Rules);
                if (expired.Length > 0 && Daily != null) Daily.Notes.Add(expired);
                e.Alone = !HeroineOnTrain && _root.State.Route.CanShareTrain(CharacterIds.Heroine);
                if (e.Alone)
                {
                    if (f != null && f.Segment != null) e.Segment = f.Segment.Length > 0 ? EarlyLife.Segment(f.Segment) : null;
                    else e.Segment = EarlyLife.SegmentToday(EarlyContext(day), story.Rules);
                }
            }
            Early = e;
        }

        /// <summary>挑今天那一段要看的東西（和機器人玩家的模擬同一套：Tests/EditMode/Early/EarlyRouteSim）。</summary>
        EarlyDayContext EarlyContext(int day) => new EarlyDayContext
        {
            Seed = _root.State.Seed,
            Day = day,
            Stage = HerStage,
            Story = _root.State.Story,
            Relationships = _root.State.Relationships,
            History = _root.State.Events.History,
            Rainy = Daily != null && Daily.Active && Daily.Rainy,
            Period = Plan.Period,
            SheRidesToday = Plan.HeroineDeparture != null,
        };

        // =====================================================================
        // 進入地點、每一幀
        // =====================================================================

        /// <summary>進入地點之後（OnEntered 的最後）：月台、街上的那一段什麼時候開始。</summary>
        void EarlyOnEntered(LocationRoot location)
        {
            EarlyDay e = Early;
            if (e == null || !e.Alone || location == null) return;
            if (Phase == CommutePhase.OriginPlatform && !e.PlatformStarted) e.ReadyAt = Time.time + EarlySpec.PlatformDelaySeconds;
            else if (Phase == CommutePhase.Street && StreetSegmentPending())
                e.ReadyAt = Time.time + (e.FastHome ? EarlySpec.FastStreetDelaySeconds : EarlySpec.StreetDelaySeconds);
        }

        bool StreetSegmentPending()
        {
            EarlyDay e = Early;
            return e != null && e.Alone && e.Segment != null && e.Segment.Place == EarlyPlace.Street && !e.SegmentStarted;
        }

        /// <summary>公司站的月台：那一段（或「她今天不在這一班」那一句）＋要不要直接回家；選了直接回家就換地點。開始了事件、換了地點時回傳 true。</summary>
        bool UpdateEarlyPlatform()
        {
            EarlyDay e = Early;
            if (e == null || !e.Alone || Plan == null) return false;
            if (e.GoHomeChosen) return GoHomeWhenFree();
            if (e.PlatformStarted || e.ReadyAt < 0f || Time.time < e.ReadyAt || Busy()) return false;
            e.PlatformStarted = true;
            EarlySegment s = e.Segment;
            // 車上的那一段：上車之後才演，演完才問要不要直接回家（不能跳過它）
            if (s != null && s.Place == EarlyPlace.Train) return false;
            if (s != null && s.Place == EarlyPlace.Platform)
            {
                e.SegmentStarted = true;
                return StartEarly(s.EventId, s.Node, askHome: true);
            }
            return StartEarly(EarlyLife.HomeEventId, EarlyLife.HomeNode, askHome: true);
        }

        /// <summary>車上：離開第一站之後（最晚是到住家站、下車之前）演那一段，然後問要不要直接回家（已經到站了就不問）。</summary>
        bool UpdateEarlyRide()
        {
            EarlyDay e = Early;
            if (e == null || !e.Alone || Plan == null) return false;
            if (e.GoHomeChosen) return GoHomeWhenFree();
            EarlySegment s = e.Segment;
            if (s == null || s.Place != EarlyPlace.Train || e.SegmentStarted || Busy()) return false;
            bool atHome = AtStation && Station == Plan.HomeStation;
            if (!atHome && (AtStation || Station < Plan.OriginStation + 1)) return false;
            // 下雨的那一段：等雨真的開始下（日常的雨從離開第二站之後才下，DailySpec.RainStartsAfterStations）
            if (!atHome && (s.When & EarlyWhen.Rainy) != 0 && Daily != null && !Daily.RainOnTrain) return false;
            e.SegmentStarted = true;
            return StartEarly(s.EventId, s.Node, askHome: !atHome);
        }

        /// <summary>街上：出站一下子之後演那一段；選了直接回家的那一天，演完就回到家。進行中、換了地點時回傳 true。</summary>
        bool UpdateEarlyStreet()
        {
            EarlyDay e = Early;
            if (e == null || !e.Alone || Plan == null) return false;
            if (StreetSegmentPending() && !Accompanied)
            {
                if (e.ReadyAt < 0f || Time.time < e.ReadyAt || Busy()) return false;
                e.SegmentStarted = true;
                if (StartEarly(e.Segment.EventId, e.Segment.Node, askHome: false)) return true;
            }
            if (e.FastHome && !e.GoHomeDone && !Busy())
            {
                GoHomeNow();
                return true;
            }
            return false;
        }

        bool StartEarly(string eventId, string node, bool askHome)
        {
            EarlyAloneEvent.PendingNode = node;
            EarlyAloneEvent.PendingAskHome = askHome;
            if (_root.Events.TryStartScripted(EarlyLife.Definition(eventId), typeof(EarlyAloneEvent), null, out string why)) return true;
            EarlyAloneEvent.PendingNode = string.Empty;
            EarlyAloneEvent.PendingAskHome = false;
            Debug.Log($"一個人的回家路（{eventId}）沒有開始：{why}");
            return false;
        }

        // =====================================================================
        // 直接回家
        // =====================================================================

        /// <summary>選了直接回家：對話收尾之後換地點（街上還有那一段就先到街上，不然直接到家）。</summary>
        bool GoHomeWhenFree()
        {
            if (Busy()) return true;
            EarlyDay e = Early;
            e.GoHomeChosen = false;
            e.FastHome = true;
            // 時間照這一班到住家站的時間（剩下的路程一句旁白帶過）
            CommuteMinute = Math.Max(CommuteMinute, ArrivalMinuteNow(Plan.HomeStation));
            SetClock();
            if (Daily != null) Daily.Notes.Add("她不在這一班：直接回家");
            if (StreetSegmentPending()) Go(CommutePhase.Street, StreetId, LocationRoot.DefaultSpawnId);
            else GoHomeNow();
            return true;
        }

        void GoHomeNow()
        {
            if (Early != null) Early.GoHomeDone = true;
            Go(CommutePhase.Room, RoomId, LocationRoot.DefaultSpawnId);
        }

        /// <summary>對話指令 <c>&lt;&lt;early_go_home&gt;&gt;</c>：選了直接回家（只在她不在的那一天有這個選項）。</summary>
        public void EarlyGoHome()
        {
            if (Early != null && Early.Alone && !Early.FastHome) Early.GoHomeChosen = true;
        }

        /// <summary>對話函式 <c>early_place()</c>：現在在哪裡（platform、train、street）。</summary>
        public string EarlyPlaceNow => Phase == CommutePhase.Riding ? "train" : Phase == CommutePhase.Street ? "street" : "platform";

        // =====================================================================
        // 那一段裡的選項（對話指令 early_choose）
        // =====================================================================

        /// <summary>
        /// 對話指令 <c>&lt;&lt;early_choose "bakery.two"&gt;&gt;</c>：選了這個選項（Core 的 EarlyLife.Choose：付錢、記下下次的話、帶給她的東西、你自己的生活的旗標）。
        /// 不碰她的任何數值。當天總結「今天：」那一行多一句。不能選時（錢不夠、手上已經有東西）記一個警告、回傳 false。
        /// </summary>
        public bool EarlyChoose(DialogueBridge bridge, string optionId)
        {
            if (bridge == null) return false;
            if (!EarlyLife.Choose(bridge.Session.Story, _root.State.Relationships, bridge.Session.Day, optionId))
            {
                EarlyLife.CanChoose(bridge.Session.Story, _root.State.Relationships, bridge.Session.Day, optionId, out string why);
                Debug.LogWarning($"early_choose {optionId}：{why}");
                return false;
            }
            EarlyOption option = EarlyLife.Option(optionId);
            if (Early != null) Early.Chosen = optionId;
            if (Daily != null && option != null && option.Note.Length > 0) Daily.Notes.Add(option.Note);
            return true;
        }

        /// <summary>對話函式 <c>early_can("bakery.two")</c>：這個選項現在選不選得了（錢夠、手上還沒有別的要給她的東西）。</summary>
        public bool EarlyCan(DialogueBridge bridge, string optionId) =>
            bridge != null && EarlyLife.CanChoose(bridge.Session.Story, _root.State.Relationships, bridge.Session.Day, optionId, out _);

        /// <summary>對話函式 <c>early_tally()</c>：通勤筆記上，今天和明天是星期幾、搭這一班幾次、遇到她幾次。</summary>
        public string EarlyTally()
        {
            if (Plan == null) return string.Empty;
            Weekday today = GameClock.WeekdayOf(Plan.Day), tomorrow = GameClock.WeekdayOf(Plan.Day + 1);
            string Line(Weekday w)
            {
                _root.State.Phone.Tally(w, Plan.Departure.id, out int rides, out int met);
                return rides == 0 ? $"星期{WeekdayName(w)}：還沒搭過這一班" : $"星期{WeekdayName(w)}：搭過 {rides} 次，遇到她 {met} 次";
            }
            return tomorrow == Weekday.Saturday ? Line(today) + "。" : Line(today) + "；" + Line(tomorrow) + "。";
        }

        // =====================================================================
        // 遇到她的時候（Early_Followup）
        // =====================================================================

        /// <summary>
        /// 對話函式 <c>early_followup()</c>：這一次聊天的開場要說什麼——offer（問她要不要你帶的小東西）、seed（說起前幾天看到的事），或空字串。
        /// 她要在場、聊得來以上、今天還沒說過；offer 還要現在能開口問、今天還沒問過（同一天再問是白目）。
        /// </summary>
        public string EarlyFollowup(DialogueBridge bridge)
        {
            EarlyDay e = Early;
            if (bridge == null || e == null || !e.Active || Plan == null || !HeroineIsHere()) return string.Empty;
            bool canAsk = bridge.CanAsk(EarlyLife.OfferRequestId) && !AskedToday(EarlyLife.OfferRequestId, bridge.Session.Day);
            return EarlyLife.FollowupKind(_root.State.Relationships, bridge.Session.Day, bridge.Session.Stage, e.FollowupDone, canAsk, bridge.Session.Story.Rules);
        }

        /// <summary>對話指令 <c>&lt;&lt;early_told&gt;&gt;</c>：說完了前幾天看到的事（熟悉度照日常每天的上限 +1）。</summary>
        public void EarlyTold(DialogueBridge bridge)
        {
            if (bridge == null) return;
            EarlyLife.Told(bridge.Session.Story, _root.State.Relationships, bridge.Session.Day);
            MarkFollowup("seed", "跟她說了前幾天看到的事");
        }

        /// <summary>
        /// 對話指令 <c>&lt;&lt;early_give&gt;&gt;</c>：她答應了（offer_snack）之後把東西拿給她。這個事件裡她沒有答應時什麼都不做（R4）。
        /// 熟悉度照日常每天的上限 +1；不碰好感、信任（不是禮物）。
        /// </summary>
        public void EarlyGive(DialogueBridge bridge)
        {
            if (bridge == null) return;
            if (AcceptedIn(bridge.Session.InstanceId, EarlyLife.OfferRequestId) == null)
            {
                Debug.LogWarning("early_give：這個事件裡她沒有答應（R4），不能拿給她");
                return;
            }
            EarlyItem item = RememberOffered(bridge.Session.Day);
            EarlyLife.Gave(bridge.Session.Story, _root.State.Relationships, bridge.Session.Day);
            MarkFollowup("offer", item != null ? $"她收下了你帶的{item.Name}" : "她收下了你帶的東西");
        }

        /// <summary>對話指令 <c>&lt;&lt;early_keep&gt;&gt;</c>：她說今天先不要（可頌就是你自己吃掉了；其他的留著，改天再問）。</summary>
        public void EarlyKeep(DialogueBridge bridge)
        {
            if (bridge == null) return;
            EarlyItem item = RememberOffered(bridge.Session.Day);
            EarlyLife.Kept(_root.State.Relationships, bridge.Session.Day);
            MarkFollowup("offer", item != null ? $"問她要不要你帶的{item.Name}，她說今天先不要" : "問她要不要你帶的東西，她說今天先不要");
        }

        /// <summary>今天拿出來的那一樣（拿給她、或她說不要之後就不在手上了：台詞照這個寫）。</summary>
        EarlyItem RememberOffered(int today)
        {
            (string itemId, int day)? held = EarlyLife.HeldItem(_root.State.Relationships, today);
            EarlyItem item = held != null ? EarlyLife.Item(held.Value.itemId) : null;
            if (Early != null) Early.OfferedItem = item != null ? item.Id : string.Empty;
            return item;
        }

        /// <summary>對話函式 <c>early_given()</c>：今天拿出來問她的那一樣東西（id；沒有是空字串）。</summary>
        public string EarlyOffered => Early != null ? Early.OfferedItem : string.Empty;

        /// <summary>對話指令 <c>&lt;&lt;early_later&gt;&gt;</c>：今天先不拿出來（東西留著；今天不再提）。</summary>
        public void EarlyLater()
        {
            if (Early != null) Early.FollowupDone = true;
            if (Early != null && DialogueBridge.Current != null) Early.FollowupInstance = DialogueBridge.Current.Session.InstanceId; // collect1
        }

        /// <summary>collect1：這一次（這個事件）的開場，一個人的回家路已經演了一段（說起那件事、問她要不要東西、或你說等一下再說）。</summary>
        public bool EarlyFollowupPlayedIn(string instanceId) =>
            Early != null && Early.FollowupDone && !string.IsNullOrEmpty(instanceId) && Early.FollowupInstance == instanceId;

        void MarkFollowup(string kind, string note)
        {
            if (Early != null)
            {
                Early.FollowupDone = true;
                Early.FollowupKind = kind;
                if (DialogueBridge.Current != null) Early.FollowupInstance = DialogueBridge.Current.Session.InstanceId; // collect1
            }
            if (Daily != null && note.Length > 0) Daily.Notes.Add(note);
        }

        /// <summary>還沒說的話是哪一個選項留下的（對話函式 early_seed_opt()）；沒有是空字串。</summary>
        public string EarlySeedOption(int today) =>
            EarlyLife.PendingSeed(_root.State.Relationships, today, _root.State.Story.Rules)?.optionId ?? string.Empty;

        /// <summary>還沒說的那件事是哪一天看到的，說起來的樣子（昨天、前天、上星期五、前幾天）。沒有的話當成昨天。</summary>
        public string EarlySeedWhen(int today) =>
            EarlyLife.When(EarlyLife.PendingSeed(_root.State.Relationships, today, _root.State.Story.Rules)?.day ?? today - 1, today);

        /// <summary>手上那一樣東西是哪一天買的，說起來的樣子。沒有的話當成昨天。</summary>
        public string EarlyItemWhen(int today) => EarlyLife.When(EarlyLife.HeldItem(_root.State.Relationships, today)?.day ?? today - 1, today);

        /// <summary>手上那一樣要給她的東西（id；沒有是空字串）。</summary>
        public string EarlyHeldItem(int today) => EarlyLife.HeldItem(_root.State.Relationships, today)?.itemId ?? string.Empty;
    }
}
