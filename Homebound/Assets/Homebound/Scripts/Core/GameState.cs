using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 遊戲狀態的總入口：持有時間、訊號、關係、同意閘門、事件導演，並負責存檔與讀檔。
    /// Runtime 的 GameRoot 會建立一個，再把它交給各個系統。
    /// </summary>
    public sealed class GameState
    {
        public int Seed { get; }
        public GameClock Clock { get; }
        public Signals Signals { get; }
        public RelationshipService Relationships { get; }
        public ConsentGate Consent { get; }
        public EventDirector Events { get; }

        public GameState(int seed, IEnumerable<EventDefinition> events)
        {
            Seed = seed;
            Clock = new GameClock();
            Signals = new Signals();
            Relationships = new RelationshipService(Signals);
            Consent = new ConsentGate(Relationships, Signals);
            Events = new EventDirector(events, Relationships);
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
            };
        }

        public static GameState Restore(SaveData data, IEnumerable<EventDefinition> events)
        {
            data = SaveMigrator.Upgrade(data ?? throw new ArgumentNullException(nameof(data)));
            var state = new GameState(data.seed, events);
            state.Clock.Set(data.day, data.minuteOfDay);
            state.Relationships.Restore(data.relationships);
            state.Events.RestoreHistory(data.firedEvents);
            return state;
        }
    }
}
