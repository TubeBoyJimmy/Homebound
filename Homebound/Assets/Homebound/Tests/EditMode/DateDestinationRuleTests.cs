using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 約會的去處（M5 第五批）的規則核心：同意請求的替代目的地（<see cref="ConsentRequestDefinition.alternativeDestinations"/>）、
    /// 同行計畫換目的地（<see cref="Company"/>）、只有她剛答應的那個事件裡能選（<see cref="EventSession.ChooseDestination"/>，R11）。
    /// Core 不知道地點是不是 Public：那一層在 DateSpotTests（內容檢查、執行時的對話指令）。
    /// </summary>
    public class DateDestinationRuleTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string Someone = "【自動測試】別的角色";

        static ConsentRequestDefinition GoOut() => new ConsentRequestDefinition
        {
            id = "go_out",
            declineMoods = { Mood.Tired },
            companionDestination = "cafe",
            alternativeDestinations = { "park", "aquarium" },
        };

        static ConsentRequestDefinition ComeOver() => new ConsentRequestDefinition
        {
            id = "come_over",
            declineMoods = { Mood.Tired },
            companionDestination = "his_room",
        };

        GameState _state;

        [SetUp]
        public void SetUp()
        {
            var events = new[]
            {
                new EventDefinition { id = "invite" },
                new EventDefinition { id = "farewell" },
                new EventDefinition { id = "other_invite", characterId = Someone },
            };
            _state = new GameState(7, events, new[] { GoOut(), ComeOver() });
            _state.Relationships.SetMood(Heroine, Mood.Neutral);
            _state.Relationships.SetMood(Someone, Mood.Neutral);
        }

        EventSession Begin(string eventId, int day = 3)
        {
            return _state.BeginEvent(_state.Events.Events.First(e => e.id == eventId), day);
        }

        /// <summary>Company 換目的地的方法不對外公開（只有 Core 的事件流程能換）：測試用反射直接呼叫，確認它自己的檢查。</summary>
        bool ChangeDirectly(string characterId, int day, string destinationId)
        {
            MethodInfo change = typeof(Company).GetMethod("ChangeDestination", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(change, "Company 要有 ChangeDestination");
            return (bool)change.Invoke(_state.Company, new object[] { characterId, day, destinationId });
        }

        // ---- 同意請求的檢查（Validate）----

        [Test]
        public void Validate_Alternatives_NeedAMainDestination_NoDuplicates_NotTheMain_NotEmpty()
        {
            CollectionAssert.IsEmpty(GoOut().Validate(), "主要目的地＋兩個不同的替代目的地：合格");
            CollectionAssert.IsEmpty(ComeOver().Validate(), "沒有替代目的地：合格");
            var nullList = ComeOver();
            nullList.alternativeDestinations = null;
            CollectionAssert.IsEmpty(nullList.Validate(), "替代目的地是 null 也當成沒有");

            var noMain = GoOut();
            noMain.companionDestination = string.Empty;
            StringAssert.Contains("主要的目的地", string.Join("；", noMain.Validate()), "有替代目的地就一定要有主要目的地");

            var duplicate = GoOut();
            duplicate.alternativeDestinations = new List<string> { "park", "park" };
            StringAssert.Contains("重複", string.Join("；", duplicate.Validate()));

            var sameAsMain = GoOut();
            sameAsMain.alternativeDestinations = new List<string> { "park", "cafe" };
            StringAssert.Contains("和主要的目的地一樣", string.Join("；", sameAsMain.Validate()));

            foreach (string blank in new[] { "", " ", null })
            {
                var empty = GoOut();
                empty.alternativeDestinations = new List<string> { "park", blank };
                StringAssert.Contains("不能是空的", string.Join("；", empty.Validate()), $"「{blank}」");
            }
        }

        [Test]
        public void TheGate_RefusesAnInvalidRequest_WithAlternativesButNoMainDestination()
        {
            var bad = GoOut();
            bad.companionDestination = string.Empty;
            Assert.Throws<ArgumentException>(() => _state.Consent.PlayerAsks("【自動測試】event", bad, Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake),
                "不合格的請求不能拿來問");
        }

        // ---- 她答應之後：可以換到清單裡的地點，換了還是同一個計畫 ----

        [Test]
        public void Accepted_CarriesTheList_AndCanSwitchWithinIt_StillTheSamePlan()
        {
            EventSession session = Begin("invite");
            ConsentResolution r = session.Ask("go_out");
            Assert.IsTrue(r.IsAccepted);
            CollectionAssert.AreEqual(new[] { "park", "aquarium" }, r.AlternativeDestinations, "被接受的同意結果帶著替代目的地");
            CompanionPlan plan = _state.Company.Current;
            CollectionAssert.AreEqual(new[] { "cafe", "park", "aquarium" }, plan.AllowedDestinations, "可以去的地點＝主要目的地＋替代目的地");
            CollectionAssert.AreEqual(plan.AllowedDestinations, session.DestinationChoices);
            Assert.AreEqual("cafe", plan.DestinationId, "一開始是主要目的地");
            Assert.AreEqual("cafe", session.CompanionDestination);
            int logCount = _state.Consent.Log.Count;
            RelationshipState before = _state.Relationships.Get(Heroine);

            Assert.IsTrue(session.CanChooseDestination("park"));
            Assert.IsTrue(session.ChooseDestination("park"));
            Assert.AreSame(plan, _state.Company.Current, "換了之後還是同一個計畫");
            Assert.AreEqual("park", plan.DestinationId);
            Assert.AreEqual(r.Sequence, plan.ResolutionSequence, "同一個同意結果的流水號");
            Assert.AreEqual("go_out", plan.RequestId, "同一個請求");
            Assert.AreEqual(3, plan.Day);
            Assert.AreEqual(Heroine, plan.CharacterId);
            Assert.IsTrue(_state.Company.Allows(Heroine, "park", 3));
            Assert.IsFalse(_state.Company.Allows(Heroine, "cafe", 3), "同一時間只有一個目的地");
            Assert.AreEqual("park", session.CompanionDestination);
            Assert.AreEqual(logCount, _state.Consent.Log.Count, "選去處不是另一個請求：同意紀錄沒有多一筆（R7）");
            RelationshipState after = _state.Relationships.Get(Heroine);
            Assert.AreEqual(before.trust, after.trust, "選去處不改任何數值");
            Assert.AreEqual(before.affection, after.affection);
            Assert.AreEqual(before.wariness, after.wariness);

            // 同一個事件裡可以再換（包括換回主要目的地）
            Assert.IsTrue(session.ChooseDestination("aquarium"));
            Assert.AreEqual("aquarium", _state.Company.Current.DestinationId);
            Assert.IsTrue(session.ChooseDestination("cafe"));
            Assert.AreEqual("cafe", _state.Company.Current.DestinationId);
            Assert.AreSame(plan, _state.Company.Current);
        }

        [Test]
        public void SheOffers_YouAccept_YouCanChooseToo()
        {
            EventSession session = Begin("invite");
            ConsentOffer offer = session.Offer("go_out");
            Assert.IsNotNull(offer);
            Assert.IsFalse(session.CanChooseDestination("park"), "你還沒回答：沒有同行，不能選");
            Assert.IsTrue(session.Answer(offer, true).IsAccepted);
            Assert.IsTrue(session.ChooseDestination("park"));
            Assert.IsTrue(_state.Company.Allows(Heroine, "park", 3));
        }

        // ---- 換不了的情況：一律不換、回傳 false、不丟例外 ----

        [Test]
        public void NotOnTheList_CannotSwitch()
        {
            EventSession session = Begin("invite");
            session.Ask("go_out");
            foreach (string place in new[] { "his_room", "station_platform", "【自動測試】不存在的地點", "", null })
            {
                Assert.IsFalse(session.CanChooseDestination(place), $"「{place}」不在清單裡");
                Assert.IsFalse(session.ChooseDestination(place), $"「{place}」不在清單裡");
                Assert.IsFalse(ChangeDirectly(Heroine, 3, place), $"Company 自己也擋：「{place}」");
            }
            Assert.AreEqual("cafe", _state.Company.Current.DestinationId, "目的地沒有變");
            Assert.IsFalse(_state.Company.Allows(Heroine, "his_room", 3), "清單以外的地點（Private 的你的住處）帶不進去（R17）");
        }

        [Test]
        public void OtherCharacter_OrOtherDay_CannotSwitch()
        {
            EventSession session = Begin("invite", day: 3);
            session.Ask("go_out");
            session.End();
            Assert.IsFalse(_state.Company.CanChangeDestination(Someone, 3, "park"), "別的角色");
            Assert.IsFalse(ChangeDirectly(Someone, 3, "park"), "別的角色");
            Assert.IsFalse(_state.Company.CanChangeDestination(Heroine, 4, "park"), "別的日子");
            Assert.IsFalse(ChangeDirectly(Heroine, 4, "park"), "別的日子");
            Assert.IsFalse(_state.Company.CanChangeDestination(Heroine, 2, "park"), "前一天也不行");
            Assert.IsTrue(_state.Company.CanChangeDestination(Heroine, 3, "park"), "對照：同一個角色、同一天、清單裡的地點，Company 這一層是可以的");
            Assert.AreEqual("cafe", _state.Company.Current.DestinationId);

            // 別的角色的事件（同一天）：她的計畫不是那個事件建立的，換不了
            EventSession other = Begin("other_invite", day: 3);
            Assert.IsFalse(other.CanChooseDestination("park"));
            Assert.IsFalse(other.ChooseDestination("park"));
            CollectionAssert.IsEmpty(other.DestinationChoices);
            other.End();
            Assert.AreEqual("cafe", _state.Company.Current.DestinationId);
        }

        [Test]
        public void NoPlan_CannotSwitch_AndNothingThrows()
        {
            Assert.IsNull(_state.Company.Current);
            Assert.IsFalse(_state.Company.CanChangeDestination(Heroine, 3, "park"));
            Assert.IsFalse(ChangeDirectly(Heroine, 3, "park"));
            EventSession session = Begin("invite");
            Assert.IsFalse(session.CanChooseDestination("park"), "這個事件裡她還沒答應任何事");
            Assert.IsFalse(session.ChooseDestination("park"));
            CollectionAssert.IsEmpty(session.DestinationChoices);
            Assert.AreEqual(string.Empty, session.CompanionDestination);
            Assert.IsNull(_state.Company.Current);
        }

        [Test]
        public void AfterTheEventEnds_CannotGoBackAndChange_R11()
        {
            EventSession session = Begin("invite");
            session.Ask("go_out");
            session.End();
            Assert.IsFalse(session.CanChooseDestination("park"), "事件結束之後不能再回頭改去處（R11）");
            Assert.IsFalse(session.ChooseDestination("park"));
            CollectionAssert.IsEmpty(session.DestinationChoices);
            Assert.AreEqual("cafe", _state.Company.Current.DestinationId, "同行還在，目的地沒有變");

            // 同一天的下一個事件（例如到了之後、道別的時候）：計畫不是這個事件建立的，也不能換
            EventSession farewell = Begin("farewell");
            Assert.IsFalse(farewell.CanChooseDestination("park"));
            Assert.IsFalse(farewell.ChooseDestination("aquarium"));
            CollectionAssert.IsEmpty(farewell.DestinationChoices);
            Assert.AreEqual("cafe", farewell.CompanionDestination, "going_to() 照樣讀得到今天的目的地");
            farewell.End();
            Assert.AreEqual("cafe", _state.Company.Current.DestinationId);
        }

        [Test]
        public void SheRefuses_OrYouDecline_NoPlanToSwitch()
        {
            _state.Relationships.SetMood(Heroine, Mood.Tired);
            EventSession refused = Begin("invite", day: 3);
            Assert.AreEqual(ConsentOutcome.NotNow, refused.Ask("go_out").Outcome);
            Assert.IsNull(_state.Company.Current, "她說現在不要：沒有同行");
            Assert.IsFalse(refused.CanChooseDestination("park"));
            Assert.IsFalse(refused.ChooseDestination("park"));
            CollectionAssert.IsEmpty(refused.DestinationChoices);
            refused.End();

            _state.Relationships.SetMood(Heroine, Mood.Happy);
            EventSession declined = Begin("invite", day: 4);
            ConsentOffer offer = declined.Offer("go_out");
            Assert.IsNotNull(offer);
            Assert.AreEqual(ConsentOutcome.Declined, declined.Answer(offer, false).Outcome);
            Assert.IsNull(_state.Company.Current, "你婉拒了：沒有同行");
            Assert.IsFalse(declined.ChooseDestination("park"));
            Assert.IsNull(_state.Company.Current);
        }

        [Test]
        public void ComeOver_HasNoAlternatives_OnlyHisRoom()
        {
            EventSession session = Begin("farewell");
            ConsentResolution r = session.Ask("come_over");
            Assert.IsTrue(r.IsAccepted);
            CollectionAssert.IsEmpty(r.AlternativeDestinations);
            CollectionAssert.AreEqual(new[] { "his_room" }, _state.Company.Current.AllowedDestinations);
            foreach (string place in new[] { "cafe", "park", "aquarium" })
                Assert.IsFalse(session.ChooseDestination(place), $"來你家只有一個目的地：不能換成 {place}");
            Assert.IsTrue(session.ChooseDestination("his_room"), "換成現在的目的地等於不變");
            Assert.AreEqual("his_room", _state.Company.Current.DestinationId);
        }

        [Test]
        public void ANewGrantInTheSameDay_OnlyTheNewPlansListCounts()
        {
            // 約好去公園，之後在道別的事件裡她答應來你家：計畫換成 come_over 的，那份清單只有你的住處
            EventSession invite = Begin("invite");
            invite.Ask("go_out");
            Assert.IsTrue(invite.ChooseDestination("park"));
            invite.End();
            EventSession farewell = Begin("farewell");
            Assert.IsTrue(farewell.Ask("come_over").IsAccepted);
            Assert.AreEqual("his_room", _state.Company.Current.DestinationId);
            Assert.IsFalse(farewell.ChooseDestination("park"), "新的計畫沒有公園");
            Assert.IsFalse(farewell.ChooseDestination("cafe"));
            Assert.AreEqual("his_room", _state.Company.Current.DestinationId);
        }

        [Test]
        public void TheListIsReadOnly_AndTheRequestCannotBeChangedAfterwards()
        {
            ConsentRequestDefinition request = _state.ConsentRequests.Get("go_out");
            EventSession session = Begin("invite");
            ConsentResolution r = session.Ask("go_out");
            CompanionPlan plan = _state.Company.Current;
            Assert.IsFalse(plan.AllowedDestinations is List<string>, "計畫的清單不能被轉回 List 來改");
            Assert.Throws<NotSupportedException>(() => ((IList<string>)plan.AllowedDestinations).Add("his_room"));
            Assert.Throws<NotSupportedException>(() => ((IList<string>)r.AlternativeDestinations).Add("his_room"));
            request.alternativeDestinations.Add("his_room");
            Assert.IsFalse(plan.CanGoTo("his_room"), "請求的清單之後被改，已經答應的計畫不受影響");
            Assert.IsFalse(session.ChooseDestination("his_room"));
        }

        [Test]
        public void ChangingTheDestination_CannotBeDoneFromOutsideCore()
        {
            MethodInfo change = typeof(Company).GetMethod("ChangeDestination", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(change);
            Assert.IsFalse(change.IsPublic, "換目的地不對外公開：只有 Core 的事件流程（她剛答應的那個事件裡）能換");
            MethodInfo move = typeof(CompanionPlan).GetMethod("MoveTo", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(move);
            Assert.IsFalse(move.IsPublic);
            foreach (PropertyInfo p in typeof(CompanionPlan).GetProperties())
                Assert.IsFalse(p.CanWrite && p.SetMethod.IsPublic, $"同行計畫的 {p.Name} 不能從外面改");
        }
    }
}
