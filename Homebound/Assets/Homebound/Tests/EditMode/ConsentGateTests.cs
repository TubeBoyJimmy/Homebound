using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>R4–R11：同意閘門（DESIGN.md §1.2、§2.6）。每條規則至少一個測試。</summary>
    public class ConsentGateTests
    {
        const string Heroine = CharacterIds.Heroine;
        const ParticipantCondition Awake = ParticipantCondition.Awake;
        const ParticipantCondition Asleep = ParticipantCondition.Asleep;

        GameState _state;
        ConsentGate Gate => _state.Consent;
        RelationshipService Rel => _state.Relationships;

        [SetUp]
        public void SetUp()
        {
            _state = new GameState(seed: 1234, events: null);
        }

        static ConsentRequestDefinition HoldHands()
        {
            return new ConsentRequestDefinition
            {
                id = "hold_hands",
                askMinimumStage = RelationshipStage.Chatting,
                minimumStage = RelationshipStage.Dating,
                minimumAffection = 50,
                minimumTrust = 50,
                declineMoods = { Mood.Tired },
            };
        }

        /// <summary>曖昧階段、數值夠、心情普通：她會答應牽手。</summary>
        void MakeClose()
        {
            TestUtil.AdvanceTo(_state, Heroine, RelationshipStage.Dating);
            TestUtil.SetValues(_state, Heroine, 80, 80, 80);
            Rel.SetMood(Heroine, Mood.Neutral);
        }

        [Test]
        public void R4_MaxedValuesAlone_GiveNoConsentAndNoStage()
        {
            TestUtil.SetValues(_state, Heroine, 100, 100, 100);
            Assert.IsFalse(Gate.HasConsent("evt", "hold_hands"));
            Assert.AreEqual(RelationshipStage.Recognized, Rel.StageOf(Heroine), "數值到了也不會自動升級");
        }

        [Test]
        public void R5_CharacterOffer_IsNotConsentUntilPlayerAnswers()
        {
            MakeClose();
            ConsentOffer offer = Gate.CharacterOffers("evt", HoldHands(), Heroine, Awake, Awake);
            Assert.IsNotNull(offer);
            Assert.IsFalse(Gate.HasConsent("evt", "hold_hands"), "她提出邀請，不等於已經同意");

            ConsentResolution r = Gate.PlayerAnswers(offer, true, Awake, Awake);
            Assert.AreEqual(ConsentOutcome.Accepted, r.Outcome);
            Assert.IsTrue(Gate.HasConsent("evt", "hold_hands"));
        }

        [Test]
        public void R5_OfferCanOnlyBeAnsweredOnce()
        {
            MakeClose();
            ConsentOffer offer = Gate.CharacterOffers("evt", HoldHands(), Heroine, Awake, Awake);
            Gate.PlayerAnswers(offer, false, Awake, Awake);
            Assert.Throws<System.InvalidOperationException>(() => Gate.PlayerAnswers(offer, true, Awake, Awake));
        }

        [Test]
        public void R6_CharacterCanRefuse_NotYet_WhenRelationshipTooEarly()
        {
            Assert.AreEqual(ConsentOutcome.NotYet, Gate.PlayerAsks("evt", HoldHands(), Heroine, Awake, Awake).Outcome);
        }

        [Test]
        public void R6_CharacterCanRefuse_NotNow_WhenTired()
        {
            MakeClose();
            Rel.SetMood(Heroine, Mood.Tired);
            Assert.AreEqual(ConsentOutcome.NotNow, Gate.PlayerAsks("evt", HoldHands(), Heroine, Awake, Awake).Outcome);
        }

        [Test]
        public void R6_PlayerCanDeclineCharacterOffer()
        {
            MakeClose();
            ConsentOffer offer = Gate.CharacterOffers("evt", HoldHands(), Heroine, Awake, Awake);
            ConsentResolution r = Gate.PlayerAnswers(offer, false, Awake, Awake);
            Assert.AreEqual(ConsentOutcome.Declined, r.Outcome);
            Assert.IsFalse(Gate.HasConsent("evt", "hold_hands"));
        }

        [Test]
        public void R6_CharacterDoesNotOffer_WhenSheWouldNotAccept()
        {
            Assert.IsNull(Gate.CharacterOffers("evt", HoldHands(), Heroine, Awake, Awake));
        }

        [Test]
        public void R6_AskOptionAppearsBeforeSheWouldAccept()
        {
            // 聊得來就能開口問，但她要到曖昧才會答應：前期被拒絕是常態
            TestUtil.AdvanceTo(_state, Heroine, RelationshipStage.Chatting);
            Assert.IsTrue(Gate.CanAsk("evt", HoldHands(), Heroine, Awake, Awake));
            Assert.AreEqual(ConsentOutcome.NotYet, Gate.PlayerAsks("evt", HoldHands(), Heroine, Awake, Awake).Outcome);
        }

        [Test]
        public void R7_AfterRefusal_SameEventCannotAskAgain()
        {
            MakeClose();
            Rel.SetMood(Heroine, Mood.Tired);
            Gate.PlayerAsks("evt", HoldHands(), Heroine, Awake, Awake);

            Rel.SetMood(Heroine, Mood.Happy); // 就算她心情變好，同一個事件裡也不能再問
            Assert.IsFalse(Gate.CanAsk("evt", HoldHands(), Heroine, Awake, Awake));
            Assert.AreEqual(ConsentOutcome.AlreadyDeclined, Gate.PlayerAsks("evt", HoldHands(), Heroine, Awake, Awake).Outcome);
            Assert.IsNull(Gate.CharacterOffers("evt", HoldHands(), Heroine, Awake, Awake));
        }

        [Test]
        public void R7_RepeatedAsking_NeverWearsDownANo()
        {
            MakeClose();
            Rel.SetMood(Heroine, Mood.Tired);
            List<ConsentOutcome> outcomes = Enumerable.Range(0, 20)
                .Select(_ => Gate.PlayerAsks("evt", HoldHands(), Heroine, Awake, Awake).Outcome)
                .ToList();

            Assert.AreEqual(ConsentOutcome.NotNow, outcomes[0]);
            Assert.IsTrue(outcomes.Skip(1).All(o => o == ConsentOutcome.AlreadyDeclined));
            Assert.IsFalse(Gate.HasConsent("evt", "hold_hands"));
        }

        [Test]
        public void R7_PlayerDeclinedOffer_IsNotOfferedAgainInSameEvent()
        {
            MakeClose();
            ConsentOffer offer = Gate.CharacterOffers("evt", HoldHands(), Heroine, Awake, Awake);
            Gate.PlayerAnswers(offer, false, Awake, Awake);
            Assert.IsNull(Gate.CharacterOffers("evt", HoldHands(), Heroine, Awake, Awake));
        }

        [Test]
        public void R7_NewEvent_CanAskAgain()
        {
            MakeClose();
            Rel.SetMood(Heroine, Mood.Tired);
            Gate.PlayerAsks("evt1", HoldHands(), Heroine, Awake, Awake);
            Rel.SetMood(Heroine, Mood.Neutral);
            Assert.AreEqual(ConsentOutcome.Accepted, Gate.PlayerAsks("evt2", HoldHands(), Heroine, Awake, Awake).Outcome);
        }

        [TestCase(Asleep, Awake)]
        [TestCase(Awake, Asleep)]
        public void R8_AnyoneAsleep_ClosesGate(ParticipantCondition player, ParticipantCondition character)
        {
            MakeClose();
            Assert.IsFalse(Gate.CanAsk("evt", HoldHands(), Heroine, player, character));
            Assert.AreEqual(ConsentOutcome.Closed, Gate.PlayerAsks("evt", HoldHands(), Heroine, player, character).Outcome);
            Assert.IsNull(Gate.CharacterOffers("evt", HoldHands(), Heroine, player, character));
            Assert.IsFalse(Gate.HasConsent("evt", "hold_hands"));
        }

        [Test]
        public void R8_FallingAsleepBeforeAnswer_ClosesGate()
        {
            MakeClose();
            ConsentOffer offer = Gate.CharacterOffers("evt", HoldHands(), Heroine, Awake, Awake);
            ConsentResolution r = Gate.PlayerAnswers(offer, true, Awake, Asleep);
            Assert.AreEqual(ConsentOutcome.Closed, r.Outcome);
            Assert.IsFalse(Gate.HasConsent("evt", "hold_hands"));
        }

        [Test]
        public void R8_Intoxicated_ClosesGate()
        {
            MakeClose();
            Assert.AreEqual(ConsentOutcome.Closed,
                Gate.PlayerAsks("evt", HoldHands(), Heroine, Awake, ParticipantCondition.Intoxicated).Outcome);
        }

        [Test]
        public void R9_DecisionInputsAreOnlyRequestAndRelationship()
        {
            var parameters = typeof(ConsentDecision).GetMethod(nameof(ConsentDecision.Decide))
                .GetParameters().Select(p => p.ParameterType).ToArray();
            CollectionAssert.AreEqual(new[] { typeof(ConsentRequestDefinition), typeof(RelationshipState) }, parameters);

            string[] situational = { "location", "privacy", "trapped", "situation", "time", "minute" };
            var fieldNames = typeof(RelationshipState).GetFields().Select(f => f.Name.ToLowerInvariant()).ToArray();
            foreach (string word in situational)
                Assert.IsFalse(fieldNames.Any(n => n.Contains(word)), $"關係狀態不應包含情境資料：{word}");
        }

        [Test]
        public void R10_RefusalChangesNoValues()
        {
            MakeClose();
            Rel.SetMood(Heroine, Mood.Tired);
            RelationshipState before = Rel.Get(Heroine);
            Gate.PlayerAsks("evt", HoldHands(), Heroine, Awake, Awake);
            RelationshipState after = Rel.Get(Heroine);

            Assert.AreEqual(before.familiarity, after.familiarity);
            Assert.AreEqual(before.affection, after.affection);
            Assert.AreEqual(before.trust, after.trust);
            Assert.AreEqual(before.stage, after.stage);
        }

        [Test]
        public void R10_RespectingRefusal_AddsTrustOnce()
        {
            ConsentResolution refusal = Gate.PlayerAsks("evt", HoldHands(), Heroine, Awake, Awake); // NotYet
            int before = Rel.Get(Heroine).trust;

            Assert.IsTrue(Gate.RespectRefusal(refusal));
            Assert.IsFalse(Gate.RespectRefusal(refusal), "同一次拒絕只能加一次");
            Assert.AreEqual(before + ContentRules.TrustBonusForRespectingRefusal, Rel.Get(Heroine).trust);
        }

        [Test]
        public void R10_RespectRefusal_IgnoresNonRefusals()
        {
            MakeClose();
            ConsentResolution accepted = Gate.PlayerAsks("evt1", HoldHands(), Heroine, Awake, Awake);
            Assert.IsFalse(Gate.RespectRefusal(accepted));

            ConsentOffer offer = Gate.CharacterOffers("evt2", HoldHands(), Heroine, Awake, Awake);
            ConsentResolution declinedByPlayer = Gate.PlayerAnswers(offer, false, Awake, Awake);
            Assert.IsFalse(Gate.RespectRefusal(declinedByPlayer));
        }

        [Test]
        public void R11_ConsentIsSpecificToRequestAndEvent()
        {
            MakeClose();
            Gate.PlayerAsks("evt1", HoldHands(), Heroine, Awake, Awake);

            Assert.IsTrue(Gate.HasConsent("evt1", "hold_hands"));
            Assert.IsFalse(Gate.HasConsent("evt1", "lean_on_shoulder"), "同意不會延伸到別的事");
            Assert.IsFalse(Gate.HasConsent("evt2", "hold_hands"), "同意不會延伸到別的事件");

            Gate.EndEvent("evt1");
            Assert.IsFalse(Gate.HasConsent("evt1", "hold_hands"), "事件結束後同意就失效");
        }

        [Test]
        public void Signals_EveryResolutionIsPublished()
        {
            MakeClose();
            var seen = new List<ConsentOutcome>();
            _state.Signals.ConsentResolved += r => seen.Add(r.Outcome);

            Gate.PlayerAsks("evt", HoldHands(), Heroine, Awake, Awake);
            Gate.PlayerAsks("evt", HoldHands(), Heroine, Awake, Asleep);

            CollectionAssert.AreEqual(new[] { ConsentOutcome.Accepted, ConsentOutcome.Closed }, seen);
            Assert.AreEqual(seen.Count, Gate.Log.Count(r => r.EventInstanceId == "evt"));
        }

        [Test]
        public void Arguments_PlayerCannotBeTheOtherParty()
        {
            Assert.Throws<System.ArgumentException>(() =>
                Gate.PlayerAsks("evt", HoldHands(), CharacterIds.Player, Awake, Awake));
        }
    }
}
