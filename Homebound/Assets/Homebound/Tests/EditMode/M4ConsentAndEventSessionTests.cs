using System;
using System.Linq;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// M4 的規則核心：同意請求的檢查（R6，DESIGN.md §6 U11）、里程碑只能是「下一階」、
    /// 事件進行中的同意流程（<see cref="EventSession"/>，對話腳本只透過它碰規則）。
    /// </summary>
    public class M4ConsentAndEventSessionTests
    {
        const string Heroine = CharacterIds.Heroine;

        static ConsentRequestDefinition Greet() => new ConsentRequestDefinition
        {
            id = "greet",
            isMilestone = true,
            milestoneStage = RelationshipStage.Acquaintance,
            declineMoods = { Mood.Tired, Mood.Stressed },
        };

        static ConsentRequestDefinition HoldHands() => new ConsentRequestDefinition
        {
            id = "hold_hands",
            askMinimumStage = RelationshipStage.Chatting,
            minimumStage = RelationshipStage.Dating,
            minimumAffection = 50,
            minimumTrust = 50,
            declineMoods = { Mood.Tired },
        };

        static EventDefinition E1() => new EventDefinition
        {
            id = "E1_dropped_badge",
            maximumStage = RelationshipStage.Chatting,
            oncePerSave = true,
        };

        GameState _state;

        [SetUp]
        public void SetUp()
        {
            _state = new GameState(7, new[] { E1() }, new[] { Greet(), HoldHands() });
        }

        // ---- R6（U11）：每個同意請求都一定可能得到「不要」----

        [Test]
        public void R6_RequestWithoutDeclineMood_IsInvalid()
        {
            var alwaysYes = new ConsentRequestDefinition { id = "always_yes" };
            Assert.IsTrue(alwaysYes.Validate().Any(p => p.Contains("現在不要")), string.Join("；", alwaysYes.Validate()));
        }

        [Test]
        public void R6_RequestWhereEveryMoodDeclines_IsInvalid()
        {
            var neverYes = new ConsentRequestDefinition
            {
                id = "never_yes",
                declineMoods = { Mood.Neutral, Mood.Happy, Mood.Tired, Mood.Stressed },
            };
            Assert.IsTrue(neverYes.Validate().Any(p => p.Contains("永遠不會答應")));
        }

        [Test]
        public void R6_GateRefusesToUseAnInvalidRequest()
        {
            var alwaysYes = new ConsentRequestDefinition { id = "always_yes" };
            var p = ParticipantCondition.Awake;
            Assert.Throws<ArgumentException>(() => _state.Consent.PlayerAsks("evt", alwaysYes, Heroine, p, p));
            Assert.Throws<ArgumentException>(() => _state.Consent.CanAsk("evt", alwaysYes, Heroine, p, p));
            Assert.Throws<ArgumentException>(() => _state.Consent.CharacterOffers("evt", alwaysYes, Heroine, p, p));
            Assert.AreEqual(0, _state.Consent.Log.Count, "不合格的請求不能產生任何同意結果");
        }

        [Test]
        public void R6_GameStateRefusesInvalidContent()
        {
            Assert.Throws<ArgumentException>(() =>
                new GameState(1, null, new[] { new ConsentRequestDefinition { id = "always_yes" } }));
        }

        [Test]
        public void Catalog_RejectsDuplicateIds_AndExplainsMissingIds()
        {
            Assert.Throws<ArgumentException>(() => new ConsentCatalog(new[] { Greet(), Greet() }));
            var error = Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => _state.ConsentRequests.Get("kiss"));
            StringAssert.Contains("kiss", error.Message);
        }

        // ---- 里程碑只能是「下一階」----

        [Test]
        public void Milestone_CanOnlyBeAskedForTheNextStage()
        {
            var p = ParticipantCondition.Awake;
            Assert.IsTrue(_state.Consent.CanAsk("evt", Greet(), Heroine, p, p), "認得臉 → 可以打招呼（下一階是點頭之交）");
            TestUtil.AdvanceTo(_state, Heroine, RelationshipStage.Acquaintance);
            Assert.IsFalse(_state.Consent.CanAsk("evt2", Greet(), Heroine, p, p), "已經是點頭之交，打招呼的里程碑不再出現");
            Assert.IsNull(_state.Consent.CharacterOffers("evt2", Greet(), Heroine, p, p));
        }

        // ---- EventSession：對話腳本碰規則的唯一入口 ----

        [Test]
        public void BeginEvent_RecordsTheFiring_AndOnlyOneEventAtATime()
        {
            EventSession session = _state.BeginEvent(E1());
            StringAssert.StartsWith("E1_dropped_badge@d0#", session.InstanceId);
            Assert.AreSame(session, _state.ActiveEvent);
            Assert.AreEqual(1, _state.Events.History.Count(h => h.eventId == "E1_dropped_badge"));
            Assert.Throws<InvalidOperationException>(() => _state.BeginEvent(E1()), "同一時間只能有一個事件");

            session.End();
            Assert.IsNull(_state.ActiveEvent);
            Assert.Throws<InvalidOperationException>(() => session.Ask("greet"), "結束的事件不能再用");
        }

        [Test]
        public void Ask_AcceptedMilestone_AdvancesExactlyOneStage()
        {
            EventSession session = _state.BeginEvent(E1());
            ConsentResolution r = session.Ask("greet");
            Assert.AreEqual(ConsentOutcome.Accepted, r.Outcome);
            Assert.AreEqual(RelationshipStage.Acquaintance, _state.Relationships.StageOf(Heroine));
        }

        [Test]
        public void Ask_MilestoneAlreadyReached_DoesNothing_AndDoesNotThrow()
        {
            // E1 在階段 0–2 都可能發生；已經是點頭之交時，腳本就算直接 ask，也不會出錯或跳階
            TestUtil.AdvanceTo(_state, Heroine, RelationshipStage.Acquaintance);
            EventSession session = _state.BeginEvent(E1());
            Assert.IsFalse(session.CanAsk("greet"));
            Assert.DoesNotThrow(() => session.Ask("greet"));
            Assert.AreEqual(RelationshipStage.Acquaintance, _state.Relationships.StageOf(Heroine));
        }

        [Test]
        public void Refusal_BlocksAskingAgainInTheSameEvent_AndRespectAddsTrustOnce()
        {
            _state.Relationships.SetMood(Heroine, Mood.Stressed);
            EventSession session = _state.BeginEvent(E1());
            Assert.AreEqual(ConsentOutcome.NotNow, session.Ask("greet").Outcome, "壓力大時她說「現在不要」（R6）");
            Assert.IsFalse(session.CanAsk("greet"), "同一個事件裡不能再問（R7）");

            _state.Relationships.SetMood(Heroine, Mood.Happy);
            Assert.AreEqual(ConsentOutcome.AlreadyDeclined, session.Ask("greet").Outcome, "心情變好也不能再問（R7）");
            Assert.AreEqual(RelationshipStage.Recognized, _state.Relationships.StageOf(Heroine));

            // 最近一次結果是「已經被拒絕過」，不是新的拒絕，所以不加分；要對她的拒絕本身表示接受
            EventSession next = null;
            session.End();
            _state.Relationships.SetMood(Heroine, Mood.Tired);
            next = _state.BeginEvent(new EventDefinition { id = "other" });
            next.Ask("greet");
            int before = _state.Relationships.Get(Heroine).trust;
            Assert.IsTrue(next.RespectLastRefusal());
            Assert.IsFalse(next.RespectLastRefusal(), "同一次拒絕只加一次");
            Assert.AreEqual(before + ContentRules.TrustBonusForRespectingRefusal, _state.Relationships.Get(Heroine).trust);
        }

        [Test]
        public void Offer_IsAnsweredOnlyThroughTheSession_AndDecliningIsANormalPath()
        {
            TestUtil.AdvanceTo(_state, Heroine, RelationshipStage.Dating);
            TestUtil.SetValues(_state, Heroine, 80, 80, 80);
            EventSession session = _state.BeginEvent(E1());
            ConsentOffer offer = session.Offer("hold_hands");
            Assert.IsNotNull(offer, "條件夠時她會提出");
            Assert.IsFalse(_state.Consent.HasConsent(session.InstanceId, "hold_hands"), "提出不等於同意（R5）");

            ConsentResolution r = session.Answer(offer, accept: false);
            Assert.AreEqual(ConsentOutcome.Declined, r.Outcome);
            Assert.IsNull(session.Offer("hold_hands"), "婉拒後同一個事件裡她不會再提（R7）");
        }

        [Test]
        public void Relate_RecordsTheEventAsTheReason()
        {
            EventSession session = _state.BeginEvent(E1());
            session.Relate(3, 2, 0, "撿到員工證還給她");
            RelationshipChange change = _state.Relationships.Changes.Last();
            Assert.AreEqual(ChangeSource.Dialogue, change.Source);
            StringAssert.Contains("E1_dropped_badge", change.Reason);
            StringAssert.Contains("撿到員工證", change.Reason);
            Assert.AreEqual(3, _state.Relationships.Get(Heroine).familiarity);
        }

        [Test]
        public void End_ClearsThisEventsConsent()
        {
            EventSession session = _state.BeginEvent(E1());
            session.Ask("greet");
            Assert.IsTrue(_state.Consent.HasConsent(session.InstanceId, "greet"));
            session.End();
            Assert.IsFalse(_state.Consent.HasConsent(session.InstanceId, "greet"), "事件結束後同意就失效（R11）");
        }
    }
}
