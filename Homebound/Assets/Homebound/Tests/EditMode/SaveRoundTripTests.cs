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
            // 第 2 版多存的：戒心和躲你、手機的訊息和通勤筆記、路線（結局）
            state.Relationships.Apply(Heroine, new RelationshipDelta(trust: -ContentRules.TrustPenaltyForUninvitedContact),
                ChangeSource.BoundaryViolation, "測試：未經邀請的接觸");
            Assert.AreEqual(Ending.None, state.Route.EndDay(Heroine, 2));
            state.Phone.AddMessage(2, Heroine, "今天應該可以準時下班。");
            state.Phone.RecordRide(1, "ontime_1840", true);
            state.Phone.RecordRide(2, "overtime_2115", false);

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
            Assert.AreEqual(56 - ContentRules.TrustPenaltyForUninvitedContact, r.trust);
            Assert.AreEqual(Mood.Tired, r.mood);
            Assert.AreEqual(ContentRules.TrustPenaltyForUninvitedContact, r.wariness);
            Assert.AreEqual(1, r.strikes);
            Assert.AreEqual(restored.Route.Settings.firstAvoidDays, r.avoidDaysLeft);
            Assert.AreEqual(Avoidance.OtherCar, restored.Route.AvoidanceOf(Heroine), "讀檔之後她還在躲");
            Assert.AreEqual(1, restored.Phone.Messages.Count);
            Assert.AreEqual("今天應該可以準時下班。", restored.Phone.Messages[0].text);
            Assert.AreEqual(2, restored.Phone.Rides.Count);
            Assert.IsTrue(restored.Phone.Rides[0].met);
            Assert.AreEqual(Ending.None, restored.Route.Ending);
            CollectionAssert.AreEqual(new[] { "returned_card", "shared_umbrella" }, r.flags);

            Assert.AreEqual(1, restored.Events.History.Count);
            Assert.AreEqual("dropped_card", restored.Events.History[0].eventId);
            Assert.AreEqual(2, restored.Events.History[0].day);

            Assert.AreEqual(json, serializer.Serialize(restored.Capture()), "讀回來再存一次，內容應該完全相同");
        }

        /// <summary>
        /// 第 1 版的存檔（2026-12-09 改格式之前，用當時的程式實際存出來的內容）：讀得進來、升級成目前的版本，
        /// 新的欄位都是「還沒發生」。
        /// </summary>
        const string Version1Save = @"{
    ""version"": 1,
    ""seed"": 20261205,
    ""day"": 9,
    ""minuteOfDay"": 1050,
    ""relationships"": [
        {
            ""characterId"": ""heroine"",
            ""familiarity"": 7,
            ""affection"": 4,
            ""trust"": 3,
            ""mood"": 2,
            ""stage"": 1,
            ""flags"": [
                ""e1_badge_returned""
            ]
        }
    ],
    ""firedEvents"": [
        {
            ""eventId"": ""E1_dropped_badge"",
            ""day"": 1
        },
        {
            ""eventId"": ""E10_platform_meet"",
            ""day"": 8
        }
    ]
}";

        [Test]
        public void Deserialize_Version1Save_UpgradesWithDefaults()
        {
            SaveData data = new JsonSaveSerializer().Deserialize(Version1Save);
            Assert.AreEqual(SaveData.CurrentVersion, data.version);
            Assert.IsNotNull(data.route);
            Assert.AreEqual((int)Ending.None, data.route.ending);
            Assert.AreEqual(-1, data.route.endingDay);
            Assert.AreEqual(-1, data.route.loversSinceDay);
            Assert.IsNotNull(data.phoneMessages);
            Assert.IsEmpty(data.phoneMessages);
            Assert.IsNotNull(data.rides);
            Assert.IsEmpty(data.rides);

            var events = new[] { new EventDefinition { id = "E1_dropped_badge" }, new EventDefinition { id = "E10_platform_meet" } };
            GameState state = GameState.Restore(data, events);
            Assert.AreEqual(20261205, state.Seed);
            Assert.AreEqual(9, state.Clock.Day);
            Assert.AreEqual(1050, state.Clock.MinuteOfDay);
            RelationshipState r = state.Relationships.Get(Heroine);
            Assert.AreEqual(RelationshipStage.Acquaintance, r.stage);
            Assert.AreEqual(7, r.familiarity);
            Assert.AreEqual(4, r.affection);
            Assert.AreEqual(3, r.trust);
            Assert.AreEqual(Mood.Tired, r.mood);
            CollectionAssert.AreEqual(new[] { "e1_badge_returned" }, r.flags);
            Assert.AreEqual(0, r.wariness);
            Assert.AreEqual(0, r.strikes);
            Assert.AreEqual(0, r.avoidDaysLeft);
            Assert.AreEqual(2, state.Events.History.Count);
            Assert.AreEqual(Ending.None, state.Route.Ending);
            Assert.AreEqual(-1, state.Route.LoversSinceDay);
            Assert.AreEqual(Avoidance.None, state.Route.AvoidanceOf(Heroine));
            Assert.IsEmpty(state.Phone.Messages);
            Assert.IsEmpty(state.Phone.Rides);
            Assert.IsNull(state.Company.Current, "同行不存檔");
        }

        [Test]
        public void Save_DoesNotKeepTheCompanionPlan()
        {
            var goOut = new ConsentRequestDefinition { id = "go_out", declineMoods = { Mood.Tired }, companionDestination = "cafe" };
            var invite = new EventDefinition { id = "invite" };
            var state = new GameState(3, new[] { invite }, new[] { goOut });
            state.Relationships.SetMood(Heroine, Mood.Neutral);
            EventSession session = state.BeginEvent(invite, 0);
            Assert.IsTrue(session.Ask("go_out").IsAccepted);
            session.End();
            Assert.IsNotNull(state.Company.Current);

            var serializer = new JsonSaveSerializer();
            string json = serializer.Serialize(state.Capture());
            StringAssert.DoesNotContain("cafe", json, "同行只在當天有效，不寫進存檔（R11）");
            GameState restored = GameState.Restore(serializer.Deserialize(json), new[] { invite }, new[] { goOut });
            Assert.IsNull(restored.Company.Current);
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
