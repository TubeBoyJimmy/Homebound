using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 遊戲狀態的總入口：持有時間、訊號、關係、同意閘門、同意請求清單、事件導演、同行、路線、手機、她的事（第八批），並負責存檔與讀檔。
    /// Runtime 的 GameRoot 會建立一個，再把它交給各個系統。
    /// </summary>
    public sealed class GameState
    {
        int _eventSequence;

        public int Seed { get; }
        public GameClock Clock { get; }
        public Signals Signals { get; }
        public RelationshipService Relationships { get; }
        public ConsentGate Consent { get; }
        public ConsentCatalog ConsentRequests { get; }
        public EventDirector Events { get; }
        /// <summary>正在進行的事件（同一時間只有一個）；沒有時是 null。</summary>
        public EventSession ActiveEvent { get; private set; }
        /// <summary>她今天拒絕過哪些事（R10：同一天又問一次算白目）。不存檔。</summary>
        public SameDayRefusals Refusals { get; } = new SameDayRefusals();
        /// <summary>同行：她今天答應和你一起去哪裡（M5 第四批）。不存檔。</summary>
        public Company Company { get; } = new Company();
        /// <summary>路線：戒心與躲你、期限、結局（M5 第四批）。</summary>
        public RouteDirector Route { get; }
        /// <summary>手機：訊息、通勤筆記（M5 第四批）。</summary>
        public PhoneLog Phone { get; } = new PhoneLog();
        /// <summary>
        /// 她的事、話題、錢、約會的評分、禮物、回憶、里程碑多出來的條件（第八批）。資料（<see cref="StoryCatalog"/>）沒有給時是空的：
        /// 遊戲照第七批的規則走（里程碑多出來的條件不算）。
        /// </summary>
        public StoryState Story { get; }
        /// <summary>收藏（collect1）：拿到的、婉拒的、她提過的。不碰任何數值、不是回憶（設計 tools-collect/results/collection-design.md 第 9 節）。</summary>
        public CollectionState Collection { get; } = new CollectionState();
        /// <summary>男主角（你）在存檔裡的部分：年齡（collect1 先留位置）。</summary>
        public ProtagonistState Protagonist { get; } = new ProtagonistState();

        public GameState(int seed, IEnumerable<EventDefinition> events, IEnumerable<ConsentRequestDefinition> consentRequests = null,
            RouteSettings routeSettings = null, StoryCatalog story = null, StoryRules storyRules = null)
        {
            Seed = seed;
            Clock = new GameClock();
            Signals = new Signals();
            Relationships = new RelationshipService(Signals);
            Consent = new ConsentGate(Relationships, Signals);
            ConsentRequests = new ConsentCatalog(consentRequests);
            Events = new EventDirector(events, Relationships);
            Route = new RouteDirector(Relationships, routeSettings);
            Story = new StoryState(seed, Relationships, story, storyRules);
        }

        /// <summary>
        /// 開始一個事件：記下發生紀錄（冷卻、只發生一次），建立這一次的事件 id。
        /// 條件要先用 <see cref="EventDirector"/> 判斷過；同一時間只能有一個事件。
        /// </summary>
        /// <param name="day">記在發生紀錄上的「第幾天」；沒給就用時鐘的日期。通勤時用出發那天（末班車過了午夜也還算出發那天）。</param>
        public EventSession BeginEvent(EventDefinition definition, int? day = null)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (ActiveEvent != null) throw new InvalidOperationException($"事件 {ActiveEvent.InstanceId} 還沒結束。");
            int firedDay = day ?? Clock.Day;
            Events.MarkFired(definition, firedDay);
            string instanceId = $"{definition.id}@d{firedDay}#{++_eventSequence}";
            ActiveEvent = new EventSession(this, definition.id, instanceId, definition.characterId, firedDay, OnEventEnded);
            return ActiveEvent;
        }

        void OnEventEnded(EventSession session)
        {
            if (ActiveEvent == session) ActiveEvent = null;
        }

        public SaveData Capture()
        {
            return new SaveData
            {
                seed = Seed,
                day = Clock.Day,
                minuteOfDay = Clock.MinuteOfDay,
                relationships = Relationships.Capture(),
                firedEvents = Events.CaptureHistory(),
                route = Route.Capture(),
                phoneMessages = Phone.CaptureMessages(),
                rides = Phone.CaptureRides(),
                story = Story.Capture(),
                dialogueCounters = CaptureDialogueCounters(),
                collection = Collection.Capture(),
                protagonist = Protagonist.Capture(),
            };
        }

        /// <summary>對話裡每個節點走過幾次（Runtime 的對話系統在每段對話結束時更新；Core 只負責帶著它存檔、讀檔）。</summary>
        public List<DialogueCounter> DialogueCounters { get; } = new List<DialogueCounter>();

        List<DialogueCounter> CaptureDialogueCounters()
        {
            var copy = new List<DialogueCounter>(DialogueCounters.Count);
            foreach (DialogueCounter counter in DialogueCounters)
                if (counter != null) copy.Add(new DialogueCounter { name = counter.name, count = counter.count });
            return copy;
        }

        public static GameState Restore(SaveData data, IEnumerable<EventDefinition> events,
            IEnumerable<ConsentRequestDefinition> consentRequests = null, RouteSettings routeSettings = null,
            StoryCatalog story = null, StoryRules storyRules = null)
        {
            data = SaveMigrator.Upgrade(data ?? throw new ArgumentNullException(nameof(data)));
            var state = new GameState(data.seed, events, consentRequests, routeSettings, story, storyRules);
            state.Clock.Set(data.day, data.minuteOfDay);
            state.Relationships.Restore(data.relationships);
            state.Events.RestoreHistory(data.firedEvents);
            state.Route.Restore(data.route);
            state.Phone.Restore(data.phoneMessages, data.rides);
            state.Story.Restore(data.story);
            state.Collection.Restore(data.collection);
            state.Protagonist.Restore(data.protagonist);
            if (data.dialogueCounters != null)
                foreach (DialogueCounter counter in data.dialogueCounters)
                    if (counter != null && !string.IsNullOrEmpty(counter.name)) state.DialogueCounters.Add(new DialogueCounter { name = counter.name, count = counter.count });
            return state;
        }
    }
}
