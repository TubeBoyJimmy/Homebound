using System;
using NUnit.Framework;
using Homebound.Core;
using Homebound.Runtime.Save;

namespace Homebound.Tests.EditMode
{
    /// <summary>存檔來回測試：走真正的 JsonUtility 序列化器（DESIGN.md §4.5）。</summary>
    public class SaveRoundTripTests
    {
        const string Heroine = CharacterIds.Heroine;

        [Test]
        public void RoundTrip_PreservesClockRelationshipsFlagsAndHistory()
        {
            var events = new[] { new EventDefinition { id = "dropped_card" } };
            var state = new GameState(98765, events);
            state.Clock.Set(3, 19 * 60 + 12);
            TestUtil.AdvanceTo(state, Heroine, RelationshipStage.Chatting);
            TestUtil.SetValues(state, Heroine, 12, 34, 56);
            state.Relationships.SetMood(Heroine, Mood.Tired);
            state.Relationships.SetFlag(Heroine, "returned_card");
            state.Relationships.SetFlag(Heroine, "shared_umbrella");
            state.Events.MarkFired(events[0], 2);

            var serializer = new JsonSaveSerializer();
            string json = serializer.Serialize(state.Capture());
            GameState restored = GameState.Restore(serializer.Deserialize(json), events);

            Assert.AreEqual(98765, restored.Seed);
            Assert.AreEqual(3, restored.Clock.Day);
            Assert.AreEqual(19 * 60 + 12, restored.Clock.MinuteOfDay);

            RelationshipState r = restored.Relationships.Get(Heroine);
            Assert.AreEqual(RelationshipStage.Chatting, r.stage);
            Assert.AreEqual(12, r.familiarity);
            Assert.AreEqual(34, r.affection);
            Assert.AreEqual(56, r.trust);
            Assert.AreEqual(Mood.Tired, r.mood);
            CollectionAssert.AreEqual(new[] { "returned_card", "shared_umbrella" }, r.flags);

            Assert.AreEqual(1, restored.Events.History.Count);
            Assert.AreEqual("dropped_card", restored.Events.History[0].eventId);
            Assert.AreEqual(2, restored.Events.History[0].day);

            Assert.AreEqual(json, serializer.Serialize(restored.Capture()), "讀回來再存一次，內容應該完全相同");
        }

        [Test]
        public void Deserialize_NewerVersion_IsRejected()
        {
            var serializer = new JsonSaveSerializer();
            string json = serializer.Serialize(new SaveData { version = SaveData.CurrentVersion + 1 });
            Assert.Throws<NotSupportedException>(() => serializer.Deserialize(json));
        }

        [Test]
        public void Deserialize_EmptyText_IsRejected()
        {
            Assert.Throws<ArgumentException>(() => new JsonSaveSerializer().Deserialize("  "));
        }
    }
}
