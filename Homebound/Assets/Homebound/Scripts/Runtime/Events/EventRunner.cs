using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Dialogue;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// 事件執行器：用事件導演判斷條件、建立事件（<see cref="GameState.BeginEvent"/>）、交給事件腳本，結束時收尾。
    /// 除錯面板可以跳過隨機觸發（其他條件照樣要符合，DESIGN.md §4.4）；通勤循環在月台和站與站之間照機率自動挑事件。
    /// </summary>
    public sealed class EventRunner : MonoBehaviour
    {
        /// <summary>車廂這個地點的 id（M5 有地點定義檔後改由地點系統提供）。</summary>
        public const string TrainCarLocationId = "train_car";

        /// <summary>一個事件腳本，以及開始前要先符合的場景條件（例如「你要坐著」）；條件不合時回傳原因。</summary>
        sealed class ScriptEntry
        {
            public Type Type;
            public Func<EventRunner, string> WhyNotNow = _ => null;
        }

        /// <summary>事件 id → 事件腳本。之後的事件在這裡加一筆。</summary>
        static readonly Dictionary<string, ScriptEntry> Scripts = new Dictionary<string, ScriptEntry>
        {
            { E1DroppedBadge.EventId, new ScriptEntry { Type = typeof(E1DroppedBadge) } },
            { E2GiveUpSeat.EventId, new ScriptEntry { Type = typeof(E2GiveUpSeat), WhyNotNow = E2GiveUpSeat.WhyNotNow } },
            { E10PlatformMeet.EventId, new ScriptEntry { Type = typeof(E10PlatformMeet), WhyNotNow = DialogueEvent.HeroineMustBePresent } },
            { E4OvertimeMeet.EventId, new ScriptEntry { Type = typeof(E4OvertimeMeet), WhyNotNow = DialogueEvent.HeroineMustBePresent } },
            { E8ExchangeContacts.EventId, new ScriptEntry { Type = typeof(E8ExchangeContacts), WhyNotNow = E8ExchangeContacts.WhyNotNow } },
            { E11AfterWorkInvite.EventId, new ScriptEntry { Type = typeof(E11AfterWorkInvite), WhyNotNow = DialogueEvent.HeroineMustBePresent } },
            { E12CafeDate.EventId, new ScriptEntry { Type = typeof(E12CafeDate), WhyNotNow = DialogueEvent.HeroineMustBePresent } },
            { E9Farewell.EventId, new ScriptEntry { Type = typeof(E9Farewell), WhyNotNow = DialogueEvent.HeroineMustBePresent } },
            { E13Visit.EventId, new ScriptEntry { Type = typeof(E13Visit), WhyNotNow = DialogueEvent.HeroineMustBePresent } },
            { E14BarShift.EventId, new ScriptEntry { Type = typeof(E14BarShift), WhyNotNow = E14BarShift.WhyNotNow } },
            { E15ParkDate.EventId, new ScriptEntry { Type = typeof(E15ParkDate), WhyNotNow = DialogueEvent.HeroineMustBePresent } },
            { E16AquariumDate.EventId, new ScriptEntry { Type = typeof(E16AquariumDate), WhyNotNow = DialogueEvent.HeroineMustBePresent } },
            { E17RestaurantDate.EventId, new ScriptEntry { Type = typeof(E17RestaurantDate), WhyNotNow = DialogueEvent.HeroineMustBePresent } },
            { E18CinemaDate.EventId, new ScriptEntry { Type = typeof(E18CinemaDate), WhyNotNow = DialogueEvent.HeroineMustBePresent } },
            { TrainChat.EventId, new ScriptEntry { Type = typeof(TrainChat), WhyNotNow = TrainChat.WhyNotNow } },
            // 第八批 W4-B（nights）：末班車睡過頭（她問能不能靠一下）、電梯受困
            { E5LastTrain.EventId, new ScriptEntry { Type = typeof(E5LastTrain), WhyNotNow = E5LastTrain.WhyNotNow } },
            { E6StuckElevator.EventId, new ScriptEntry { Type = typeof(E6StuckElevator), WhyNotNow = E6StuckElevator.WhyNotNow } },
        };

        GameState _state;

        /// <summary>遊戲狀態（事件腳本的場景條件要讀關係、她的事時用）。</summary>
        public GameState State => _state;
        public DialogueHost Dialogue { get; private set; }
        /// <summary>玩家的意圖路由器（事件需要讓玩家站起來、知道玩家坐在哪裡時用）。</summary>
        public InteractionRouter Router { get; private set; }
        public EventScript ActiveScript { get; private set; }
        /// <summary>最近一次嘗試開始事件的結果（除錯面板顯示）。</summary>
        public string LastMessage { get; private set; } = string.Empty;

        /// <summary>
        /// 通勤中（月台、車上）時，事件的「今天」和時段照出發的班次（末班車過了午夜也不變），不看時鐘。
        /// 由通勤循環設定；沒有在通勤時回傳 null，改用時鐘（沙盒模式）。除錯觸發也照這個，所以 E4 這種限定時段的事件
        /// 在加班的班次上按得出來。
        /// </summary>
        public Func<(int day, DeparturePeriod period)?> CommuteDay { get; set; }

        /// <summary>
        /// 這個角色現在是不是睡著了（第八批 W4-A：她在車上睡著的那一趟，由通勤流程設定）。睡著的時候開始的任何事件，她的狀態一開始就是「睡著」：
        /// 同意閘門關閉，問什麼都是「無法詢問」（R8 的保險）。沒有設定時一律當成醒著（和以前一樣）。
        /// </summary>
        public Func<string, bool> IsAsleep { get; set; }

        /// <summary>事件用的「今天」：通勤中是出發那天（末班車過了午夜也不變），其他時候是時鐘的日期。同行（Company）也用這個日子。</summary>
        public int Today
        {
            get
            {
                (int day, DeparturePeriod period)? commute = CommuteDay?.Invoke();
                return commute.HasValue ? commute.Value.day : (_state != null ? _state.Clock.Day : 0);
            }
        }

        public void Init(GameState state, DialogueHost dialogue, InteractionRouter router)
        {
            _state = state;
            Dialogue = dialogue;
            Router = router;
            // 對話腳本的 period()：通勤中照出發的班次，其他時候照時鐘
            if (dialogue != null) dialogue.PeriodProvider = () => CurrentContext(CharacterIds.Heroine).Period;
            // 話題的選單（第八批）：這個事件在哪裡聊（月台、加班巧遇、車上、約會）
            if (dialogue != null) dialogue.TopicPlaceProvider = StoryHooks.PlaceFor;
        }

        /// <summary>
        /// 車上聊天（第八批）：準心對著她按 E 時由通勤流程呼叫。可以聊時開始（不經過機率，也不在內容清單：定義在 <see cref="TrainChat"/>），
        /// 不行時回傳 false 和原因。
        /// </summary>
        public bool TryStartTrainChat(out string whyNot)
        {
            whyNot = TrainChat.WhyNotNow(this);
            if (whyNot != null)
            {
                LastMessage = $"不能開始 {TrainChat.EventId}：{whyNot}";
                return false;
            }
            StartEvent(TrainChat.Definition, typeof(TrainChat), Today);
            LastMessage = $"開始事件 {TrainChat.EventId}";
            return true;
        }

        /// <summary>
        /// 程式裡定義的事件（第八批第三波：約會時做的一件事、星期六到了去處、手機傳訊息約她、日曆上的日子）：不經過機率，也不在內容清單。
        /// 事件導演的條件（地點的隱私、她在不在、階段、冷卻）照樣要符合，再加上 whyNot 自己的場景條件；不行時回傳 false 和原因。
        /// </summary>
        public bool TryStartScripted(EventDefinition definition, Type scriptType, Func<EventRunner, string> whyNot, out string why)
        {
            why = null;
            if (definition == null || scriptType == null || !typeof(EventScript).IsAssignableFrom(scriptType)) why = "沒有事件的定義或腳本";
            else if (_state == null) why = "遊戲狀態還沒建立";
            else if (_state.ActiveEvent != null) why = $"事件 {_state.ActiveEvent.InstanceId} 還沒結束";
            else if (Dialogue == null || !Dialogue.HasProject) why = "沒有對話專案";
            else why = whyNot?.Invoke(this) ?? _state.Events.WhyNotEligible(definition, CurrentContext(definition.characterId));
            if (why != null)
            {
                LastMessage = $"不能開始 {definition?.id}：{why}";
                return false;
            }
            StartEvent(definition, scriptType, Today);
            LastMessage = $"開始事件 {definition.id}";
            return true;
        }

        public static bool HasScript(string eventId) => Scripts.ContainsKey(eventId);

        /// <summary>現在的情境：時間、地點、她在不在。沒有任何手部或接觸的資料（R12）。</summary>
        public EventContext CurrentContext(string characterId)
        {
            (int day, DeparturePeriod period)? commute = CommuteDay?.Invoke();
            return commute.HasValue
                ? BuildContext(characterId, "debug", commute.Value.day, commute.Value.period)
                : BuildContext(characterId, "debug", _state.Clock.Day, PeriodOf(_state.Clock.MinuteOfDay));
        }

        /// <summary>
        /// 通勤時（月台、兩站之間）：用事件導演的正式挑選（照機率），只考慮 allowed 接受的事件（通勤循環的自動事件清單）。
        /// day、period 是通勤固定的「出發那天」和時段（末班車過了午夜也不變）。回傳有沒有開始事件。
        /// </summary>
        public bool TrySelectAndStart(string slotId, int day, DeparturePeriod period, Func<string, bool> allowed, out string message)
        {
            message = null;
            if (_state == null) message = "遊戲狀態還沒建立";
            else if (_state.ActiveEvent != null) message = $"事件 {_state.ActiveEvent.InstanceId} 還沒結束";
            else if (Dialogue == null || !Dialogue.HasProject) message = "沒有對話專案";
            if (message != null) return false;

            EventContext context = BuildContext(CharacterIds.Heroine, slotId, day, period);
            EventDefinition chosen = _state.Events.Select(context, e =>
                (allowed == null || allowed(e.id)) && Scripts.TryGetValue(e.id, out ScriptEntry s) && s.WhyNotNow(this) == null);
            if (chosen == null)
            {
                message = $"{slotId}：沒有事件";
                return false;
            }
            StartEvent(chosen, Scripts[chosen.id].Type, day);
            LastMessage = message = $"開始事件 {chosen.id}（{slotId}）";
            return true;
        }

        EventContext BuildContext(string characterId, string slotId, int day, DeparturePeriod period)
        {
            return new EventContext
            {
                Seed = _state.Seed,
                Day = day,
                MinuteOfDay = _state.Clock.MinuteOfDay,
                SlotId = slotId,
                LocationId = LocationRoot.Current != null ? LocationRoot.Current.Id : TrainCarLocationId,
                Privacy = LocationRoot.Current != null && LocationRoot.Current.Definition != null
                    ? LocationRoot.Current.Definition.privacy : LocationPrivacy.Public,
                Period = period,
                CharacterPresent = CharacterActor.Find(characterId) != null,
            };
        }

        /// <summary>除錯用：跳過機率，但其他條件（階段、地點、她在不在、只發生一次）照樣要符合。</summary>
        public bool TryStartIgnoringChance(string eventId, out string whyNot)
        {
            whyNot = Check(eventId, out EventDefinition definition, out ScriptEntry script);
            if (whyNot == null)
            {
                EventContext context = CurrentContext(definition.characterId);
                definition = _state.Events.SelectIgnoringChance(context, eventId, out whyNot);
                if (definition != null)
                {
                    StartEvent(definition, script.Type, context.Day);
                    LastMessage = $"開始事件 {eventId}";
                    return true;
                }
            }
            LastMessage = $"不能開始 {eventId}：{whyNot}";
            return false;
        }

        /// <summary>
        /// 除錯面板 F11：eventIds 裡在這裡、現在能發生的事件，挑優先度最高的一個開始（跳過機率）。
        /// 都不能開始時回傳 false，<see cref="LastMessage"/> 列出每個事件的原因。
        /// </summary>
        public bool TryStartAnyIgnoringChance(ICollection<string> eventIds)
        {
            if (_state == null || eventIds == null)
            {
                LastMessage = "遊戲狀態還沒建立";
                return false;
            }
            var reasons = new List<string>();
            foreach (EventDefinition e in _state.Events.Events) // 事件導演已經照優先度排好
            {
                if (!eventIds.Contains(e.id)) continue;
                if (TryStartIgnoringChance(e.id, out string whyNot)) return true;
                reasons.Add($"{e.id}：{whyNot}");
            }
            LastMessage = reasons.Count == 0 ? "內容清單裡沒有這些事件" : "都不能開始。" + string.Join("；", reasons);
            return false;
        }

        string Check(string eventId, out EventDefinition definition, out ScriptEntry script)
        {
            definition = null;
            script = null;
            if (_state == null) return "遊戲狀態還沒建立";
            if (_state.ActiveEvent != null) return $"事件 {_state.ActiveEvent.InstanceId} 還沒結束";
            if (Dialogue == null || !Dialogue.HasProject) return "沒有對話專案";
            definition = _state.Events.Events.FirstOrDefault(e => e.id == eventId);
            if (definition == null) return "內容清單裡沒有這個事件";
            if (!Scripts.TryGetValue(eventId, out script)) return "這個事件還沒有事件腳本";
            return script.WhyNotNow(this);
        }

        void StartEvent(EventDefinition definition, Type scriptType, int? day = null)
        {
            EventSession session = _state.BeginEvent(definition, day);
            if (IsAsleep != null && IsAsleep(definition.characterId)) session.CharacterCondition = ParticipantCondition.Asleep;
            var go = new GameObject($"Event {session.InstanceId}");
            go.transform.SetParent(transform, false);
            var script = (EventScript)go.AddComponent(scriptType);
            ActiveScript = script;
            script.Begin(this, session);
        }

        internal void OnScriptFinished(EventScript script)
        {
            if (ActiveScript == script) ActiveScript = null;
            if (isActiveAndEnabled) StartCoroutine(RestFaceAfterEvent());
        }

        /// <summary>事件結束之後過多久，她的表情回到平常（秒）。</summary>
        public const float RestFaceDelaySeconds = 1.2f;

        int _restFaceSerial;

        /// <summary>
        /// 事件結束之後，她的表情慢慢回到平常：對話裡最後一個 &lt;&lt;face&gt;&gt; 不會一直留在臉上
        /// （例如笑著說完再見，之後一路閉著眼睛笑；或帶著上一個事件的笑臉困在電梯裡）。
        /// 等一小段時間才換：緊接著開始的下一個事件會自己設表情，那時這裡就不動。
        /// 不動的情況：她睡著（眼睛閉著的那一段由日常那邊管）、她正因為你靠太近而不舒服
        /// （R13 的表情由 PersonalSpaceMonitor 管：皺眉，或強度不到 1 的難過）。
        /// </summary>
        System.Collections.IEnumerator RestFaceAfterEvent()
        {
            int serial = ++_restFaceSerial;
            yield return new WaitForSeconds(RestFaceDelaySeconds);
            if (serial != _restFaceSerial || ActiveScript != null) yield break;
            if (Dialogue != null && Dialogue.IsRunning) yield break;
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her == null || her.Face == null) yield break;
            if (her.Blink != null && her.Blink.HoldClosed) yield break;
            CharacterFace face = her.Face;
            if (face.Current == FaceExpression.Neutral) yield break;
            bool uncomfortable = face.Current == FaceExpression.Angry || (face.Current == FaceExpression.Sad && face.CurrentWeight < 0.99f);
            if (uncomfortable) yield break;
            face.SetExpression(FaceExpression.Neutral);
        }

        /// <summary>下班時段（DESIGN.md §2.3）。M5 改由班表決定。</summary>
        public static DeparturePeriod PeriodOf(int minuteOfDay)
        {
            if (minuteOfDay < 20 * 60) return DeparturePeriod.OnTime;
            if (minuteOfDay < 23 * 60) return DeparturePeriod.Overtime;
            return DeparturePeriod.LastTrain;
        }
    }
}
