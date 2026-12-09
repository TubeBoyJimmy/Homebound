using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 路線的規則核心（DESIGN.md §5 M5 第四批）：同行（<see cref="Company"/>）、戒心與躲你、期限與結局（<see cref="RouteDirector"/>）、
    /// 手機的紀錄（<see cref="PhoneLog"/>）、每天的心情（<see cref="DailyMood"/>）。
    /// </summary>
    public class RouteCoreTests
    {
        const string Heroine = CharacterIds.Heroine;

        static ConsentRequestDefinition GoOut() => new ConsentRequestDefinition
        {
            id = "go_out",
            declineMoods = { Mood.Tired },
            companionDestination = "cafe",
        };

        static ConsentRequestDefinition ComeOver() => new ConsentRequestDefinition
        {
            id = "come_over",
            declineMoods = { Mood.Tired },
            companionDestination = "his_room",
        };

        static ConsentRequestDefinition Chat() => new ConsentRequestDefinition
        {
            id = "chat",
            declineMoods = { Mood.Tired },
        };

        static EventDefinition Invite() => new EventDefinition { id = "invite" };
        static EventDefinition Farewell() => new EventDefinition { id = "farewell" };

        GameState _state;

        [SetUp]
        public void SetUp()
        {
            _state = new GameState(7, new[] { Invite(), Farewell() }, new[] { GoOut(), ComeOver(), Chat() });
            _state.Relationships.SetMood(Heroine, Mood.Neutral);
        }

        EventSession Begin(string eventId, int day = 3)
        {
            return _state.BeginEvent(_state.Events.Events.First(e => e.id == eventId), day);
        }

        // ---- 同行 ----

        [Test]
        public void Company_AcceptedRequestWithDestination_GrantsThatDayAndPlaceOnly()
        {
            EventSession session = Begin("invite", day: 3);
            ConsentResolution r = session.Ask("go_out");
            Assert.IsTrue(r.IsAccepted);
            CompanionPlan plan = _state.Company.Current;
            Assert.IsNotNull(plan, "她答應了有目的地的請求，應該有同行");
            Assert.AreEqual("cafe", plan.DestinationId);
            Assert.AreEqual("go_out", plan.RequestId);
            Assert.AreEqual(Heroine, plan.CharacterId);
            Assert.AreEqual(3, plan.Day);
            Assert.AreEqual(r.Sequence, plan.ResolutionSequence);
            Assert.IsTrue(_state.Company.Allows(Heroine, "cafe", 3));
            Assert.IsFalse(_state.Company.Allows(Heroine, "his_room", 3), "同行只綁一個目的地：答應去咖啡廳不等於答應去你家（R11）");
            Assert.IsFalse(_state.Company.Allows(Heroine, "cafe", 4), "隔天就不算（R11：同意只在當下有效）");
            Assert.IsTrue(_state.Company.IsWith(Heroine, 3));
            Assert.IsFalse(_state.Company.IsWith("someone_else", 3));
        }

        [Test]
        public void Company_Refused_NoPlan()
        {
            _state.Relationships.SetMood(Heroine, Mood.Tired);
            EventSession session = Begin("invite");
            Assert.AreEqual(ConsentOutcome.NotNow, session.Ask("go_out").Outcome);
            Assert.IsNull(_state.Company.Current, "她說現在不要：沒有同行");
        }

        [Test]
        public void Company_RequestWithoutDestination_NoPlan()
        {
            EventSession session = Begin("invite");
            Assert.IsTrue(session.Ask("chat").IsAccepted);
            Assert.IsNull(_state.Company.Current, "沒有設目的地的請求，答應了也不會有同行");
        }

        [Test]
        public void Company_SheOffers_OnlyThePlayersYesGrants()
        {
            EventSession session = Begin("invite");
            ConsentOffer offer = session.Offer("go_out");
            Assert.IsNotNull(offer);
            Assert.IsNull(_state.Company.Current, "她提出、你還沒回答：還沒有同行（R5）");
            Assert.AreEqual(ConsentOutcome.Declined, session.Answer(offer, false).Outcome);
            Assert.IsNull(_state.Company.Current, "你婉拒了：沒有同行");
            session.End();

            EventSession again = Begin("invite", day: 4);
            ConsentOffer second = again.Offer("go_out");
            Assert.IsTrue(again.Answer(second, true).IsAccepted);
            Assert.IsTrue(_state.Company.Allows(Heroine, "cafe", 4));
        }

        [Test]
        public void Company_SurvivesTheEvent_ButGrantsNothingElse()
        {
            EventSession session = Begin("invite");
            session.Ask("go_out");
            session.End();
            Assert.IsFalse(_state.Consent.HasConsent(session.InstanceId, "go_out"), "事件結束，這個事件的同意已經清掉（R11）");
            Assert.IsTrue(_state.Company.Allows(Heroine, "cafe", 3), "同行另外記著，事件結束之後她當天還是會一起去");

            // 到了目的地的新事件：同行不代表任何事已經被同意，照樣要另外問
            EventSession atCafe = Begin("farewell");
            Assert.IsFalse(atCafe.HasConsent("go_out"));
            Assert.IsFalse(atCafe.HasConsent("come_over"));
            Assert.IsTrue(atCafe.CanAsk("come_over"), "要去別的地方要另外問");
        }

        [Test]
        public void Company_NewGrantReplaces_AndEndClears()
        {
            EventSession session = Begin("invite");
            session.Ask("go_out");
            session.End();
            EventSession farewell = Begin("farewell");
            Assert.IsTrue(farewell.Ask("come_over").IsAccepted);
            Assert.IsTrue(_state.Company.Allows(Heroine, "his_room", 3));
            Assert.IsFalse(_state.Company.Allows(Heroine, "cafe", 3), "同一時間只有一個計畫");
            _state.Company.End();
            Assert.IsNull(_state.Company.Current);
            Assert.IsFalse(_state.Company.Allows(Heroine, "his_room", 3));
            _state.Company.End(); // 可以重複呼叫
        }

        [Test]
        public void Company_CannotBeForgedFromOutside()
        {
            MethodInfo grant = typeof(Company).GetMethod("Grant", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(grant);
            Assert.IsFalse(grant.IsPublic, "建立同行的方法不對外公開：只有 Core 的事件流程能從被接受的同意建立");
            Assert.AreEqual(0, typeof(CompanionPlan).GetConstructors(BindingFlags.Instance | BindingFlags.Public).Length,
                "同行計畫沒有公開的建構子");
            foreach (PropertyInfo p in typeof(CompanionPlan).GetProperties())
                Assert.IsFalse(p.CanWrite && p.SetMethod.IsPublic, $"同行計畫的 {p.Name} 不能從外面改");
            Assert.IsFalse(typeof(Company).GetProperty(nameof(Company.Current)).SetMethod.IsPublic);
        }

        // ---- 戒心 ----

        [Test]
        public void Wariness_BeingRefused_AndAcceptingIt_NeverAdds()
        {
            _state.Relationships.SetMood(Heroine, Mood.Tired);
            for (int day = 0; day < 5; day++)
            {
                EventSession session = Begin("invite", day);
                Assert.AreEqual(ConsentOutcome.NotNow, session.Ask("go_out").Outcome);
                Assert.IsTrue(session.RespectLastRefusal());
                session.End();
            }
            RelationshipState r = _state.Relationships.Get(Heroine);
            Assert.AreEqual(0, r.wariness, "她拒絕你、你好好接受：戒心不會增加（R10）");
            Assert.AreEqual(5 * ContentRules.TrustBonusForRespectingRefusal, r.trust);
        }

        [Test]
        public void Wariness_AskingAgainTheSameDay_Adds()
        {
            _state.Relationships.SetMood(Heroine, Mood.Tired);
            EventSession first = Begin("invite", day: 2);
            first.Ask("go_out");
            first.End();
            Assert.AreEqual(0, _state.Relationships.Get(Heroine).wariness);
            EventSession second = Begin("farewell", day: 2);
            second.Ask("go_out");
            Assert.IsTrue(second.LastRefusalWasRepeat);
            Assert.AreEqual(ContentRules.WarinessForAskingAgainSameDay, _state.Relationships.Get(Heroine).wariness,
                "同一天又問一次她拒絕過的事：戒心增加");
            second.End();
        }

        [Test]
        public void Wariness_UninvitedContact_AddsEvenWhenTrustIsAlreadyZero()
        {
            Assert.AreEqual(0, _state.Relationships.Get(Heroine).trust);
            _state.Relationships.Apply(Heroine, new RelationshipDelta(trust: -ContentRules.TrustPenaltyForUninvitedContact),
                ChangeSource.BoundaryViolation, "測試：未經邀請的接觸");
            RelationshipState r = _state.Relationships.Get(Heroine);
            Assert.AreEqual(0, r.trust);
            Assert.AreEqual(ContentRules.TrustPenaltyForUninvitedContact, r.wariness, "信任已經是 0、扣不下去，戒心照樣增加");
        }

        [Test]
        public void Wariness_OtherSources_DoNotAdd()
        {
            TestUtil.SetValues(_state, Heroine, 0, 0, 30);
            _state.Relationships.Apply(Heroine, new RelationshipDelta(trust: -5), ChangeSource.Dialogue, "測試：對話扣信任");
            _state.Relationships.Apply(Heroine, new RelationshipDelta(trust: -5), ChangeSource.Debug, "測試");
            Assert.AreEqual(0, _state.Relationships.Get(Heroine).wariness, "只有不尊重界線才增加戒心");
        }

        void Violate(int times = 1)
        {
            for (int i = 0; i < times; i++)
                _state.Relationships.Apply(Heroine, new RelationshipDelta(trust: -ContentRules.TrustPenaltyForUninvitedContact),
                    ChangeSource.BoundaryViolation, "測試：未經邀請的接觸");
        }

        [Test]
        public void Route_Wariness_BelowThreshold_OnlyDecays()
        {
            RouteSettings s = _state.Route.Settings;
            _state.Relationships.SetMood(Heroine, Mood.Tired);
            EventSession a = Begin("invite", 0);
            a.Ask("go_out");
            a.End();
            EventSession b = Begin("farewell", 0);
            b.Ask("go_out");
            b.End();
            Assert.Less(ContentRules.WarinessForAskingAgainSameDay, s.warinessThreshold);
            Assert.AreEqual(Ending.None, _state.Route.EndDay(Heroine, 0));
            RelationshipState r = _state.Relationships.Get(Heroine);
            Assert.AreEqual(0, r.strikes);
            Assert.AreEqual(ContentRules.WarinessForAskingAgainSameDay - s.warinessDecayPerDay, r.wariness);
            Assert.AreEqual(Avoidance.None, _state.Route.AvoidanceOf(Heroine));
            Assert.IsTrue(_state.Route.CanShareTrain(Heroine));
        }

        [Test]
        public void Route_ThreeStrikes_OtherCar_OtherTrain_Gone()
        {
            RouteSettings s = _state.Route.Settings;
            int day = 0;

            // 第一次：換車廂
            Violate();
            Assert.AreEqual(Ending.None, _state.Route.EndDay(Heroine, day++));
            Assert.AreEqual(1, _state.Relationships.Get(Heroine).strikes);
            Assert.AreEqual(Avoidance.OtherCar, _state.Route.AvoidanceOf(Heroine));
            Assert.IsFalse(_state.Route.CanShareTrain(Heroine));
            for (int i = 0; i < s.firstAvoidDays; i++)
            {
                Assert.AreEqual(Avoidance.OtherCar, _state.Route.AvoidanceOf(Heroine), $"換車廂的第 {i + 1} 天");
                Assert.AreEqual(Ending.None, _state.Route.EndDay(Heroine, day++));
            }
            Assert.AreEqual(Avoidance.None, _state.Route.AvoidanceOf(Heroine), "躲完了");
            Assert.AreEqual(0, _state.Relationships.Get(Heroine).wariness, "躲完之後戒心歸零：再給一次機會");
            Assert.IsTrue(_state.Route.CanShareTrain(Heroine));

            // 第二次：換班次
            Violate();
            Assert.AreEqual(Ending.None, _state.Route.EndDay(Heroine, day++));
            Assert.AreEqual(2, _state.Relationships.Get(Heroine).strikes);
            for (int i = 0; i < s.secondAvoidDays; i++)
            {
                Assert.AreEqual(Avoidance.OtherTrain, _state.Route.AvoidanceOf(Heroine), $"換班次的第 {i + 1} 天");
                Assert.AreEqual(Ending.None, _state.Route.EndDay(Heroine, day++));
            }
            Assert.AreEqual(Avoidance.None, _state.Route.AvoidanceOf(Heroine));

            // 第三次：不再出現，壞結局不等期限
            Violate();
            Assert.Less(day, s.DeadlineDay);
            Assert.AreEqual(Ending.Bad, _state.Route.EndDay(Heroine, day));
            Assert.AreEqual(Avoidance.Gone, _state.Route.AvoidanceOf(Heroine));
            Assert.AreEqual(Ending.Bad, _state.Route.Ending);
            Assert.AreEqual(day, _state.Route.EndingDay);
            Assert.IsFalse(_state.Route.CanShareTrain(Heroine));
            Assert.AreEqual(Ending.None, _state.Route.EndDay(Heroine, day + 1), "結局只發生一次");
            Assert.AreEqual(Ending.Bad, _state.Route.Ending);
        }

        [Test]
        public void Route_Deadline_FriendsOrDating_IsNormal_LoversIsGood()
        {
            int deadline = _state.Route.Settings.DeadlineDay;

            TestUtil.AdvanceTo(_state, Heroine, RelationshipStage.Friends);
            Assert.AreEqual(Ending.None, _state.Route.EndDay(Heroine, deadline - 1), "期限前一天還沒有結局");
            Assert.AreEqual(Ending.Normal, _state.Route.EndDay(Heroine, deadline));
            Assert.AreEqual(RelationshipStage.Friends, _state.Route.EndingStage);
            Assert.IsFalse(_state.Route.CanShareTrain(Heroine), "普通結局之後她調職了，不再搭這條線");

            var dating = new GameState(8, new EventDefinition[0]);
            TestUtil.AdvanceTo(dating, Heroine, RelationshipStage.Dating);
            Assert.AreEqual(Ending.Normal, dating.Route.EndDay(Heroine, deadline), "期限那天還在曖昧：普通結局");
            Assert.AreEqual(RelationshipStage.Dating, dating.Route.EndingStage);

            var lovers = new GameState(9, new EventDefinition[0], null, new RouteSettings { goodEndingCommuteDaysAfterLovers = 1000 });
            TestUtil.AdvanceTo(lovers, Heroine, RelationshipStage.Lovers);
            Assert.AreEqual(Ending.None, lovers.Route.EndDay(Heroine, deadline - 1));
            Assert.AreEqual(Ending.Good, lovers.Route.EndDay(Heroine, deadline), "期限到了已經是戀人：好結局");
            Assert.IsTrue(lovers.Route.CanShareTrain(Heroine), "好結局之後她照常通勤，可以繼續玩");
        }

        [Test]
        public void Route_GoodEnding_ComesSomeCommuteDaysAfterBecomingLovers()
        {
            RouteSettings s = _state.Route.Settings;
            TestUtil.AdvanceTo(_state, Heroine, RelationshipStage.Lovers);
            int day = 7; // 第 2 週的星期一
            Assert.AreEqual(Ending.None, _state.Route.EndDay(Heroine, day));
            Assert.AreEqual(day, _state.Route.LoversSinceDay);
            Ending reached = Ending.None;
            int commuteDays = 0;
            while (reached == Ending.None)
            {
                day = s.NextCommuteDay(day);
                commuteDays++;
                Assert.Less(commuteDays, 100);
                reached = _state.Route.EndDay(Heroine, day);
            }
            Assert.AreEqual(Ending.Good, reached);
            Assert.AreEqual(s.goodEndingCommuteDaysAfterLovers, commuteDays);
            Assert.Less(day, s.DeadlineDay, "不用等到期限");
        }

        [Test]
        public void Route_Settings_Calendar()
        {
            var s = new RouteSettings();
            Assert.AreEqual(12, s.deadlineWeek);
            Assert.AreEqual(11 * 7 + 4, s.DeadlineDay);
            Assert.AreEqual(Weekday.Friday, GameClock.WeekdayOf(s.DeadlineDay));
            Assert.IsTrue(s.IsCommuteDay(4));
            Assert.IsFalse(s.IsCommuteDay(5));
            Assert.IsFalse(s.IsCommuteDay(6));
            Assert.AreEqual(1, s.NextCommuteDay(0));
            Assert.AreEqual(7, s.NextCommuteDay(4), "星期五的下一個通勤日是星期一");
            Assert.AreEqual(5, s.CommuteDaysBetween(0, 7), "星期一之後到下星期一：二三四五、一");
            var everyDay = new RouteSettings { skipWeekends = false };
            Assert.AreEqual(5, everyDay.NextCommuteDay(4));
            Assert.AreEqual(7, everyDay.CommuteDaysBetween(0, 7));
            Assert.IsEmpty(s.Validate());
            Assert.IsNotEmpty(new RouteSettings { deadlineWeek = 0 }.Validate());
            Assert.IsNotEmpty(new RouteSettings { hintChanceDating = 1.5 }.Validate());
            Assert.Throws<ArgumentException>(() => new GameState(1, new EventDefinition[0], null, new RouteSettings { strikesForBadEnding = 0 }));
        }

        [Test]
        public void Route_CaptureAndRestore()
        {
            TestUtil.AdvanceTo(_state, Heroine, RelationshipStage.Friends);
            int deadline = _state.Route.Settings.DeadlineDay;
            _state.Route.EndDay(Heroine, deadline);
            RouteSaveData saved = _state.Route.Capture();
            var other = new GameState(1, new EventDefinition[0]);
            other.Route.Restore(saved);
            Assert.AreEqual(Ending.Normal, other.Route.Ending);
            Assert.AreEqual(deadline, other.Route.EndingDay);
            Assert.AreEqual(RelationshipStage.Friends, other.Route.EndingStage);
            other.Route.Restore(null);
            Assert.AreEqual(Ending.None, other.Route.Ending);
            Assert.AreEqual(-1, other.Route.EndingDay);
            Assert.AreEqual(-1, other.Route.LoversSinceDay);
        }

        // ---- 手機 ----

        [Test]
        public void Phone_Rides_OnePerDay_AndTallyByWeekday()
        {
            var phone = new PhoneLog();
            phone.RecordRide(0, "ontime_1840", true);   // 星期一
            phone.RecordRide(7, "ontime_1840", false);  // 星期一
            phone.RecordRide(7, "ontime_1840", true);   // 同一天再記一次：蓋掉
            phone.RecordRide(1, "ontime_1840", true);   // 星期二
            phone.RecordRide(14, "overtime_2115", false);
            Assert.AreEqual(4, phone.Rides.Count);
            phone.Tally(Weekday.Monday, "ontime_1840", out int rides, out int met);
            Assert.AreEqual(2, rides);
            Assert.AreEqual(2, met);
            phone.Tally(Weekday.Monday, "overtime_2115", out rides, out met);
            Assert.AreEqual(1, rides);
            Assert.AreEqual(0, met);
        }

        [Test]
        public void Phone_Hint_DependsOnStage_AndIsFixedForTheDay()
        {
            var s = new RouteSettings();
            int period = 0, train = 0, absent = 0, friendsNone = 0;
            for (int day = 0; day < 2000; day++)
            {
                Assert.AreEqual(HintKind.None, PhoneLog.HintFor(5, day, RelationshipStage.Chatting, true, s), "交換聯絡方式之前沒有訊息");
                HintKind friends = PhoneLog.HintFor(5, day, RelationshipStage.Friends, true, s);
                Assert.AreEqual(friends, PhoneLog.HintFor(5, day, RelationshipStage.Friends, true, s), "同一天結果固定");
                Assert.AreNotEqual(HintKind.Train, friends, "朋友只說時段");
                if (friends == HintKind.Period) period++;
                else friendsNone++;
                HintKind dating = PhoneLog.HintFor(5, day, RelationshipStage.Dating, true, s);
                Assert.AreNotEqual(HintKind.Period, dating, "曖昧以上會說哪一班");
                if (dating == HintKind.Train) train++;
                if (PhoneLog.HintFor(5, day, RelationshipStage.Lovers, false, s) == HintKind.Absent) absent++;
            }
            Assert.AreEqual(s.hintChanceFriends, period / 2000.0, 0.04);
            Assert.AreEqual(s.hintChanceDating, train / 2000.0, 0.04);
            Assert.AreEqual(s.hintChanceLovers, absent / 2000.0, 0.03);
            Assert.Greater(friendsNone, 0);
        }

        [Test]
        public void Phone_Messages_KeepTheLatest()
        {
            var phone = new PhoneLog();
            for (int i = 0; i < PhoneLog.MaxMessages + 5; i++) phone.AddMessage(i, Heroine, "訊息 " + i);
            Assert.AreEqual(PhoneLog.MaxMessages, phone.Messages.Count);
            Assert.AreEqual("訊息 5", phone.Messages[0].text);
            Assert.IsTrue(phone.HasMessage(PhoneLog.MaxMessages + 4, Heroine));
            Assert.IsFalse(phone.HasMessage(0, Heroine));
            phone.AddMessage(1, Heroine, "");
            Assert.AreEqual(PhoneLog.MaxMessages, phone.Messages.Count, "空白的訊息不記");
        }

        // ---- 心情 ----

        [Test]
        public void DailyMood_MatchesTheWeights_AndIsFixedForTheDay()
        {
            var counts = new int[4];
            const int days = 11000;
            for (int day = 0; day < days; day++)
            {
                Mood mood = DailyMood.Roll(20261205, day, Heroine);
                Assert.AreEqual(mood, DailyMood.Roll(20261205, day, Heroine));
                counts[(int)mood]++;
                // 和原本寫在通勤流程裡的算法一樣（同一份存檔、同一天的心情不能因為搬家而改變）
                int roll = DeterministicRandom.For(20261205, day, "mood:" + Heroine).NextInt(0, 11);
                Mood old = roll < 4 ? Mood.Neutral : roll < 6 ? Mood.Happy : roll < 9 ? Mood.Tired : Mood.Stressed;
                Assert.AreEqual(old, mood, $"第 {day} 天");
            }
            Assert.AreEqual(4 / 11.0, counts[(int)Mood.Neutral] / (double)days, 0.02);
            Assert.AreEqual(2 / 11.0, counts[(int)Mood.Happy] / (double)days, 0.02);
            Assert.AreEqual(3 / 11.0, counts[(int)Mood.Tired] / (double)days, 0.02);
            Assert.AreEqual(2 / 11.0, counts[(int)Mood.Stressed] / (double)days, 0.02);
        }
    }
}
