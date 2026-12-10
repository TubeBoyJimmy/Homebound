using System.Collections.Generic;
using Homebound.Core;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>【自動測試】「她的事」這一層的測試共用的東西：一份用假資料的遊戲狀態、和內容清單一樣的同意請求。</summary>
    static class StoryTestUtil
    {
        public const string Heroine = CharacterIds.Heroine;

        /// <summary>和內容清單（Content/ConsentRequests）一樣的幾個同意請求（數字照 2026-12-10 的定義檔）。</summary>
        public static List<ConsentRequestDefinition> Requests()
        {
            return new List<ConsentRequestDefinition>
            {
                new ConsentRequestDefinition
                {
                    id = "exchange_contacts", askMinimumStage = RelationshipStage.Chatting, minimumStage = RelationshipStage.Chatting,
                    minimumAffection = 6, declineMoods = { Mood.Stressed }, isMilestone = true, milestoneStage = RelationshipStage.Friends,
                },
                new ConsentRequestDefinition
                {
                    id = "first_date", askMinimumStage = RelationshipStage.Friends, minimumStage = RelationshipStage.Friends, minimumAffection = 10,
                    declineMoods = { Mood.Tired, Mood.Stressed }, isMilestone = true, milestoneStage = RelationshipStage.Dating, companionDestination = "cafe",
                },
                new ConsentRequestDefinition
                {
                    id = "confess", askMinimumStage = RelationshipStage.Dating, minimumStage = RelationshipStage.Dating, minimumAffection = 26,
                    minimumTrust = 12, declineMoods = { Mood.Stressed }, isMilestone = true, milestoneStage = RelationshipStage.Lovers,
                },
                new ConsentRequestDefinition
                {
                    id = "come_over", askMinimumStage = RelationshipStage.Dating, minimumStage = RelationshipStage.Dating, minimumAffection = 30,
                    minimumTrust = 18, declineMoods = { Mood.Tired, Mood.Stressed }, companionDestination = "his_room",
                },
            };
        }

        public static readonly EventDefinition Talk = new EventDefinition { id = "story_test_talk" };

        /// <summary>用假資料（或給的資料）的遊戲狀態；關係推到 stage，心情是 mood。</summary>
        public static GameState NewState(RelationshipStage stage = RelationshipStage.Recognized, StoryCatalog catalog = null, StoryRules rules = null,
            Mood mood = Mood.Neutral, int seed = 7)
        {
            // 第八批 W4-H：沒給規則時用「假資料用的規則」（里程碑的條件照假資料的大小，其他數字照遊戲的預設；見 BalanceLab.FakeDataRules）
            var state = new GameState(seed, new[] { Talk }, Requests(), null, catalog ?? StoryFakeData.Catalog(string.Empty), rules ?? BalanceLab.FakeDataRules());
            TestUtil.AdvanceTo(state, Heroine, stage);
            state.Relationships.SetMood(Heroine, mood);
            return state;
        }

        public static RelationshipState Her(GameState state) => state.Relationships.Get(Heroine);

        /// <summary>讓玩家知道這些事（走正規的 Learn，算是事件裡她說的）。</summary>
        public static void Know(GameState state, int day, params string[] facts)
        {
            foreach (string id in facts) state.Story.Learn(id, day, LearnWays.Event);
        }
    }
}
