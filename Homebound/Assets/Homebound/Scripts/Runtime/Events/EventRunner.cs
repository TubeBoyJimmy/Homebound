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
    /// M4 只能從除錯面板觸發（跳過隨機，其他條件照樣要符合，DESIGN.md §4.4）；M5 的通勤循環會在站與站之間自動挑事件。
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
        };

        GameState _state;

        public DialogueHost Dialogue { get; private set; }
        /// <summary>玩家的意圖路由器（事件需要讓玩家站起來、知道玩家坐在哪裡時用）。</summary>
        public InteractionRouter Router { get; private set; }
        public EventScript ActiveScript { get; private set; }
        /// <summary>最近一次嘗試開始事件的結果（除錯面板顯示）。</summary>
        public string LastMessage { get; private set; } = string.Empty;

        public void Init(GameState state, DialogueHost dialogue, InteractionRouter router)
        {
            _state = state;
            Dialogue = dialogue;
            Router = router;
        }

        public static bool HasScript(string eventId) => Scripts.ContainsKey(eventId);

        /// <summary>現在的情境：時間、地點、她在不在。沒有任何手部或接觸的資料（R12）。</summary>
        public EventContext CurrentContext(string characterId)
        {
            return new EventContext
            {
                Seed = _state.Seed,
                Day = _state.Clock.Day,
                MinuteOfDay = _state.Clock.MinuteOfDay,
                SlotId = "debug",
                LocationId = LocationRoot.Current != null ? LocationRoot.Current.Id : TrainCarLocationId,
                Privacy = LocationRoot.Current != null && LocationRoot.Current.Definition != null
                    ? LocationRoot.Current.Definition.privacy : LocationPrivacy.Public,
                Period = PeriodOf(_state.Clock.MinuteOfDay),
                CharacterPresent = CharacterActor.Find(characterId) != null,
            };
        }

        /// <summary>除錯用：跳過機率，但其他條件（階段、地點、她在不在、只發生一次）照樣要符合。</summary>
        public bool TryStartIgnoringChance(string eventId, out string whyNot)
        {
            whyNot = Check(eventId, out EventDefinition definition, out ScriptEntry script);
            if (whyNot == null)
            {
                definition = _state.Events.SelectIgnoringChance(CurrentContext(definition.characterId), eventId, out whyNot);
                if (definition != null)
                {
                    StartEvent(definition, script.Type);
                    LastMessage = $"開始事件 {eventId}";
                    return true;
                }
            }
            LastMessage = $"不能開始 {eventId}：{whyNot}";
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

        void StartEvent(EventDefinition definition, Type scriptType)
        {
            EventSession session = _state.BeginEvent(definition);
            var go = new GameObject($"Event {session.InstanceId}");
            go.transform.SetParent(transform, false);
            var script = (EventScript)go.AddComponent(scriptType);
            ActiveScript = script;
            script.Begin(this, session);
        }

        internal void OnScriptFinished(EventScript script)
        {
            if (ActiveScript == script) ActiveScript = null;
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
