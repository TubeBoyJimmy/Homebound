using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 兩個夜晚的事件（第八批 W4-B nights，一般版本；DESIGN.md §2.7 的 E5、E6）接進通勤流程的地方。
    /// <list type="bullet">
    /// <item><b>E6 電梯受困</b>：她答應來你家（同行：你的住處）、一起搭公寓電梯時，按了樓層之後電梯走到一半停住
    /// （頓一下，換到受困的電梯 <see cref="StuckElevatorId"/>：同一座電梯，兩個人的位置照搬）→ 電梯受困的事件（<see cref="E6StuckElevator"/>）→
    /// 救援是場景切換：時間往後跳 <see cref="NightsSpec.StuckMinutes"/> 分鐘，回到正常的電梯，電梯走完剩下的一半 → 你的住處（E13 照常）。
    /// 什麼時候：不是她第一次來你家、整份存檔只發生一次、符合條件的那一趟一半的機會（事件定義檔的 chance，用存檔種子＋天數算）。</item>
    /// <item><b>E5 末班車睡過頭</b>：曖昧以上、你搭末班車、她也在、她很累、今天沒有別的同行、還沒在機廠醒來過。你走到她旁邊
    /// （對著她按 E、對她揮手、坐到她旁邊的座位；自動事件開著時，電車離開第二站之後也會自己開始）→ 她問能不能靠一下（<see cref="E5LastTrain"/>）→
    /// 婉拒：今天就不再發生，照常到站；答應：淡出，兩個人都睡著（R8：她是睡著的，任何事件裡同意閘門都關著；這一段沒有任何互動）→
    /// 機廠的車廂（<see cref="DepotCarId"/>，醒來時她已經往旁邊挪了一個位子）→ 機廠的那一段（<see cref="E5DepotNight"/>）→
    /// 救援是場景切換：時間跳到深夜，兩個人走回家 → 送她到路口（E9 這一晚的寫法）→ 照常回家、隔天照常。
    /// 這一天她不會在車上自己睡著（日常的「她睡著了」讓給這個事件）。</item>
    /// </list>
    /// <para>
    /// 她在這兩個 Private 地點在場，都是建立在她答應的事上（R17）：機廠——她問能不能靠著你、你答應的那個請求（lean_on_shoulder）的同行目的地就是機廠；
    /// 電梯——她答應來你家（come_over，同行：你的住處），受困的電梯是去你家的路上（<see cref="LocationSwitcher.HeroinePrivateEnRoute"/>，
    /// 只在電梯真的困住、而且同行是你的住處的時候成立）。進這兩個地點時「進入地點」訊號照常是 Private、兩個人在場。
    /// </para>
    /// <para>
    /// 兩個事件都沒有「被看到、被聽到」的判斷（R15）：對講機只交代一句、救援只是換場景。存檔照舊只在一天結束、沒有事件時存：
    /// 事件中途關掉遊戲，讀檔是從那一天的開頭（選班次）重來。沒有「她的事」的資料時事件照樣發生（話題的選單、learn、use、memory 安靜）。
    /// </para>
    /// <para>流程的共用檔（CommuteLoop.cs）只加了呼叫這裡的幾行：搭車（Update、TrySegmentEvent、TryStartTrainChat、AdvanceMinutes、HeroineAllowedIn、OnEntered）和電梯（Update、OnFloorPressed）。</para>
    /// </summary>
    public sealed partial class CommuteLoop
    {
        public const string StuckElevatorId = E6StuckElevator.LocationId;
        public const string DepotCarId = E5DepotNight.LocationId;

        /// <summary>E5 走到哪裡了。</summary>
        public enum LastTrainStep
        {
            /// <summary>還沒開始（今天可能會發生，也可能不會）。</summary>
            None,
            /// <summary>她問了能不能靠一下，等你回答（事件進行中）。</summary>
            Offered,
            /// <summary>你婉拒了（或她今天沒有問）：今天不再發生。</summary>
            Declined,
            /// <summary>你答應了：下一幀淡出、睡著。</summary>
            Accepted,
            /// <summary>兩個人睡著了，正在換到機廠的車廂。</summary>
            Sleeping,
            /// <summary>在機廠的車廂裡（醒來的那一段還沒開始）。</summary>
            InDepot,
            /// <summary>機廠的那一段進行中。</summary>
            DepotEvent,
            /// <summary>救援了：兩個人走回家（送她到路口）。</summary>
            WalkedHome,
        }

        /// <summary>E6 走到哪裡了。</summary>
        public enum StuckStep
        {
            /// <summary>沒有卡住（這一趟不會卡住，或還沒按樓層）。</summary>
            None,
            /// <summary>電梯頓了一下，正在換到受困的電梯。</summary>
            Stopping,
            /// <summary>困在電梯裡（受困的那一段還沒開始）。</summary>
            Stuck,
            /// <summary>受困的那一段進行中。</summary>
            StuckEvent,
            /// <summary>救援：時間跳了四十分鐘，正在換回正常的電梯。</summary>
            Rescuing,
            /// <summary>電梯又動了：照原本的流程到你家。</summary>
            Done,
        }

        /// <summary>今天這兩個事件的狀態（一天一份；換了一天就重來）。</summary>
        public sealed class NightsDay
        {
            public int Day = -1;
            // ---- E5 ----
            /// <summary>今天是 E5 的日子（條件都符合；還沒開始時每一幀重新看）：她不會在車上自己睡著。</summary>
            public bool LastTrainDay;
            public LastTrainStep Night;
            /// <summary>她問的那個事件（同意紀錄照這個找）。</summary>
            public string OfferInstance = string.Empty;
            /// <summary>這一次是你走過去（按 E、揮手、坐下）還是電車離開第二站之後自己開始的。</summary>
            public bool Approached;
            /// <summary>睡著那一刻的同意紀錄有幾筆（睡著的那一段不能多出任何一筆，R8）。</summary>
            public int ConsentsAtSleep = -1;
            /// <summary>醒來那一刻的同意紀錄有幾筆。</summary>
            public int ConsentsAtWake = -1;
            /// <summary>她在車上坐的座位（車廂裡的位置；機廠是同一節車廂，照這個找座位）。</summary>
            public Vector3? HerSeatLocal;
            public Vector3? PlayerSeatLocal;
            // ---- E6 ----
            /// <summary>這一趟電梯判斷過了沒（按了樓層、電梯開始動的那一刻判斷一次）。</summary>
            public bool ElevatorDecided;
            /// <summary>這一趟會卡住。</summary>
            public bool StuckToday;
            public StuckStep Stuck;
            /// <summary>換地點前兩個人的位置（地點裡的座標；兩座電梯的幾何一樣，照搬）。</summary>
            public bool HasPositions;
            public Vector3 PlayerLocal;
            public float PlayerYaw;
            public bool HerSaved;
            public Vector3 HerLocal;
            public float HerYaw;
        }

        NightsDay _nights;
        bool _nightsWired;
        bool _debugStuckArmed;

        /// <summary>今天這兩個事件的狀態（測試、除錯看）；還沒開始搭車、搭電梯時是 null。</summary>
        public NightsDay Nights => _nights;

        /// <summary>在機廠醒來的那一天（E9 這一晚的寫法用：<c>depot_tonight()</c>）；今天沒有是 -1。</summary>
        public int DepotNightDay => _nights != null && _nights.Night >= LastTrainStep.InDepot ? _nights.Day : -1;

        /// <summary>今天這一趟電梯困住過、已經救出來了（E13 她進門的那幾句用：對話的 stuck_tonight()）。</summary>
        public bool StuckElevatorTonight => _nights != null && _nights.Day == Today && _nights.Stuck == StuckStep.Done;

        NightsDay EnsureNightsDay()
        {
            int day = Today;
            if (_nights == null || _nights.Day != day) _nights = new NightsDay { Day = day };
            return _nights;
        }

        /// <summary>
        /// 第一次用到時接上兩個掛勾（不改別人的檔）：話題的選單在這兩個事件裡算哪裡（受困的電梯當成約會的話題、機廠當成車上的話題），
        /// 和受困的電梯她在不在場的那一條（<see cref="LocationSwitcher.HeroinePrivateEnRoute"/>）。
        /// </summary>
        void WireNights()
        {
            if (_nightsWired || _root == null) return;
            _nightsWired = true;
            if (_root.Dialogue != null)
            {
                Func<EventSession, (string place, string venue)> inner = _root.Dialogue.TopicPlaceProvider;
                _root.Dialogue.TopicPlaceProvider = session => NightsTopicPlace(session) ?? (inner != null ? inner(session) : (string.Empty, string.Empty));
            }
            if (_root.Locations != null) _root.Locations.HeroinePrivateEnRoute = HeroineMayBeInStuckElevator;
        }

        /// <summary>
        /// 這兩個事件裡叫出話題的選單時算在哪裡聊：受困的電梯是 date（話題最多兩輪、深的話題聊得起來；沒有窗外、沒有車廂的那幾個話題不會出現），
        /// 機廠是 train（同一節車廂）。不是這兩個事件時是 null（照原本的對照表）。
        /// Core 的話題只認得 platform、overtime、train、date 四種地方（StoryValidator），所以這裡借用現有的兩種，不加新的地方（回報有寫）。
        /// </summary>
        static (string place, string venue)? NightsTopicPlace(EventSession session)
        {
            if (session == null) return null;
            if (session.EventId == E6StuckElevator.EventId) return (StoryCatalog.Date, string.Empty);
            if (session.EventId == E5DepotNight.EventId) return (StoryCatalog.Train, string.Empty);
            return null;
        }

        /// <summary>
        /// 受困的電梯（Private）她能不能在場：電梯真的困住了、她今天答應過來你家（同行的目的地是你的住處：受困的電梯就在去你家的路上）。
        /// 只建立在她答應的同行上（R17）；除錯的換地點、預覽場景沒有這個狀態，帶不進去。
        /// </summary>
        bool HeroineMayBeInStuckElevator(LocationRoot location)
        {
            if (location == null || location.Id != StuckElevatorId || _nights == null || _nights.Day != Today) return false;
            if (_nights.Stuck != StuckStep.Stopping && _nights.Stuck != StuckStep.Stuck && _nights.Stuck != StuckStep.StuckEvent) return false;
            return Today >= 0 && _root.State.Company.Allows(CharacterIds.Heroine, RoomId, Today);
        }

        /// <summary>
        /// 通勤流程的「她在不在這個地點」（HeroineAllowedIn）先問這裡：受困的電梯、機廠的車廂由這裡回答（allowed），別的地點回傳 false（照原本的規則）。
        /// 受困的電梯：在電梯這一步、同行是你的住處；機廠：同行的目的地就是機廠（她答應靠著你、你答應她的那一刻建立的）。
        /// </summary>
        bool NightsHeroineAllowed(string locationId, out bool allowed)
        {
            allowed = false;
            if (locationId == StuckElevatorId)
            {
                CompanionPlan plan = CompanionToday();
                allowed = Phase == CommutePhase.Elevator && plan != null && plan.DestinationId == RoomId;
                return true;
            }
            if (locationId == DepotCarId)
            {
                CompanionPlan plan = CompanionToday();
                allowed = plan != null && plan.DestinationId == DepotCarId;
                return true;
            }
            return false;
        }

        // =====================================================================
        // 進入地點（OnEntered 的最後）
        // =====================================================================

        /// <summary>進入地點之後：受困的電梯、救援之後的電梯、機廠的車廂、E5 那一天的末班車。</summary>
        void NightsOnEntered(LocationRoot location)
        {
            if (location == null || Today < 0) return;
            // 上車（末班車）：今天是 E5 的日子的話，提示她很累（第一次走進車廂時，今天的狀態可能還沒建）
            if (Phase == CommutePhase.Riding && location.Id == CarId)
            {
                NightsDay ride = EnsureNightsDay();
                if (ride.Night == LastTrainStep.None && LastTrainNightPossible(forced: false)) Say(NightsTexts.LastTrainSleepy, StreetHintSeconds);
                return;
            }
            if (_nights == null || _nights.Day != Today) return;
            NightsDay n = _nights;
            if (location.Id == StuckElevatorId && n.Stuck == StuckStep.Stopping)
            {
                // 受困的電梯裡的樓層按鈕按了不會動（OnEntered 的電梯那一步照名稱接上了，這裡拿掉）
                if (_floorButton != null) _floorButton.Pressed -= OnFloorPressed;
                _floorButton = null;
                _elevatorTimer = 0f;
                RestorePositions(location);
                n.Stuck = StuckStep.Stuck;
                Say(NightsTexts.ElevatorStopped);
                return;
            }
            if (location.Id == ElevatorId && n.Stuck == StuckStep.Rescuing)
            {
                RestorePositions(location);
                n.Stuck = StuckStep.Done;
                // 電梯又動了：走完剩下的那一段，照原本的流程到你家（E13 照常）
                _elevatorTimer = ElevatorRideSeconds * (1f - NightsSpec.StopAtFraction);
                Say(NightsTexts.ElevatorMovesAgain);
                return;
            }
            if (location.Id == DepotCarId && n.Night == LastTrainStep.Sleeping)
            {
                n.Night = LastTrainStep.InDepot;
                // 車上的日常（她在做的小事、你請她的那一罐、雨）不跟到機廠
                EndHabitView();
                ClearDrinkProp();
                if (_rain != null) Destroy(_rain.gameObject);
                _rain = null;
                _trainChatAimed = false;
                _dozeAimed = false;
                SeatForDepot(location);
            }
        }

        // =====================================================================
        // E5 末班車睡過頭
        // =====================================================================

        /// <summary>
        /// 搭乘中每一幀（Update 的搭乘那一步最前面）：第一幀判斷今天是不是 E5 的日子（是的話她不會自己睡著）；坐到她旁邊就開始；
        /// 她問完之後看你的回答；答應之後的睡著、機廠、救援都在這裡推進。這一幀由這裡處理時回傳 true（搭乘的其他事不做）。
        /// </summary>
        bool UpdateNightsRide()
        {
            if (Plan == null) return false;
            WireNights();
            NightsDay n = EnsureNightsDay();
            if (n.Night == LastTrainStep.None)
            {
                // 每一幀重新看（除錯換了她的心情、自動事件開關都跟得上）
                n.LastTrainDay = LastTrainNightPossible(forced: false);
                // 這一天她不會在車上自己睡著（日常的「她睡著了」讓給這個事件；離開出發的那一站時才判斷，上車的第一幀就來得及）
                if (n.LastTrainDay && Daily != null && !Daily.Dozing) Daily.DozeRoll = false;
            }
            if (n.Night == LastTrainStep.Offered)
            {
                if (_root.State.ActiveEvent != null || Busy()) return false;
                ConsentResolution answer = AcceptedIn(n.OfferInstance, E5LastTrain.RequestId);
                CompanionPlan plan = CompanionToday();
                n.Night = answer != null && plan != null && plan.DestinationId == DepotCarId ? LastTrainStep.Accepted : LastTrainStep.Declined;
            }
            if (n.Night >= LastTrainStep.Accepted)
            {
                _trainChatAimed = false;
                _dozeAimed = false;
                UpdateLastTrainNight(n);
                return true;
            }
            // 坐到她旁邊的座位（她有模型、坐著的時候）
            if (n.LastTrainDay && n.Night == LastTrainStep.None && !Busy() && PlayerSitsBesideHer())
            {
                n.Approached = true;
                TryStartLastTrainOffer(out _, forced: false);
                return _root.State.ActiveEvent != null;
            }
            return false;
        }

        /// <summary>答應之後：淡出睡著 → 機廠 → 醒來的那一段 → 救援。</summary>
        void UpdateLastTrainNight(NightsDay n)
        {
            switch (n.Night)
            {
                case LastTrainStep.Accepted:
                    if (Busy()) return;
                    BeginSleep(n);
                    return;
                case LastTrainStep.InDepot:
                    if (Busy()) return;
                    StartDepotEvent(n);
                    return;
                case LastTrainStep.DepotEvent:
                    if (_root.State.ActiveEvent != null || Busy()) return;
                    RescueFromDepot(n);
                    return;
            }
        }

        /// <summary>AdvanceMinutes 的搭乘那一步先問這裡：E5 答應之後（睡著、機廠、救援）時間由這個事件推，不照站一站一站走。</summary>
        bool NightsHoldsRide() => Phase == CommutePhase.Riding && _nights != null && _nights.Day == Today && _nights.Night >= LastTrainStep.Accepted;

        /// <summary>
        /// 今天是不是 E5 的日子：末班車、她在這班車上、曖昧以上、她很累、今天沒有別的同行、還沒在機廠醒來過；自動事件開著（或除錯強制）。
        /// </summary>
        bool LastTrainNightPossible(bool forced) => WhyNotLastTrainNight(forced) == null;

        /// <summary>今天不是 E5 的日子的原因（除錯面板說給你聽）；是的話回傳 null。</summary>
        string WhyNotLastTrainNight(bool forced)
        {
            if (Plan == null) return "今天沒有搭車";
            if (Plan.Period != DeparturePeriod.LastTrain) return "不是末班車";
            if (!HeroineOnTrain) return "她不在這班車上";
            if (HerStage < RelationshipStage.Dating) return "還不到曖昧";
            if (HerMood != Mood.Tired) return "她今天不累（F5 換她的心情）";
            if (CompanionToday() != null) return "今天已經和她約好要去別的地方";
            if (DepotNightBefore()) return "已經在機廠醒來過了（整份存檔只發生一次）";
            if (!AutoEventsEnabled && !forced) return "自動事件關著";
            return null;
        }

        /// <summary>這一份存檔在機廠醒來過了沒（旗標，或回憶 depot_night）。</summary>
        bool DepotNightBefore() =>
            HasHerFlag(E5DepotNight.DoneFlag) || _root.State.Story.HasMemory(E5DepotNight.MemoryId)
            || (_nights != null && _nights.Night >= LastTrainStep.InDepot && _nights.Day != Today);

        /// <summary>
        /// 開始 E5（她問能不能靠一下）。現在不行時回傳 false 和原因。forced：除錯面板（自動事件關著也可以；其他條件照樣要符合）。
        /// </summary>
        bool TryStartLastTrainOffer(out string why, bool forced)
        {
            WireNights();
            NightsDay n = EnsureNightsDay();
            why = Phase != CommutePhase.Riding ? "不在搭乘中"
                : n.Night == LastTrainStep.Declined ? "今天她已經問過了"
                : n.Night != LastTrainStep.None ? "已經開始了"
                : WhyNotLastTrainNight(forced);
            if (why == null && Station >= Plan.HomeStation - NightsSpec.LastTrainStationsLeft) why = "快到住家站了";
            if (why == null && Busy()) why = "有事件或對話在進行";
            if (why == null && HeroineDozing) why = "她睡著了";
            if (why != null) return false;
            if (!_root.Events.TryStartIgnoringChance(E5LastTrain.EventId, out why)) return false;
            n.Night = LastTrainStep.Offered;
            n.LastTrainDay = true;
            n.OfferInstance = _root.State.ActiveEvent != null ? _root.State.ActiveEvent.InstanceId : string.Empty;
            return true;
        }

        /// <summary>
        /// 車上找她聊（TryStartTrainChat）先問這裡：今天是 E5 的日子、還沒開始 → 你走到她旁邊，是 E5 開始（她問能不能靠一下），不是一般的車上聊天。
        /// 婉拒之後再找她就是一般的車上聊天。
        /// </summary>
        bool TryStartNightOnTrain(out string why)
        {
            why = null;
            if (Phase != CommutePhase.Riding || Plan == null) return false;
            NightsDay n = EnsureNightsDay();
            if (n.Night != LastTrainStep.None || !LastTrainNightPossible(forced: false)) return false;
            n.Approached = true;
            return TryStartLastTrainOffer(out why, forced: false);
        }

        /// <summary>
        /// 每兩站之間擲一次的時候（TrySegmentEvent，自動事件開著、她醒著）先問這裡：今天是 E5 的日子、還沒開始、電車已經離開第二站 → 自己開始
        /// （條件都符合的第一次就發生；你沒有走過去，旁白會帶你過去）。開始了回傳 true（這一段不再擲別的事件）。
        /// </summary>
        bool TryStartNightOnSegment()
        {
            if (Plan == null || Station < Plan.OriginStation + NightsSpec.LastTrainAutoAfterStations) return false;
            NightsDay n = EnsureNightsDay();
            if (n.Night != LastTrainStep.None || !LastTrainNightPossible(forced: false)) return false;
            return TryStartLastTrainOffer(out _, forced: false);
        }

        /// <summary>答應了：她靠著你睡著、你也睡著了（R8）。記下兩個人的座位、時間跳到電車開進機廠之後，淡出換到機廠的車廂。</summary>
        void BeginSleep(NightsDay n)
        {
            n.Night = LastTrainStep.Sleeping;
            n.ConsentsAtSleep = _root.State.Consent.Log.Count;
            RememberTrainSeats(n);
            // 她睡著了：從這一刻起開始的任何事件，她的狀態一開始就是「睡著」（EventRunner.IsAsleep → HeroineDozing），同意閘門關閉
            if (Daily != null) Daily.Dozing = true;
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her != null && her.Blink != null) her.Blink.HoldClosed = true;
            EndHabitView();
            // 坐過了住家站，電車開到終點、開進機廠（時間只往前走）
            CommuteMinute = Math.Max(CommuteMinute, ArrivalMinuteNow(Plan.HomeStation) + NightsSpec.DepotWakeAfterHomeMinutes);
            SetClock();
            AtStation = false;
            Go(CommutePhase.Riding, DepotCarId, LocationRoot.DefaultSpawnId);
            if (!_root.Locations.IsTransitioning)
            {
                // 換不了地點（例如手上拿著東西）：下一幀再試
                n.Night = LastTrainStep.Accepted;
                Debug.LogWarning("E5：換不到機廠的車廂，下一幀再試（" + _root.Locations.LastMessage + "）");
            }
        }

        /// <summary>醒來的那一段（事件開始時兩個人都還在睡，閘門關著）。開始不了的話直接醒來、救援（流程不能卡住）。</summary>
        void StartDepotEvent(NightsDay n)
        {
            if (_root.Events.TryStartScripted(E5DepotNight.Definition, typeof(E5DepotNight), E5DepotNight.WhyNotNow, out string why))
            {
                n.Night = LastTrainStep.DepotEvent;
                return;
            }
            Debug.LogWarning("E5：機廠的那一段沒有開始：" + why);
            NightsWake();
            n.Night = LastTrainStep.DepotEvent;
            RescueFromDepot(n);
        }

        /// <summary>醒來（機廠的那一段裡的 <c>&lt;&lt;event wake&gt;&gt;</c>）：她的眼睛、視線、表情回到醒著的樣子；記下醒來那一刻的同意紀錄。</summary>
        public void NightsWake()
        {
            if (_nights != null && _nights.ConsentsAtWake < 0) _nights.ConsentsAtWake = _root.State.Consent.Log.Count;
            if (Daily != null && Daily.Dozing) SheWokeUp();
            else
            {
                CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
                if (her != null && her.Blink != null) her.Blink.HoldClosed = false;
            }
        }

        /// <summary>救援是場景切換：時間跳一個小時，再加上走回家的二十分鐘；兩個人走到平常道別的路口（E9：這一晚的寫法）。</summary>
        void RescueFromDepot(NightsDay n)
        {
            if (Daily != null && Daily.Dozing) SheWokeUp();
            CommuteMinute += NightsSpec.DepotRescueMinutes + NightsSpec.WalkHomeFromDepotMinutes;
            SetClock();
            n.Night = LastTrainStep.WalkedHome;
            _root.Passengers.SetTargetDensity(DensityFor(PeriodNow));
            Go(CommutePhase.Farewell, StreetId, HomeStreetSpec.JunctionSpawnId);
            if (!_root.Locations.IsTransitioning)
            {
                n.Night = LastTrainStep.DepotEvent; // 下一幀再試
                Debug.LogWarning("E5：換不回街上，下一幀再試（" + _root.Locations.LastMessage + "）");
            }
        }

        /// <summary>你現在是不是坐在她旁邊的座位（她有模型、坐著的時候才可能；膠囊不會坐）。</summary>
        public bool PlayerSitsBesideHer()
        {
            if (!(_root.Router.CurrentSeat is SeatSpot mine)) return false;
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            SeatSpot hers = her != null && her.Body != null ? her.Body.Seat : null;
            return hers != null && AreNeighbours(mine, hers);
        }

        /// <summary>
        /// 對話裡的 <c>&lt;&lt;event sit_beside&gt;&gt;</c>：你還站著的話，在她旁邊的座位坐下（她坐的、或她今天該坐的那個位子的隔壁）。坐不了就照舊站著。
        /// </summary>
        public void NightsSitBeside()
        {
            if (PlayerSitsBesideHer() || _root.Location == null) return;
            SeatSpot hers = HerSeatOnTrain(_root.Location);
            if (hers == null) return;
            SeatSpot[] seats = _root.Location.GetComponentsInChildren<SeatSpot>();
            foreach (SeatSpot seat in seats)
            {
                if (seat == hers || seat.IsOccupied || !AreNeighbours(seat, hers)) continue;
                if (_root.Router.IsSeated) _root.Router.Submit(Intent.Stand());
                _root.Rig.PlaceAt(seat.StandPosition, Quaternion.LookRotation(seat.FacingDirection, Vector3.up));
                if (_root.Router.Submit(Intent.Sit(seat)).Accepted) return;
            }
        }

        /// <summary>她在車上坐的座位：有模型時是她真的坐的那個；膠囊（不會坐）時是她今天該坐的那個（HeroineSeatFor 照種子挑的）。</summary>
        SeatSpot HerSeatOnTrain(LocationRoot location)
        {
            CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            if (her != null && her.Body != null && her.Body.Seat != null && her.Body.Seat.transform.IsChildOf(location.transform)) return her.Body.Seat;
            return HeroineSeatFor(location);
        }

        static bool AreNeighbours(SeatSpot a, SeatSpot b)
        {
            if (a == null || b == null || a == b || Vector3.Dot(a.FacingDirection, b.FacingDirection) < 0.9f) return false;
            Vector3 d = a.SeatCenter - b.SeatCenter;
            d.y = 0f;
            return d.magnitude > 0.3f && d.magnitude < NightsSpec.SeatNeighbourMeters;
        }

        /// <summary>睡著之前記下兩個人在車上的座位（車廂裡的座標）：機廠是同一節車廂，醒來時照這個坐。</summary>
        void RememberTrainSeats(NightsDay n)
        {
            LocationRoot location = _root.Location;
            if (location == null) return;
            SeatSpot hers = HerSeatOnTrain(location);
            n.HerSeatLocal = hers != null ? location.transform.InverseTransformPoint(hers.SeatCenter) : (Vector3?)null;
            n.PlayerSeatLocal = _root.Router.CurrentSeat is SeatSpot mine ? location.transform.InverseTransformPoint(mine.SeatCenter) : (Vector3?)null;
        }

        /// <summary>
        /// 機廠的車廂裡兩個人坐的地方（畫面是黑的時候）：你坐在她車上那個座位的隔壁（你在車上坐的那一側；沒坐的話隨便一側）；
        /// 她醒來時往旁邊挪了一個位子——坐在她原本座位的另一邊，和你中間空一個座位（R13：不貼在一起）。她沒有模型（膠囊）時站在那個座位前面。
        /// </summary>
        void SeatForDepot(LocationRoot location)
        {
            NightsDay n = _nights;
            SeatSpot[] seats = location.GetComponentsInChildren<SeatSpot>();
            if (seats.Length == 0) return;
            SeatSpot middle = n.HerSeatLocal.HasValue ? NearestSeat(seats, location.transform.TransformPoint(n.HerSeatLocal.Value)) : null;
            if (middle == null) middle = NearestSeat(seats, location.transform.TransformPoint(NightsSpec.DepotFallbackSeat));
            var neighbours = new List<SeatSpot>();
            foreach (SeatSpot seat in seats)
                if (AreNeighbours(seat, middle)) neighbours.Add(seat);
            if (neighbours.Count == 0) return;
            SeatSpot mine = neighbours[0];
            if (n.PlayerSeatLocal.HasValue)
            {
                Vector3 was = location.transform.TransformPoint(n.PlayerSeatLocal.Value);
                neighbours.Sort((a, b) => Vector3.Distance(a.SeatCenter, was).CompareTo(Vector3.Distance(b.SeatCenter, was)));
                mine = neighbours[0];
            }
            SeatSpot hers = neighbours.Count > 1 ? neighbours.Find(s => s != mine) : middle;

            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her != null)
            {
                if (her.Body != null)
                {
                    her.Body.ResetToStanding();
                    her.Body.SitOn(hers, animate: false);
                }
                else her.transform.SetPositionAndRotation(hers.StandPosition, Quaternion.LookRotation(hers.FacingDirection, Vector3.up));
            }
            if (_root.Router.IsSeated) _root.Router.Submit(Intent.Stand());
            _root.Rig.PlaceAt(mine.StandPosition, Quaternion.LookRotation(mine.FacingDirection, Vector3.up));
            _root.Router.Submit(Intent.Sit(mine));
        }

        static SeatSpot NearestSeat(SeatSpot[] seats, Vector3 point)
        {
            SeatSpot best = null;
            float bestDistance = float.MaxValue;
            foreach (SeatSpot seat in seats)
            {
                float d = Vector3.Distance(seat.SeatCenter, point);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = seat;
                }
            }
            return best;
        }

        // =====================================================================
        // E5 的安排（調整：用心的機器人二十個種子只有四成看得到 E5，見 tools-nights/results/numbers.md）
        // =====================================================================

        /// <summary>
        /// 選班次的時候（EnterChooseDeparture，她平常的訊息之前）：今天是 E5 的日子的話，她早上傳一句「今天要搭末班車了」
        /// （取代那一天平常的訊息），讓你知道可以去末班車等她。同一天只傳一次。
        /// </summary>
        void ReceiveNightsHint()
        {
            GameState state = _root.State;
            int day = state.Clock.Day;
            if (!NightsLastTrainToday(day, out _, out bool stayedLate)) return;
            if (state.Phone.HasMessage(day, CharacterIds.Heroine)) return;
            state.Phone.AddMessage(day, CharacterIds.Heroine, NightsTexts.MorningHint(day, stayedLate));
        }

        /// <summary>
        /// 選了班次、今天的計畫建好之後（StartDay，日常之前）：她今天累、本來是加班的班次 → 加班拖到末班車，把她這一天的班次換成末班車
        /// （只有這一天；她的班表本身不動）。
        /// </summary>
        void NightsAdjustPlan(int day, string departureId)
        {
            if (Plan == null || !NightsLastTrainToday(day, out DepartureData last, out bool stayedLate) || !stayedLate) return;
            Plan = new CommuteDayPlan(_timetable, NightsSpec.ScheduleFor(day, last, _timetable), _root.State.Seed, day, departureId);
        }

        /// <summary>
        /// 這一天是不是 E5 的日子：曖昧以上、她很累（那一天的心情，照種子）、還沒在機廠醒來過、她會搭末班車——
        /// 班表本來就是末班車，或本來是加班的班次（stayedLate：累的日子加班會拖到末班車，<see cref="NightsSpec.TiredOvertimeRunsLate"/>）。
        /// last 是她搭的那一班。自動事件關著時一律不是（這是 E5 的安排；關著時她照原本的班表、不傳這一句）。
        /// </summary>
        bool NightsLastTrainToday(int day, out DepartureData last, out bool stayedLate)
        {
            last = null;
            stayedLate = false;
            GameState state = _root.State;
            if (!AutoEventsEnabled || _heroineSchedule == null || _timetable == null || day < 0) return false;
            if (!state.Route.CanShareTrain(CharacterIds.Heroine)) return false;
            if (state.Relationships.StageOf(CharacterIds.Heroine) < RelationshipStage.Dating || DepotNightBefore()) return false;
            if (DailyMood.Roll(state.Seed, day, CharacterIds.Heroine) != Mood.Tired) return false;
            DepartureData hers = _heroineSchedule.DepartureOn(state.Seed, day);
            if (hers == null) return false;
            if (hers.period == DeparturePeriod.LastTrain)
            {
                last = hers;
                return true;
            }
            if (hers.period != DeparturePeriod.Overtime || !NightsSpec.TiredOvertimeRunsLate) return false;
            last = NightsSpec.LastTrainOf(_timetable);
            stayedLate = last != null;
            return stayedLate;
        }

        /// <summary>這一天是不是 E5 的日子（測試、除錯看；和選班次時判斷的一樣）。</summary>
        public bool IsLastTrainNightDay(int day, out bool stayedLate) => NightsLastTrainToday(day, out _, out stayedLate);

        // =====================================================================
        // E6 電梯受困
        // =====================================================================

        /// <summary>
        /// 電梯那一步每一幀（Update 的電梯那一步最前面）：按了樓層、電梯開始動的那一刻判斷這一趟會不會卡住；走到一半時停住、換到受困的電梯；
        /// 受困的那一段、救援都在這裡推進。這一幀由這裡處理時回傳 true（電梯的計時不走）。
        /// </summary>
        bool UpdateNightsElevator()
        {
            WireNights();
            NightsDay n = EnsureNightsDay();
            switch (n.Stuck)
            {
                case StuckStep.Stopping:
                    return true;
                case StuckStep.Stuck:
                    if (Busy()) return true;
                    StartStuckEvent(n);
                    return true;
                case StuckStep.StuckEvent:
                    if (_root.State.ActiveEvent != null || Busy()) return true;
                    RescueFromStuck(n);
                    return true;
                case StuckStep.Rescuing:
                    return true;
                case StuckStep.Done:
                    return false;
            }
            if (_elevatorTimer > 0f && !n.ElevatorDecided)
            {
                n.ElevatorDecided = true;
                // 除錯的 Ctrl+F6 是「下一次和她一起搭電梯」：她在的這一趟就用掉（不管這一趟卡不卡）
                bool forced = _debugStuckArmed && HeroineIsHere();
                if (forced) _debugStuckArmed = false;
                n.StuckToday = WhyNotStuckElevator(rollChance: true, forced) == null;
            }
            if (n.StuckToday && _elevatorTimer > 0f && _elevatorTimer <= ElevatorRideSeconds * NightsSpec.StopAtFraction)
            {
                StopElevator(n);
                return true;
            }
            return false;
        }

        /// <summary>電梯困住的這一段（停住、困著、救援）按樓層按鈕沒有用（OnFloorPressed 先問這裡；除錯的 F9 也一樣）。</summary>
        bool NightsBlocksFloorButton() =>
            _nights != null && _nights.Day == Today && _nights.Stuck != StuckStep.None && _nights.Stuck != StuckStep.Done;

        /// <summary>
        /// 這一趟電梯不會卡住的原因；會卡住時回傳 null。條件：她和你一起（同行是你的住處）、不是她第一次來你家、還沒困過、今天不是在機廠醒來的那一晚、
        /// 自動事件開著（或除錯 Ctrl+F6：forced），再擲一半的機會（rollChance；事件定義檔的 chance，存檔種子＋天數，同一天結果一樣；除錯時不擲）。
        /// </summary>
        public string WhyNotStuckElevator(bool rollChance, bool forced = false)
        {
            if (Today < 0) return "沒有在跑通勤";
            if (!HeroineIsHere()) return "她不在電梯裡";
            CompanionPlan plan = CompanionToday();
            if (plan == null || plan.DestinationId != RoomId) return "她今天沒有答應來你家";
            if (!HerVisitedBefore()) return "她第一次來你家（第一次有它自己的戲）";
            if (StuckBefore()) return "已經困過了（整份存檔只發生一次）";
            if (DepotNightDay == Today) return "今天已經在機廠醒來過了";
            if (!AutoEventsEnabled && !forced) return "自動事件關著";
            EventDefinition definition = StuckDefinition();
            if (definition == null) return "內容清單裡沒有電梯受困的事件";
            var context = new EventContext
            {
                Seed = _root.State.Seed,
                Day = Today,
                MinuteOfDay = _root.State.Clock.MinuteOfDay,
                SlotId = NightsSpec.ElevatorSlotId,
                LocationId = StuckElevatorId,
                Privacy = LocationPrivacy.Private,
                Period = PeriodNow,
                CharacterPresent = true,
            };
            string why = _root.State.Events.WhyNotEligible(definition, context);
            if (why != null) return why;
            if (forced || !rollChance) return null;
            return _root.State.Events.Select(context, e => e.id == E6StuckElevator.EventId) != null ? null : "這一趟沒有卡住（一半的機會）";
        }

        EventDefinition StuckDefinition()
        {
            foreach (EventDefinition e in _root.State.Events.Events)
                if (e.id == E6StuckElevator.EventId) return e;
            return null;
        }

        /// <summary>她來過你家了沒（E13 留下的旗標 visited；有「她的事」的資料時也看回憶 she_visited）。</summary>
        bool HerVisitedBefore() => HasHerFlag(NightsSpec.VisitedFlag) || _root.State.Story.HasMemory(NightsSpec.VisitedMemory);

        /// <summary>這一份存檔困過了沒（旗標、回憶，或事件的發生紀錄）。</summary>
        bool StuckBefore()
        {
            if (HasHerFlag(E6StuckElevator.DoneFlag) || _root.State.Story.HasMemory(E6StuckElevator.MemoryId)) return true;
            foreach (EventFireRecord r in _root.State.Events.History)
                if (r.eventId == E6StuckElevator.EventId) return true;
            return false;
        }

        /// <summary>電梯走到一半停住：頓一下（先用現有的聲音頂著）、記下兩個人的位置，換到受困的電梯（同一座電梯，燈暗了）。</summary>
        void StopElevator(NightsDay n)
        {
            _elevatorTimer = 0f;
            E6StuckElevator.PlayPlaceholder(Sounds.TrainBrake, 0.55f, 0.55f);
            SavePositions(n, _root.Location);
            n.Stuck = StuckStep.Stopping;
            Go(CommutePhase.Elevator, StuckElevatorId, LocationRoot.DefaultSpawnId);
            if (!_root.Locations.IsTransitioning)
            {
                // 換不了地點：這一趟不卡了，電梯照常走完
                n.Stuck = StuckStep.None;
                n.StuckToday = false;
                _elevatorTimer = ElevatorRideSeconds * (1f - NightsSpec.StopAtFraction);
                Debug.LogWarning("E6：換不到受困的電梯，照常走完（" + _root.Locations.LastMessage + "）");
            }
        }

        void StartStuckEvent(NightsDay n)
        {
            if (_root.Events.TryStartIgnoringChance(E6StuckElevator.EventId, out string why))
            {
                n.Stuck = StuckStep.StuckEvent;
                return;
            }
            Debug.LogWarning("E6：受困的那一段沒有開始：" + why);
            n.Stuck = StuckStep.StuckEvent;
            RescueFromStuck(n);
        }

        /// <summary>救援是場景切換：時間往後跳四十分鐘，回到正常的電梯（兩個人的位置照搬），電梯走完剩下的那一段。</summary>
        void RescueFromStuck(NightsDay n)
        {
            SavePositions(n, _root.Location);
            if (Plan != null)
            {
                CommuteMinute += NightsSpec.StuckMinutes;
                SetClock();
            }
            else
            {
                GameClock clock = _root.State.Clock;
                clock.Set(clock.Day, Math.Min(clock.MinuteOfDay + NightsSpec.StuckMinutes, 24 * 60 - 1));
            }
            n.Stuck = StuckStep.Rescuing;
            Go(CommutePhase.Elevator, ElevatorId, LocationRoot.DefaultSpawnId);
            if (!_root.Locations.IsTransitioning)
            {
                n.Stuck = StuckStep.StuckEvent; // 下一幀再試
                Debug.LogWarning("E6：換不回正常的電梯，下一幀再試（" + _root.Locations.LastMessage + "）");
            }
        }

        /// <summary>換地點前記下兩個人在這座電梯裡的位置和朝向（地點的座標）。</summary>
        void SavePositions(NightsDay n, LocationRoot from)
        {
            n.HasPositions = false;
            n.HerSaved = false;
            if (from == null || _root.Rig == null || _root.Rig.Body == null) return;
            Transform t = from.transform;
            n.PlayerLocal = t.InverseTransformPoint(_root.Rig.Body.position);
            Vector3 look = _root.Rig.Camera != null ? _root.Rig.Camera.transform.forward : _root.Rig.Body.forward;
            n.PlayerYaw = Quaternion.LookRotation(t.InverseTransformDirection(Vector3.ProjectOnPlane(look, Vector3.up).normalized + Vector3.forward * 1e-4f), Vector3.up).eulerAngles.y;
            n.HasPositions = true;
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her == null) return;
            n.HerLocal = t.InverseTransformPoint(her.transform.position);
            n.HerYaw = (Quaternion.Inverse(t.rotation) * her.transform.rotation).eulerAngles.y;
            n.HerSaved = true;
        }

        /// <summary>換地點之後把兩個人放回原本的位置（兩座電梯的幾何一樣）。</summary>
        void RestorePositions(LocationRoot to)
        {
            NightsDay n = _nights;
            if (n == null || to == null || !n.HasPositions) return;
            Transform t = to.transform;
            _root.Rig.PlaceAt(t.TransformPoint(n.PlayerLocal), t.rotation * Quaternion.Euler(0f, n.PlayerYaw, 0f));
            if (!n.HerSaved) return;
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her == null) return;
            if (her.Body != null) her.Body.ResetToStanding();
            her.transform.SetPositionAndRotation(t.TransformPoint(n.HerLocal), t.rotation * Quaternion.Euler(0f, n.HerYaw, 0f));
        }

        // =====================================================================
        // 除錯面板（Ctrl+F6、Shift+F6）
        // =====================================================================

        /// <summary>
        /// 除錯面板 Ctrl+F6：下一次和她一起搭電梯會卡住（只跳過一半的機會和「自動事件關著」；她要和你一起、不是第一次來你家、還沒困過）。
        /// 回傳面板上顯示的那一句。
        /// </summary>
        public string DebugArmStuckElevator()
        {
            _debugStuckArmed = true;
            string why = Phase == CommutePhase.Elevator || Phase == CommutePhase.Street ? WhyNotStuckElevator(rollChance: false, forced: true) : null;
            return "（Ctrl+F6）下一次和她一起搭電梯會卡住：只跳過一半的機會，條件照樣要符合（她答應來你家、不是第一次來、還沒困過）"
                + (why != null ? "。現在還不行：" + why : string.Empty);
        }

        /// <summary>
        /// 除錯面板 Shift+F6：末班車上，現在就讓她問能不能靠一下（不用走過去；自動事件關著也可以）。條件照樣要符合（末班車、她在、曖昧以上、她很累…）。
        /// 回傳面板上顯示的那一句。
        /// </summary>
        public string DebugStartLastTrainNight()
        {
            if (Phase != CommutePhase.Riding || Plan == null) return "（Shift+F6）要在車上（末班車）才能開始";
            NightsDay n = EnsureNightsDay();
            if (n.Night == LastTrainStep.None && !n.LastTrainDay && LastTrainNightPossible(forced: true) && Daily != null && !Daily.Dozing) Daily.DozeRoll = false;
            return TryStartLastTrainOffer(out string why, forced: true)
                ? "（Shift+F6）末班車：她問能不能靠一下"
                : "（Shift+F6）現在不能開始：" + why;
        }
    }

    /// <summary>兩個夜晚的事件（E5、E6）的數字（集中在這裡，可以調）。</summary>
    public static class NightsSpec
    {
        // ---- E6 電梯受困 ----
        /// <summary>電梯走到幾成的時候停住（按了樓層之後，電梯從 1 樓到 5 樓的那幾秒）。</summary>
        public const float StopAtFraction = 0.5f;
        /// <summary>困了幾分鐘（維修人員大約四十分鐘後到）。</summary>
        public const int StuckMinutes = 40;
        /// <summary>擲一半機會用的位置名稱（事件導演的固定亂數：存檔種子＋天數＋這個名稱）。</summary>
        public const string ElevatorSlotId = "apartment_elevator";
        /// <summary>她來過你家（E13 留下的旗標）、回憶。</summary>
        public const string VisitedFlag = "visited";
        public const string VisitedMemory = "she_visited";
        /// <summary>手機的手電筒：手機放在地上的位置（電梯中央、兩個人中間偏後）、天花板反射下來的光（高度、顏色、強度、範圍）。</summary>
        public static readonly Vector3 PhoneOnFloor = new Vector3(0f, 0f, 0.12f);
        public const float PhoneBounceHeight = 2.12f;
        public static readonly Color PhoneLightColor = new Color(0.90f, 0.94f, 1f);
        public const float PhoneLightIntensity = 0.25f;
        public const float PhoneLightRange = 2.6f;

        // ---- E5 末班車睡過頭 ----
        /// <summary>自動開始：電車離開第幾站之後（0 是出發的那一站；1＝離開第二站之後）。</summary>
        public const int LastTrainAutoAfterStations = 1;
        /// <summary>離住家站還剩幾站以內就不開始（來不及睡著；到站前一站還在車上時照樣可以聊天）。</summary>
        public const int LastTrainStationsLeft = 1;
        /// <summary>坐過住家站之後，電車開到終點、開進機廠，兩個人醒來是幾分鐘之後。</summary>
        public const int DepotWakeAfterHomeMinutes = 45;
        /// <summary>打電話之後，機廠的人大約多久來開門（分鐘）。</summary>
        public const int DepotRescueMinutes = 60;
        /// <summary>從機廠走回家（到平常道別的路口）幾分鐘。</summary>
        public const int WalkHomeFromDepotMinutes = 20;
        /// <summary>兩個座位的中心相距不到這麼遠算隔壁（公尺；座位寬約 0.46）。</summary>
        public const float SeatNeighbourMeters = 0.65f;
        /// <summary>沒有記到她的座位時（不應該發生）用的座位：車廂中央偏右的長椅。</summary>
        public static readonly Vector3 DepotFallbackSeat = new Vector3(1.2f, 0.45f, 2.5f);

        // ---- E5 的安排（調整）----
        /// <summary>
        /// 曖昧以上、她累、本來是加班的日子：加班拖到末班車（她那一天搭末班車，早上會傳一句）。
        /// 沒有這一條時，用心的機器人二十個種子只有八到九個看得到 E5（說明書要五成）；關掉就回到只有班表本來就是末班車的日子。
        /// </summary>
        public static readonly bool TiredOvertimeRunsLate = true;

        /// <summary>班表裡的末班車（同一個時段最晚的那一班）。</summary>
        public static DepartureData LastTrainOf(Timetable timetable)
        {
            if (timetable == null) return null;
            List<DepartureData> last = timetable.DeparturesIn(DeparturePeriod.LastTrain);
            DepartureData latest = null;
            foreach (DepartureData d in last)
                if (latest == null || d.departureMinute > latest.departureMinute) latest = d;
            return latest;
        }

        /// <summary>只有這一天、只搭 departure 這一班的行程（加班拖到末班車的那一天用；機器人的模擬也用同一個）。</summary>
        public static CommuteSchedule ScheduleFor(int day, DepartureData departure, Timetable timetable)
        {
            var data = new CommuteScheduleData
            {
                characterId = CharacterIds.Heroine,
                usualPercent = 100,
                plans =
                {
                    new WeekdayPlan
                    {
                        weekday = GameClock.WeekdayOf(day),
                        absentWeight = 0,
                        periods = { new PeriodWeight { period = departure.period, weight = 1, usualDepartureId = departure.id } },
                    },
                },
            };
            return new CommuteSchedule(data, timetable);
        }
    }

    /// <summary>兩個夜晚的事件畫面上的提示（台詞在 Dialogue/Nights/*.yarn）。</summary>
    public static class NightsTexts
    {
        public const string ElevatorStopped = "（電梯停住了。）";
        public const string ElevatorMovesAgain = "（四十分鐘之後，電梯又動了起來。）";
        public const string LastTrainSleepy = "末班車的車廂，空了一大半。她坐在靠門的位子，頭一點一點的，看起來很累。";

        /// <summary>E5 那一天她早上傳的那一句（取代平常的訊息）。stayedLate：本來是加班的日子，加班拖到末班車。</summary>
        public static string MorningHint(int day, bool stayedLate)
        {
            if (stayedLate)
                return day % 2 == 0 ? "今天的加班，大概會拖到末班車。……好睏。" : "今天又要加班了。看這個樣子，會搭到最後一班。";
            return day % 2 == 0 ? "今天大概要待到末班車了。……好睏。" : "今天要搭最後一班了。眼睛已經快睜不開了。";
        }
    }
}
