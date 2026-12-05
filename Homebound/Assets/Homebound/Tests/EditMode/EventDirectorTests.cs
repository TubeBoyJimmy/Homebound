using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>事件導演（DESIGN.md §4.3）與 R12 的結構保證。</summary>
    public class EventDirectorTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string TrainCar = "train_car";

        static EventContext Context(int day = 0, string slot = "seg1", string location = TrainCar,
            DeparturePeriod period = DeparturePeriod.OnTime, bool present = true,
            LocationPrivacy privacy = LocationPrivacy.Public)
        {
            return new EventContext
            {
                Seed = 777,
                Day = day,
                SlotId = slot,
                LocationId = location,
                Period = period,
                CharacterPresent = present,
                Privacy = privacy,
            };
        }

        static GameState WithEvents(params EventDefinition[] events)
        {
            return new GameState(seed: 777, events: events);
        }

        [Test]
        public void Select_RequiresLocationPeriodAndPresence()
        {
            var e = new EventDefinition
            {
                id = "dropped_card",
                locationIds = { TrainCar },
                periods = { DeparturePeriod.OnTime },
            };
            EventDirector director = WithEvents(e).Events;

            Assert.AreSame(e, director.Select(Context()));
            Assert.IsNull(director.Select(Context(location: "platform")));
            Assert.IsNull(director.Select(Context(period: DeparturePeriod.Overtime)));
            Assert.IsNull(director.Select(Context(present: false)));
        }

        [Test]
        public void Select_RespectsStageRange()
        {
            var e = new EventDefinition { id = "small_talk", minimumStage = RelationshipStage.Chatting };
            GameState state = WithEvents(e);

            Assert.IsNull(state.Events.Select(Context()));
            TestUtil.AdvanceTo(state, Heroine, RelationshipStage.Chatting);
            Assert.AreSame(e, state.Events.Select(Context()));
        }

        [Test]
        public void Select_HigherPriorityFirst()
        {
            var low = new EventDefinition { id = "a_low", priority = 0 };
            var high = new EventDefinition { id = "z_high", priority = 10 };
            Assert.AreSame(high, WithEvents(low, high).Events.Select(Context()));
        }

        [Test]
        public void Select_SameSeedDaySlot_GivesSameResult()
        {
            var e = new EventDefinition { id = "maybe", chance = 0.5 };
            EventDirector a = WithEvents(e).Events;
            EventDirector b = WithEvents(new EventDefinition { id = "maybe", chance = 0.5 }).Events;
            for (int day = 0; day < 50; day++)
                Assert.AreEqual(a.Select(Context(day)) != null, b.Select(Context(day)) != null, $"第 {day} 天結果不同");
        }

        [Test]
        public void Select_ChanceGivesAMixAcrossDays()
        {
            EventDirector director = WithEvents(new EventDefinition { id = "maybe", chance = 0.5 }).Events;
            int fired = Enumerable.Range(0, 400).Count(day => director.Select(Context(day)) != null);
            Assert.That(fired, Is.InRange(140, 260), "機率 0.5 在 400 天內應該大約一半會發生");
        }

        [Test]
        public void Select_CooldownAndOncePerSave()
        {
            var cooled = new EventDefinition { id = "umbrella", cooldownDays = 3 };
            var once = new EventDefinition { id = "exchange_contacts", oncePerSave = true };

            EventDirector cd = WithEvents(cooled).Events;
            cd.MarkFired(cooled, 10);
            Assert.IsNull(cd.Select(Context(12)), "冷卻中");
            Assert.AreSame(cooled, cd.Select(Context(13)), "冷卻結束");

            EventDirector o = WithEvents(once).Events;
            o.MarkFired(once, 1);
            Assert.IsNull(o.Select(Context(100)), "只能發生一次");
        }

        [Test]
        public void Select_PrivacyRequirement()
        {
            var privateOnly = new EventDefinition { id = "private_scene", requiredPrivacy = PrivacyRequirement.PrivateOnly };
            EventDirector director = WithEvents(privateOnly).Events;
            Assert.IsNull(director.Select(Context(privacy: LocationPrivacy.Public)));
            Assert.AreSame(privateOnly, director.Select(Context(privacy: LocationPrivacy.Private)));
        }

        [Test]
        public void Select_RequiredAndForbiddenFlags()
        {
            var e = new EventDefinition { id = "thanks", requiredFlags = { "returned_card" }, forbiddenFlags = { "thanked" } };
            GameState state = WithEvents(e);
            Assert.IsNull(state.Events.Select(Context()));
            state.Relationships.SetFlag(Heroine, "returned_card");
            Assert.AreSame(e, state.Events.Select(Context()));
            state.Relationships.SetFlag(Heroine, "thanked");
            Assert.IsNull(state.Events.Select(Context()));
        }

        [Test]
        public void SelectIgnoringChance_SkipsOnlyTheRoll()
        {
            var never = new EventDefinition { id = "rare", chance = 0.0, minimumStage = RelationshipStage.Acquaintance };
            GameState state = WithEvents(never);

            Assert.IsNull(state.Events.SelectIgnoringChance(Context(), "rare", out string whyNot));
            Assert.AreEqual("關係階段太低", whyNot, "除錯觸發也不能跳過條件");

            TestUtil.AdvanceTo(state, Heroine, RelationshipStage.Acquaintance);
            Assert.IsNull(state.Events.Select(Context()), "正常挑選時機率 0 不會發生");
            Assert.AreSame(never, state.Events.SelectIgnoringChance(Context(), "rare", out whyNot));
            Assert.IsNull(whyNot);
        }

        [Test]
        public void R12_EventInputsContainNoContactData()
        {
            string[] forbidden = { "contact", "touch", "collision", "collider", "hand" };
            foreach (Type type in new[] { typeof(EventDefinition), typeof(EventContext) })
            {
                var members = type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .Where(m => m.MemberType == MemberTypes.Field || m.MemberType == MemberTypes.Property)
                    .Select(m => m.Name.ToLowerInvariant());
                foreach (string name in members)
                    foreach (string word in forbidden)
                        Assert.IsFalse(name.Contains(word), $"R12：{type.Name}.{name} 看起來是接觸資料，事件不能由接觸觸發");
            }
        }

        [Test]
        public void Validate_RejectsBadDefinitions()
        {
            Assert.Throws<ArgumentException>(() => WithEvents(new EventDefinition { id = "dup" }, new EventDefinition { id = "dup" }));
            Assert.Throws<ArgumentException>(() => WithEvents(new EventDefinition { id = "bad_chance", chance = 2.0 }));
            Assert.Throws<ArgumentException>(() => WithEvents(new EventDefinition
            {
                id = "bad_range",
                minimumStage = RelationshipStage.Lovers,
                maximumStage = RelationshipStage.Chatting,
            }));
            Assert.Throws<ArgumentException>(() => WithEvents(new EventDefinition { id = "player_event", characterId = CharacterIds.Player }));
        }
    }
}
