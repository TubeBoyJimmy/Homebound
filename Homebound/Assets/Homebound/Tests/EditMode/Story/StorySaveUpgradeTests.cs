using System.Linq;
using NUnit.Framework;
using Homebound.Core;
using Homebound.Runtime.Save;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 存檔第 3 版（第八批）：舊的存檔讀得進來、升級（她的事從「什麼都還不知道」開始、錢包是一開始的錢）、存出去再讀進來一樣，
    /// 而且升級之後可以繼續玩。輸入是使用者真正的存檔的複本（tools-spine/fixtures/save_slot1.json，第 2 天、點頭之交；內容抄在這裡，
    /// 測試不讀任何真的存檔）。
    /// </summary>
    public class StorySaveUpgradeTests
    {
        /// <summary>使用者的存檔（2026-12-10 的複本，第 1 版的格式）。</summary>
        const string UserSave = @"{
    ""version"": 1,
    ""seed"": 20261205,
    ""day"": 1,
    ""minuteOfDay"": 1050,
    ""relationships"": [
        {
            ""characterId"": ""heroine"",
            ""familiarity"": 5,
            ""affection"": 5,
            ""trust"": 3,
            ""mood"": 2,
            ""stage"": 1,
            ""flags"": [
                ""e1_badge_returned""
            ]
        }
    ],
    ""firedEvents"": [
        {
            ""eventId"": ""E1_dropped_badge"",
            ""day"": 0
        },
        {
            ""eventId"": ""E10_platform_meet"",
            ""day"": 0
        },
        {
            ""eventId"": ""E2_give_up_seat"",
            ""day"": 0
        }
    ]
}";

        static readonly EventDefinition[] Events =
        {
            new EventDefinition { id = "E1_dropped_badge" }, new EventDefinition { id = "E10_platform_meet" }, new EventDefinition { id = "E2_give_up_seat" },
        };

        [Test]
        public void UsersSave_Version1_UpgradesToVersion3_WithStoryDefaults()
        {
            var serializer = new JsonSaveSerializer();
            SaveData data = serializer.Deserialize(UserSave);
            Assert.AreEqual(3, SaveData.CurrentVersion);
            Assert.AreEqual(SaveData.CurrentVersion, data.version);
            Assert.IsNotNull(data.story);
            Assert.AreEqual(StoryRules.DefaultStartingMoney, data.story.money, "錢包是一開始的錢");
            Assert.IsEmpty(data.story.facts);
            Assert.IsEmpty(data.story.memories);
            Assert.IsEmpty(data.story.dates);
            Assert.AreEqual(-1, data.story.saturdayDay);

            GameState state = GameState.Restore(data, Events, StoryTestUtil.Requests(), null, StoryFakeData.Catalog(string.Empty));
            RelationshipState her = state.Relationships.Get(CharacterIds.Heroine);
            Assert.AreEqual(RelationshipStage.Acquaintance, her.stage, "點頭之交");
            Assert.AreEqual((5, 5, 3), (her.familiarity, her.affection, her.trust), "原本的數值都在");
            Assert.AreEqual(0, her.giftAffection);
            Assert.AreEqual(1, state.Clock.Day, "第 2 天");
            Assert.AreEqual(3, state.Events.History.Count);
            Assert.AreEqual(StoryRules.DefaultStartingMoney, state.Story.Money);
            Assert.AreEqual(0, state.Story.KnownCount);
        }

        [Test]
        public void UsersSave_AfterUpgrade_RoundTripsAndKeepsPlaying()
        {
            var serializer = new JsonSaveSerializer();
            GameState state = GameState.Restore(serializer.Deserialize(UserSave), Events, StoryTestUtil.Requests(), null, StoryFakeData.Catalog(string.Empty));
            // 繼續玩：知道一件事、用上、一天的收入、聊一個話題
            state.Story.Learn("likes_hot_cocoa", 1, LearnWays.Topic);
            state.Story.Use("likes_hot_cocoa", 1);
            state.Story.EarnWorkday(1, DeparturePeriod.OnTime);
            state.Story.Pick(state.Story.OpenEncounter(StoryCatalog.Platform, string.Empty, 1), 1);
            string json = serializer.Serialize(state.Capture());
            StringAssert.Contains("\"version\": 3", json);
            GameState again = GameState.Restore(serializer.Deserialize(json), Events, StoryTestUtil.Requests(), null, StoryFakeData.Catalog(string.Empty));
            Assert.AreEqual(json, serializer.Serialize(again.Capture()), "讀回來再存一次，內容完全相同");
            Assert.IsTrue(again.Story.Knows("likes_hot_cocoa"));
            // 第八批 W4-H：準時下班的收入照規則（2,000 → 1,000），不寫死
            Assert.AreEqual(StoryRules.DefaultStartingMoney + again.Story.Rules.incomeOnTime, again.Story.Money);
            Assert.AreEqual(again.Relationships.Get(CharacterIds.Heroine).affection, state.Relationships.Get(CharacterIds.Heroine).affection);
        }

        [Test]
        public void Version2Save_UpgradesToo_AndAMissingStorySectionIsNotAProblem()
        {
            var state = new GameState(5, Events);
            SaveData v2 = state.Capture();
            v2.version = 2;
            v2.story = null;
            string json = new JsonSaveSerializer().Serialize(v2).Replace("\"story\"", "\"notStory\"");
            SaveData upgraded = new JsonSaveSerializer().Deserialize(json);
            Assert.AreEqual(SaveData.CurrentVersion, upgraded.version);
            Assert.AreEqual(StoryRules.DefaultStartingMoney, upgraded.story.money);
            Assert.IsNotNull(upgraded.story.ledger);
            Assert.IsNotNull(upgraded.story.inventory);
            Assert.IsTrue(upgraded.relationships.All(r => r.giftAffection == 0));
        }
    }
}
