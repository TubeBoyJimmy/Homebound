using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Homebound.Core;
using Homebound.Runtime.Dialogue;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 【自動測試】BRIEF 第 6 節第 5 點：寫對話時缺的八個函式（Scripts/Runtime/Dialogue/DailyYarnActions.cs）。
    /// 沒有對話（沒有資料）時回傳預設值、不出聲；在對話裡時照遊戲的狀態回答。用假的「她的事」和一個假的對話橋（不進 Play Mode）。
    /// </summary>
    public class DailyFunctionsTests
    {
        sealed class FirstOption : IDialogueChoices
        {
            public Task<int> ChooseAsync(IReadOnlyList<string> labels, CancellationToken token) => Task.FromResult(0);
        }

        /// <summary>測試裡把對話橋設成「現在的對話」（Yarn 的函式透過它找到事件）；setter 是 internal，用反射。</summary>
        static void SetCurrent(DialogueBridge bridge)
        {
            PropertyInfo current = typeof(DialogueBridge).GetProperty(nameof(DialogueBridge.Current), BindingFlags.Public | BindingFlags.Static);
            current.GetSetMethod(true).Invoke(null, new object[] { bridge });
        }

        [TearDown]
        public void TearDown() => SetCurrent(null);

        [Test]
        public void WithoutDialogue_EveryFunctionReturnsItsDefault_Quietly()
        {
            SetCurrent(null);
            Assert.AreEqual(0, DailyYarnActions.Day());
            Assert.AreEqual(0, DailyYarnActions.Week());
            Assert.AreEqual(0, DailyYarnActions.Weekday());
            Assert.AreEqual(DailyYarnActions.NoDateYet, DailyYarnActions.DaysSinceDate(), "沒約過是 999");
            Assert.AreEqual(999, DailyYarnActions.NoDateYet);
            Assert.AreEqual(string.Empty, DailyYarnActions.LastDateVenue());
            Assert.AreEqual(0, DailyYarnActions.UnforgettableCount());
            Assert.IsFalse(DailyYarnActions.SheTreated());
            Assert.AreEqual(string.Empty, DailyYarnActions.LastTopicCategory());
            Assert.IsFalse(DailyYarnActions.FollowupPending());
            Assert.AreEqual(string.Empty, DailyYarnActions.NightKind());
            Assert.AreEqual(0, DailyYarnActions.DayVariant("x", 3));
            // 指令沒有對話時什麼都不做（不丟例外）
            Assert.DoesNotThrow(() => DailyYarnActions.DailyReply("warm"));
            Assert.DoesNotThrow(() => DailyYarnActions.FollowupHeard());
            Assert.DoesNotThrow(() => DailyYarnActions.BuyDrink("cocoa"));
            Assert.DoesNotThrow(() => DailyYarnActions.DailyBonus("wake"));
        }

        [Test]
        public void InsideADialogue_DayWeekWeekday_DatesTreatAndTopicCategory()
        {
            GameState state = StoryTestUtil.NewState(RelationshipStage.Chatting);
            StoryState story = state.Story;
            // 第 10 天（從 0 算是第 9 天）＝第 2 週星期三
            EventSession session = state.BeginEvent(StoryTestUtil.Talk, 9);
            var bridge = new DialogueBridge(session, new FirstOption(), null, topicPlace: () => (StoryCatalog.Platform, string.Empty));
            SetCurrent(bridge);
            Assert.AreEqual(10, DailyYarnActions.Day(), "從 1 算");
            Assert.AreEqual(2, DailyYarnActions.Week());
            Assert.AreEqual(3, DailyYarnActions.Weekday(), "1 星期一 … 7 星期日");
            Assert.AreEqual(999, DailyYarnActions.DaysSinceDate(), "還沒約過");
            Assert.AreEqual(string.Empty, DailyYarnActions.LastDateVenue());
            Assert.AreEqual(string.Empty, DailyYarnActions.LastTopicCategory(), "還沒聊");

            // 選一個話題：剛聊的那一類
            bridge.OpenTopics();
            Assert.Greater(bridge.TopicCount, 0, "假資料在月台有話題可以聊");
            string topicId = story.RoundOffer(TopicEncounterOf(bridge))[0].Id;
            bridge.PickTopic(1);
            FactInfo fact = story.Catalog.Fact(story.Catalog.Topic(topicId).FactId);
            Assert.AreEqual(fact.Category.ToString(), DailyYarnActions.LastTopicCategory());
            session.End();

            // 約會：第 4 天去了公園；今天第 9 天 → 5 天前；她請客
            story.BeginDate("park", 4);
            story.FinishDate();
            EventSession later = state.BeginEvent(StoryTestUtil.Talk, 9);
            SetCurrent(new DialogueBridge(later, new FirstOption(), null));
            Assert.AreEqual(5, DailyYarnActions.DaysSinceDate());
            Assert.AreEqual("park", DailyYarnActions.LastDateVenue());
            Assert.IsFalse(DailyYarnActions.SheTreated(), "沒有在約會");
            story.TrySpend(9, story.Money, "【自動測試】把錢花光");
            story.BeginDate("aquarium", 9);
            Assert.IsTrue(DailyYarnActions.SheTreated(), "錢不夠付水族館：她請客");
            Assert.AreEqual(5, DailyYarnActions.DaysSinceDate(), "正在進行的這一次不算「上一次」");
            Assert.AreEqual(0, DailyYarnActions.UnforgettableCount());
            Assert.IsTrue(story.AddMemory("unforgettable_park", 4));
            Assert.AreEqual(1, DailyYarnActions.UnforgettableCount());
            story.FinishDate();
            Assert.AreEqual(0, DailyYarnActions.DaysSinceDate(), "今天約會過是 0");
            Assert.AreEqual("aquarium", DailyYarnActions.LastDateVenue());
            later.End();
        }

        [Test]
        public void ReplyAndFollowup_ThroughTheDialogueCommands()
        {
            GameState state = StoryTestUtil.NewState(RelationshipStage.Friends);
            state.Story.RecordNightMessage(3, "woke");
            EventSession reply = state.BeginEvent(StoryTestUtil.Talk, 4);
            SetCurrent(new DialogueBridge(reply, new FirstOption(), null));
            Assert.AreEqual("woke", DailyYarnActions.NightKind());
            DailyYarnActions.DailyReply("sticker");
            Assert.AreEqual("sticker", state.Story.ReplyId);
            Assert.IsTrue(DailyYarnActions.FollowupPending(), "同一個早上就遇到她（隔天的通勤）：她接一句");
            Assert.AreEqual("woke", DailyYarnActions.FollowupKind());
            Assert.AreEqual("sticker", DailyYarnActions.FollowupReply());
            DailyYarnActions.FollowupHeard();
            Assert.IsFalse(DailyYarnActions.FollowupPending());
            reply.End();
            Assert.AreEqual(DailyYarnActions.DayVariant("a", 3), DailyYarnActions.DayVariant("a", 3), "同一天一樣");
        }

        static TopicEncounter TopicEncounterOf(DialogueBridge bridge)
        {
            FieldInfo field = typeof(DialogueBridge).GetField("_encounter", BindingFlags.NonPublic | BindingFlags.Instance);
            return (TopicEncounter)field.GetValue(bridge);
        }
    }
}
