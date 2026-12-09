using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using Homebound.Core;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Content;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 對話那一層的「她的事」（第八批，DialogueBridge）：錢不夠的去處不能選、說得出差多少；對話的 learn 照節點算是怎麼知道的；
    /// 話題的選單在哪個事件算哪裡。用真的內容清單和假的「她的事」。
    /// </summary>
    public class StoryBridgeTests
    {
        sealed class FirstOption : IDialogueChoices
        {
            public Task<int> ChooseAsync(IReadOnlyList<string> labels, CancellationToken token) => Task.FromResult(0);
        }

        static ContentLibrary Library() => AssetDatabase.LoadAssetAtPath<ContentLibrary>("Assets/Homebound/Content/ContentLibrary.asset");

        /// <summary>曖昧、她答應了 go_out 的那個事件；錢包剩 money 圓。</summary>
        static (GameState state, EventSession session) AcceptedGoOut(ContentLibrary library, int money)
        {
            var state = new GameState(9, library.EventDefinitions(), library.ConsentDefinitions(), library.RouteSettings(), StoryFakeData.Catalog(string.Empty));
            TestUtil.AdvanceTo(state, CharacterIds.Heroine, RelationshipStage.Dating);
            state.Relationships.SetMood(CharacterIds.Heroine, Mood.Neutral);
            state.Story.TrySpend(0, state.Story.Money - money, "【自動測試】");
            EventSession session = state.BeginEvent(state.Events.Events.First(e => e.id == E11AfterWorkInvite.EventId), 3);
            Assert.IsTrue(session.Ask("go_out").IsAccepted, "測試準備：她答應 go_out");
            return (state, session);
        }

        static DialogueBridge Bridge(EventSession session, ContentLibrary library, string currentNode = "")
        {
            return new DialogueBridge(session, new FirstOption(), null, null, default, () => DeparturePeriod.OnTime,
                (id, p) => DateSpots.WhyNotDestination(id, library.FindLocation(id), p), currentNode: () => currentNode,
                topicPlace: () => StoryHooks.PlaceFor(session));
        }

        [Test]
        public void NotEnoughMoney_ThatPlaceCannotBeChosen_AndTheMenuSaysHowMuchIsMissing()
        {
            ContentLibrary library = Library();
            var (_, session) = AcceptedGoOut(library, 2000);
            DialogueBridge bridge = Bridge(session, library);
            Assert.IsTrue(bridge.CanGo("park"), "公園 300 圓：付得起");
            Assert.IsFalse(bridge.CanGo("aquarium"), "水族館 4400 圓：錢不夠");
            StringAssert.Contains("錢不夠", bridge.WhyNotGo("aquarium"));
            StringAssert.Contains("2400", bridge.WhyNotGo("aquarium"), "說得出還差多少");
            Assert.IsTrue(bridge.CanGo("cafe"), "主要的目的地不擋（到了付不出來時她請客）");
            StringAssert.Contains("差 2400 圓", bridge.ShortPlaces);
            StringAssert.Contains("水族館", bridge.ShortPlaces);
            StringAssert.Contains("餐廳差 1600 圓", bridge.ShortPlaces);
            Assert.AreEqual(2, bridge.OpenSpots, "選得了的只剩咖啡廳、公園（水族館、餐廳、電影院錢不夠）");
            session.End();
        }

        [Test]
        public void Learn_FromATopicNode_CountsAsTopic_FromAnActivityNode_ShallowOnly()
        {
            ContentLibrary library = Library();
            var (state, session) = AcceptedGoOut(library, 10000);
            Bridge(session, library, "Topic_ask_likes_hot_cocoa").Learn("likes_hot_cocoa");
            Assert.AreEqual("topic", state.Story.KnownFacts.Single(f => f.id == "likes_hot_cocoa").via);
            Bridge(session, library, "Fixture_Topic_ask_x").Learn("works_planning");
            Assert.AreEqual("topic", state.Story.KnownFacts.Single(f => f.id == "works_planning").via, "測試的假節點也算話題");
            Bridge(session, library, "Act_aquarium_big_tank").Learn("transfer_offer");
            Assert.IsFalse(state.Story.Knows("transfer_offer"), "活動的節點裡知道不了深的事（深的事只能聊出來）");
            Bridge(session, library, "E9_Confess").Learn("transfer_offer");
            Assert.AreEqual("event", state.Story.KnownFacts.Single(f => f.id == "transfer_offer").via, "事件裡她自己說的可以是深的事");
            session.End();
        }

        [Test]
        public void TopicPlaces_FollowTheEvent()
        {
            ContentLibrary library = Library();
            var state = new GameState(9, library.EventDefinitions(), library.ConsentDefinitions(), library.RouteSettings(), StoryFakeData.Catalog(string.Empty));
            EventSession platform = state.BeginEvent(state.Events.Events.First(e => e.id == E10PlatformMeet.EventId), 0);
            Assert.AreEqual((StoryCatalog.Platform, ""), StoryHooks.PlaceFor(platform));
            platform.End();
            EventSession overtime = state.BeginEvent(state.Events.Events.First(e => e.id == E4OvertimeMeet.EventId), 0);
            Assert.AreEqual((StoryCatalog.Overtime, ""), StoryHooks.PlaceFor(overtime));
            overtime.End();
            EventSession chat = state.BeginEvent(TrainChat.Definition, 0);
            Assert.AreEqual((StoryCatalog.Train, ""), StoryHooks.PlaceFor(chat));
            chat.End();
            state.Story.BeginDate("aquarium", 0);
            EventSession date = state.BeginEvent(state.Events.Events.First(e => e.id == E16AquariumDate.EventId), 0);
            Assert.AreEqual((StoryCatalog.Date, "aquarium"), StoryHooks.PlaceFor(date));
            date.End();
            EventSession farewell = state.BeginEvent(state.Events.Events.First(e => e.id == E9Farewell.EventId), 0);
            Assert.AreEqual((string.Empty, string.Empty), StoryHooks.PlaceFor(farewell), "道別不擺話題");
            farewell.End();
            foreach (DateSpot spot in DateSpots.All)
                Assert.IsNotEmpty(StoryHooks.MainActivity(spot.LocationId), $"{spot.LocationId} 坐下時做的那件事");
        }
    }
}
