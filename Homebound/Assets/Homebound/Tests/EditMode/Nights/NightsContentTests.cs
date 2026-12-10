using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using Homebound.Core;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Content;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode.Nights
{
    /// <summary>
    /// 【自動測試】第八批 W4-B（nights）：兩個事件、一個同意請求的定義檔，和規則核心怎麼回答它們（不進 Play Mode）。
    /// <list type="bullet">
    /// <item>E5（車上的那一段）：只在營運中的車廂、末班車、Public、曖昧以上；不是自動事件、不限一次（婉拒之後還會再問）；機廠醒來過（旗標）就不再發生。</item>
    /// <item>E5 機廠的那一段（程式裡的定義）：只在機廠的車廂、Private、整份存檔一次。</item>
    /// <item>E6：只在受困的電梯、Private、整份存檔一次、一半的機會（同一份存檔、同一天結果一樣）；不是自動事件。</item>
    /// <item>lean_on_shoulder：合格（R6：有會說「現在不要」的心情）、累的時候她照樣會問（E5 就是她累的那一天）、你只能回答不能開口、
    /// 答應之後的同行目的地是機廠（Private、登記過、沒有替代的目的地，R17）；睡著的時候她不會提出（R8）。</item>
    /// <item>兩個地點都是 Private、不掛乘客系統（R18）。</item>
    /// </list>
    /// </summary>
    public class NightsContentTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";

        static ContentLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            return library;
        }

        static EventDefinition Event(ContentLibrary library, string id)
        {
            EventDefinition e = library.EventDefinitions().SingleOrDefault(x => x.id == id);
            Assert.IsNotNull(e, $"內容清單裡沒有事件 {id}");
            return e;
        }

        static ConsentRequestDefinition Lean(ContentLibrary library)
        {
            ConsentRequestDefinition r = library.ConsentDefinitions().SingleOrDefault(x => x.id == E5LastTrain.RequestId);
            Assert.IsNotNull(r, "內容清單裡沒有同意請求 lean_on_shoulder");
            return r;
        }

        [Test]
        public void E5_OnTheTrain_LastTrainOnly_Public_DatingUp_NotAuto_NotOnce_BlockedAfterTheDepot()
        {
            ContentLibrary library = Library();
            EventDefinition e = Event(library, E5LastTrain.EventId);
            CollectionAssert.AreEqual(new[] { EventRunner.TrainCarLocationId }, e.locationIds);
            CollectionAssert.AreEqual(new[] { DeparturePeriod.LastTrain }, e.periods);
            Assert.AreEqual(PrivacyRequirement.PublicOnly, e.requiredPrivacy, "她問能不能靠一下是在營運中的車廂（R16：靠肩要經過同意，Public）");
            Assert.IsTrue(e.requiresCharacterPresent);
            Assert.AreEqual(RelationshipStage.Dating, e.minimumStage);
            Assert.IsFalse(e.oncePerSave, "婉拒之後，之後條件符合還會再問（整份存檔一次看的是機廠的那一段）");
            CollectionAssert.Contains(e.forbiddenFlags, E5DepotNight.DoneFlag, "機廠醒來過就不再發生");
            Assert.AreEqual(1.0, e.chance, "條件都符合的第一次就發生（不擲骰子）");
            Assert.IsFalse(CommuteLoop.IsAutoEvent(e.id), "不在一般的自動事件裡（由通勤流程判斷）");
            Assert.IsTrue(EventRunner.HasScript(e.id));

            EventDefinition depot = E5DepotNight.Definition;
            CollectionAssert.AreEqual(new[] { CommuteLoop.DepotCarId }, depot.locationIds);
            Assert.AreEqual(PrivacyRequirement.PrivateOnly, depot.requiredPrivacy);
            Assert.IsTrue(depot.oncePerSave);
            CollectionAssert.IsEmpty(EventDirector.Validate(new[] { depot }));
        }

        [Test]
        public void E6_StuckElevatorOnly_Private_Once_HalfChance_NotAuto()
        {
            ContentLibrary library = Library();
            EventDefinition e = Event(library, E6StuckElevator.EventId);
            CollectionAssert.AreEqual(new[] { CommuteLoop.StuckElevatorId }, e.locationIds);
            Assert.AreEqual(PrivacyRequirement.PrivateOnly, e.requiredPrivacy);
            Assert.IsTrue(e.requiresCharacterPresent);
            Assert.IsTrue(e.oncePerSave, "整份存檔只發生一次");
            Assert.AreEqual(0.5, e.chance, 1e-9, "符合條件的每一次有一半的機會");
            Assert.AreEqual(RelationshipStage.Dating, e.minimumStage, "她答應來你家是曖昧以上");
            Assert.IsFalse(CommuteLoop.IsAutoEvent(e.id));
            Assert.IsTrue(EventRunner.HasScript(e.id));
        }

        /// <summary>一半的機會：照存檔種子＋天數（同一天擲兩次結果一樣），兩百天裡大約一半；不同的種子，那幾天不一樣。</summary>
        [Test]
        public void E6_HalfChance_IsDeterministicPerSaveAndDay_AndAboutHalf()
        {
            ContentLibrary library = Library();
            int hits = 0;
            var first = new List<int>();
            for (int day = 0; day < 200; day++)
            {
                var state = new GameState(77, library.EventDefinitions(), library.ConsentDefinitions(), library.RouteSettings());
                SetHer(state, RelationshipStage.Lovers);
                bool a = Roll(state, day), b = Roll(state, day);
                Assert.AreEqual(a, b, "同一份存檔、同一天，結果一樣");
                if (a)
                {
                    hits++;
                    if (first.Count < 5) first.Add(day);
                }
            }
            Assert.That(hits, Is.InRange(70, 130), $"兩百天裡大約一半（現在 {hits}）");
            var other = new GameState(78, library.EventDefinitions(), library.ConsentDefinitions(), library.RouteSettings());
            SetHer(other, RelationshipStage.Lovers);
            var otherFirst = new List<int>();
            for (int day = 0; day < 200 && otherFirst.Count < 5; day++)
                if (Roll(other, day)) otherFirst.Add(day);
            CollectionAssert.AreNotEqual(first, otherFirst, "換一份存檔（種子），卡住的日子不一樣");
        }

        static bool Roll(GameState state, int day)
        {
            var context = new EventContext
            {
                Seed = state.Seed, Day = day, SlotId = NightsSpec.ElevatorSlotId, LocationId = CommuteLoop.StuckElevatorId,
                Privacy = LocationPrivacy.Private, Period = DeparturePeriod.OnTime, CharacterPresent = true,
            };
            return state.Events.Select(context, e => e.id == E6StuckElevator.EventId) != null;
        }

        static void SetHer(GameState state, RelationshipStage stage, Mood mood = Mood.Neutral)
        {
            List<RelationshipState> states = state.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == CharacterIds.Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = CharacterIds.Heroine });
            her.stage = stage;
            her.affection = 30;
            her.trust = 20;
            state.Relationships.Restore(states);
            state.Relationships.SetMood(CharacterIds.Heroine, mood);
        }

        [Test]
        public void LeanOnShoulder_Valid_SheAsksWhenTired_YouOnlyAnswer_CompanyToTheDepot_NoAlternatives()
        {
            ContentLibrary library = Library();
            ConsentRequestDefinition r = Lean(library);
            CollectionAssert.IsEmpty(r.Validate(), "合格（R6：至少一個她會說「現在不要」的心情）");
            Assert.IsFalse(r.declineMoods.Contains(Mood.Tired), "E5 是她很累的那一天：累的時候她照樣會問");
            Assert.IsNotEmpty(r.declineMoods);
            Assert.IsFalse(r.isMilestone);
            Assert.AreEqual(RelationshipStage.Dating, r.minimumStage);
            Assert.AreEqual(RelationshipStage.Dating, r.askMinimumStage);
            Assert.AreEqual(CommuteLoop.DepotCarId, r.companionDestination, "答應之後她和你一起坐到機廠：同行的目的地是機廠的車廂");
            CollectionAssert.IsEmpty(r.alternativeDestinations, "Private 的目的地不能有替代的目的地（R17）");
            LocationDefinition depot = library.FindLocation(r.companionDestination);
            Assert.IsNotNull(depot, "機廠的車廂登記在內容清單裡");
            Assert.AreEqual(LocationPrivacy.Private, depot.privacy);
            Assert.IsFalse(depot.hasPassengers, "機廠的車廂不掛乘客系統（R18）");
            LocationDefinition stuck = library.FindLocation(CommuteLoop.StuckElevatorId);
            Assert.IsNotNull(stuck);
            Assert.AreEqual(LocationPrivacy.Private, stuck.privacy);
            Assert.IsFalse(stuck.hasPassengers, "受困的電梯不掛乘客系統（R18）");
        }

        /// <summary>
        /// 規則核心怎麼回答：曖昧、她累 → 她會提出；你答應 → 同行到機廠（ConsentResolved：提出的是她、回答的是你）；你婉拒 → 沒有同行、不扣分（R6）。
        /// 有人睡著 → 她不會提出（R8）。還不到曖昧 → 她不會提出。
        /// </summary>
        [Test]
        public void LeanOnShoulder_TheGateAnswers_SheOffers_YouAcceptOrDecline_NothingWhileAsleep()
        {
            ContentLibrary library = Library();
            var state = new GameState(5, library.EventDefinitions(), library.ConsentDefinitions(), library.RouteSettings());
            SetHer(state, RelationshipStage.Dating, Mood.Tired);
            var resolved = new List<ConsentResolution>();
            state.Signals.ConsentResolved += resolved.Add;
            EventDefinition e5 = Event(library, E5LastTrain.EventId);

            EventSession declined = state.BeginEvent(e5, 3);
            ConsentOffer offer = declined.Offer(E5LastTrain.RequestId);
            Assert.IsNotNull(offer, "曖昧、她累：她會問能不能靠一下");
            RelationshipState before = state.Relationships.Get(CharacterIds.Heroine).Clone();
            ConsentResolution no = declined.Answer(offer, false);
            Assert.AreEqual(ConsentOutcome.Declined, no.Outcome);
            Assert.IsNull(state.Company.Current, "你婉拒了：沒有同行");
            RelationshipState after = state.Relationships.Get(CharacterIds.Heroine);
            Assert.AreEqual(before.trust, after.trust, "婉拒不扣分");
            Assert.AreEqual(before.affection, after.affection);
            Assert.AreEqual(before.wariness, after.wariness);
            declined.End();

            EventSession accepted = state.BeginEvent(e5, 4);
            ConsentResolution yes = accepted.Answer(accepted.Offer(E5LastTrain.RequestId), true);
            Assert.AreEqual(ConsentOutcome.Accepted, yes.Outcome);
            Assert.AreEqual(CharacterIds.Heroine, yes.InitiatorId, "提出的是她");
            Assert.AreEqual(CharacterIds.Player, yes.ResponderId, "回答的是你");
            Assert.AreEqual(CommuteLoop.DepotCarId, state.Company.Current.DestinationId);
            Assert.AreEqual(4, state.Company.Current.Day);
            Assert.IsTrue(state.Company.Allows(CharacterIds.Heroine, CommuteLoop.DepotCarId, 4), "她能進機廠的車廂：因為她答應的那件事（R17）");
            Assert.IsFalse(state.Company.Allows(CharacterIds.Heroine, CommuteLoop.DepotCarId, 5), "隔天就不算（R11）");
            accepted.End();
            CollectionAssert.AreEqual(new[] { ConsentOutcome.Declined, ConsentOutcome.Accepted }, resolved.Select(x => x.Outcome), "ConsentResolved 由同意閘門發出，兩次都有");

            EventSession asleep = state.BeginEvent(e5, 6);
            asleep.CharacterCondition = ParticipantCondition.Asleep;
            Assert.IsNull(asleep.Offer(E5LastTrain.RequestId), "她睡著了：不會提出任何事（R8）");
            asleep.CharacterCondition = ParticipantCondition.Awake;
            asleep.PlayerCondition = ParticipantCondition.Asleep;
            Assert.IsNull(asleep.Offer(E5LastTrain.RequestId), "你睡著了：閘門一樣是關的");
            asleep.End();

            SetHer(state, RelationshipStage.Friends, Mood.Tired);
            EventSession early = state.BeginEvent(e5, 7);
            Assert.IsNull(early.Offer(E5LastTrain.RequestId), "還不到曖昧：她不會問");
            Assert.IsFalse(early.CanAsk(E5LastTrain.RequestId), "你也不能開口問（她問、你回答）");
            early.End();
        }

        /// <summary>E5 那一段的事件導演的條件：營運中的車廂、末班車、曖昧；機廠醒來過（旗標）就不會再開始。</summary>
        [Test]
        public void E5_DirectorConditions_LastTrainDatingTrainCar_FlagBlocksIt()
        {
            ContentLibrary library = Library();
            var state = new GameState(5, library.EventDefinitions(), library.ConsentDefinitions(), library.RouteSettings());
            SetHer(state, RelationshipStage.Dating, Mood.Tired);
            EventDefinition e5 = Event(library, E5LastTrain.EventId);
            var context = new EventContext { Seed = 5, Day = 3, LocationId = EventRunner.TrainCarLocationId, Privacy = LocationPrivacy.Public, Period = DeparturePeriod.LastTrain, CharacterPresent = true };
            Assert.IsNull(state.Events.WhyNotEligible(e5, context));
            context.Period = DeparturePeriod.Overtime;
            Assert.IsNotNull(state.Events.WhyNotEligible(e5, context), "加班的班次不算");
            context.Period = DeparturePeriod.LastTrain;
            context.LocationId = CommuteLoop.DepotCarId;
            context.Privacy = LocationPrivacy.Private;
            Assert.IsNotNull(state.Events.WhyNotEligible(e5, context), "車上的那一段只在營運中的車廂");
            context.LocationId = EventRunner.TrainCarLocationId;
            context.Privacy = LocationPrivacy.Public;
            state.Relationships.SetFlag(CharacterIds.Heroine, E5DepotNight.DoneFlag);
            Assert.IsNotNull(state.Events.WhyNotEligible(e5, context), "機廠醒來過：不再發生");
        }
    }
}
