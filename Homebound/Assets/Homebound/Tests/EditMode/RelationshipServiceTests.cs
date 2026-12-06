using System;
using System.Collections.Generic;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>關係系統（DESIGN.md §2.5）與 R4、R12。</summary>
    public class RelationshipServiceTests
    {
        const string Heroine = CharacterIds.Heroine;
        const ParticipantCondition Awake = ParticipantCondition.Awake;

        GameState _state;
        RelationshipService Rel => _state.Relationships;

        [SetUp]
        public void SetUp()
        {
            _state = new GameState(seed: 42, events: null);
        }

        static ConsentRequestDefinition Milestone(RelationshipStage from, RelationshipStage to, int minimumAffection = 0)
        {
            return new ConsentRequestDefinition
            {
                id = "milestone_" + to,
                minimumStage = from,
                minimumAffection = minimumAffection,
                isMilestone = true,
                milestoneStage = to,
                declineMoods = { Mood.Stressed },
            };
        }

        [Test]
        public void Apply_ClampsTo0And100()
        {
            RelationshipDelta up = Rel.Apply(Heroine, new RelationshipDelta(150, 150, 150), ChangeSource.Debug, "test");
            Assert.AreEqual(100, up.Familiarity);
            RelationshipDelta down = Rel.Apply(Heroine, new RelationshipDelta(-300, -300, -300), ChangeSource.Debug, "test");
            Assert.AreEqual(-100, down.Trust);
            Assert.AreEqual(0, Rel.Get(Heroine).affection);
        }

        [Test]
        public void Apply_RecordsSourceAndReason()
        {
            Rel.Apply(Heroine, new RelationshipDelta(familiarity: 2), ChangeSource.Interaction, "打招呼");
            Assert.AreEqual(1, Rel.Changes.Count);
            Assert.AreEqual(ChangeSource.Interaction, Rel.Changes[0].Source);
            Assert.AreEqual("打招呼", Rel.Changes[0].Reason);
        }

        [Test]
        public void R12_BoundaryViolation_CannotIncreaseAnything()
        {
            Assert.Throws<InvalidOperationException>(() =>
                Rel.Apply(Heroine, new RelationshipDelta(affection: 1), ChangeSource.BoundaryViolation, "不該發生"));
            Assert.Throws<InvalidOperationException>(() =>
                Rel.Apply(Heroine, new RelationshipDelta(familiarity: 1, trust: -10), ChangeSource.BoundaryViolation, "不該發生"));
            Assert.AreEqual(0, Rel.Changes.Count, "被擋下的變化不應留下紀錄");
        }

        [Test]
        public void R12_BoundaryViolation_CanLowerTrust()
        {
            TestUtil.SetValues(_state, Heroine, 0, 0, 50);
            RelationshipDelta applied = Rel.Apply(Heroine,
                new RelationshipDelta(trust: -ContentRules.TrustPenaltyForUninvitedContact),
                ChangeSource.BoundaryViolation, "未經邀請的接觸");
            Assert.AreEqual(-ContentRules.TrustPenaltyForUninvitedContact, applied.Trust);
        }

        [Test]
        public void R4_AcceptedMilestone_AdvancesOneStageAndSignals()
        {
            var changes = new List<StageChange>();
            _state.Signals.RelationshipStageChanged += c => changes.Add(c);

            ConsentResolution r = _state.Consent.PlayerAsks("evt", Milestone(RelationshipStage.Recognized, RelationshipStage.Acquaintance),
                Heroine, Awake, Awake);
            Rel.AdvanceStage(r);

            Assert.AreEqual(RelationshipStage.Acquaintance, Rel.StageOf(Heroine));
            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual(RelationshipStage.Recognized, changes[0].From);
            Assert.AreEqual(RelationshipStage.Acquaintance, changes[0].To);
        }

        [Test]
        public void R4_RefusedMilestone_CannotAdvance()
        {
            ConsentResolution refused = _state.Consent.PlayerAsks("evt",
                Milestone(RelationshipStage.Recognized, RelationshipStage.Acquaintance, minimumAffection: 30),
                Heroine, Awake, Awake);
            Assert.AreEqual(ConsentOutcome.NotYet, refused.Outcome);
            Assert.Throws<InvalidOperationException>(() => Rel.AdvanceStage(refused));
            Assert.AreEqual(RelationshipStage.Recognized, Rel.StageOf(Heroine));
        }

        [Test]
        public void R4_CannotSkipStages()
        {
            ConsentResolution r = _state.Consent.PlayerAsks("evt", Milestone(RelationshipStage.Recognized, RelationshipStage.Chatting),
                Heroine, Awake, Awake);
            Assert.Throws<InvalidOperationException>(() => Rel.AdvanceStage(r));
        }

        [Test]
        public void R4_NonMilestoneConsent_CannotAdvance()
        {
            var plain = new ConsentRequestDefinition { id = "wave_back", declineMoods = { Mood.Stressed } };
            ConsentResolution r = _state.Consent.PlayerAsks("evt", plain, Heroine, Awake, Awake);
            Assert.AreEqual(ConsentOutcome.Accepted, r.Outcome);
            Assert.Throws<InvalidOperationException>(() => Rel.AdvanceStage(r));
        }

        [Test]
        public void R4_GetReturnsACopy_EditingItChangesNothing()
        {
            RelationshipState copy = Rel.Get(Heroine);
            copy.stage = RelationshipStage.Lovers;
            copy.trust = 100;
            copy.flags.Add("hacked");

            RelationshipState real = Rel.Get(Heroine);
            Assert.AreEqual(RelationshipStage.Recognized, real.stage);
            Assert.AreEqual(0, real.trust);
            Assert.IsFalse(Rel.HasFlag(Heroine, "hacked"));
        }

        [Test]
        public void Flags_SetIsIdempotentAndClearRemoves()
        {
            Rel.SetFlag(Heroine, "returned_card");
            Rel.SetFlag(Heroine, "returned_card");
            Assert.AreEqual(1, Rel.Get(Heroine).flags.Count);
            Rel.ClearFlag(Heroine, "returned_card");
            Assert.IsFalse(Rel.HasFlag(Heroine, "returned_card"));
        }
    }
}
