using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Dialogue;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 「她的事」的資料（第八批）：檢查器（STORY-DATA.md 的每一條約定）、讀資料（缺的、空的、壞掉的檔：遊戲照樣開、Console 只有一則說明）。
    /// </summary>
    public class StoryDataTests
    {
        static List<StoryIssue> Errors(StoryContentData data) => StoryValidator.Validate(data).Where(i => i.IsError).ToList();

        [Test]
        public void FakeData_HasNoErrors_AndIsAboutTheAgreedSize()
        {
            StoryContentData data = StoryFakeData.Build(string.Empty);
            List<StoryIssue> issues = StoryValidator.Validate(data);
            CollectionAssert.IsEmpty(issues.Where(i => i.IsError).Select(i => i.ToString()), "假資料照合約寫：沒有錯誤");
            var catalog = new StoryCatalog(data);
            Assert.AreEqual(40, catalog.Facts.Count);
            Assert.AreEqual(40, catalog.Topics.Count);
            Assert.AreEqual(10, catalog.Venues.Count);
            Assert.AreEqual(20, catalog.Items.Count);
            Assert.GreaterOrEqual(catalog.SmallTalk.Count, StoryValidator.MinSmallTalk);
            Assert.IsTrue(catalog.HasStoryLayer);
            foreach (VenueInfo v in catalog.Venues)
                CollectionAssert.AreEquivalent(StoryCatalog.KnownActivityIds[v.Id], v.Activities.Select(a => a.Id), $"{v.Id} 的活動 id 照 STORY-DATA.md §9");
        }

        [Test]
        public void Validator_CatchesEachKindOfMistake_InPlainChinese()
        {
            StoryContentData data = StoryFakeData.Build(string.Empty);
            data.facts.facts.Add(new FactData { id = "Bad-Id", category = "Like", depth = 1, minStage = 1, note = "【自動測試】", learn = { "topic" } });
            data.facts.facts.Add(new FactData { id = "likes_hot_cocoa", category = "Like", depth = 1, minStage = 1, note = "【自動測試】重複", learn = { "topic" } });
            data.facts.facts.Add(new FactData { id = "no_way", category = "Hobby", depth = 4, minStage = 9, note = "", learn = { "guess" } });
            data.topics.topics.Add(new TopicData { id = "ask_missing", prompt = "【自動測試】", fact = "not_a_fact", minStage = 1, where = { "office" }, node = "Topic_ask_missing" });
            data.topics.topics.Add(new TopicData { id = "ask_too_early", prompt = "【自動測試】", fact = "transfer_offer", minStage = 1, where = { "train" }, node = "Wrong_Node" });
            data.venues.venues.First(v => v.id == "aquarium").activities[0].reveals = "transfer_offer";
            data.venues.venues.First(v => v.id == "park").fit.Add(new FitData { fact = "likes_quiet_places", score = 7 });
            data.items.items.Add(new ItemData { id = "bad_wish", name = "【自動測試】", price = 100, shop = "moon", fit = new List<FitData>(), wishFact = "likes_hot_cocoa" });
            data.memories.memories.Add(new MemoryData { id = "first_somewhere", kind = "FirstVisit", venue = "cafe", title = "【自動測試】", text = "", callbackNode = "" });
            List<string> errors = Errors(data).Select(i => i.ToString()).ToList();
            void Has(string part) => Assert.IsTrue(errors.Any(e => e.Contains(part)), $"應該要抓到「{part}」：\n" + string.Join("\n", errors));
            Has("Bad-Id");
            Has("重複");
            Has("category「Hobby」");
            Has("depth");
            Has("minStage 要在 0–5");
            Has("learn 裡的「guess」");
            Has("fact「not_a_fact」不在 facts.json");
            Has("where 的「office」");
            Has("比那件事的 minStage");
            Has("node 要是 Topic_ask_too_early");
            Has("是深的事（深的事只能聊出來）");
            Has("超出 −2 到 +3");
            Has("shop「moon」");
            Has("不是 Wish 類的事");
            Has("first_cafe");
            Assert.IsTrue(errors.All(e => Regex.IsMatch(e, @"\p{IsCJKUnifiedIdeographs}")), "問題是白話的中文句子");
        }

        [Test]
        public void Validator_WarnsWhenAPlaceAndStageHasTooFewTopics_AndWhenMilestonesCannotBeReached()
        {
            StoryContentData data = StoryFakeData.Build(string.Empty);
            data.topics.topics.RemoveAll(t => t.minStage >= 3);
            data.facts.facts.RemoveAll(f => f.depth >= 3);
            List<StoryIssue> issues = StoryValidator.Validate(data);
            Assert.IsTrue(issues.Any(i => !i.IsError && i.Message.Contains("話題不到 4 個")), "不夠是警告");
            Assert.IsTrue(issues.Any(i => !i.IsError && i.Message.Contains("深的事")), "告白要的深的事聊不到：警告");
            Assert.IsFalse(issues.Any(i => i.IsError && i.Message.Contains("話題不到")), "不是錯誤");
        }

        [Test]
        public void Loader_MissingEmptyOrBrokenFiles_StillGivesACatalog_AndOneMessage()
        {
            StoryCatalog none = StoryContent.Load(name => null, null, null, out string noneMessage);
            Assert.IsTrue(none.IsEmpty);
            StringAssert.Contains("還沒有", noneMessage, "一個檔都沒有：說一句還沒有資料");
            Assert.IsFalse(noneMessage.Contains("\n"), "只有一則說明");

            StoryCatalog empty = StoryContent.Load(name => "   ", null, null, out string emptyMessage);
            Assert.IsTrue(empty.IsEmpty, "空的檔當成沒有");
            Assert.IsNotEmpty(emptyMessage);

            StoryCatalog broken = StoryContent.Load(name => name == "facts" ? "{ 壞掉的 JSON" : null, null, null, out string brokenMessage);
            Assert.IsTrue(broken.IsEmpty, "讀不懂的檔當成沒有");
            StringAssert.Contains("facts.json 讀不懂", brokenMessage);

            StoryContentData fake = StoryFakeData.Build(string.Empty);
            var texts = new Dictionary<string, string>
            {
                { "facts", JsonUtility.ToJson(fake.facts) }, { "topics", JsonUtility.ToJson(fake.topics) }, { "smalltalk", JsonUtility.ToJson(fake.smallTalk) },
                { "venues", JsonUtility.ToJson(fake.venues) }, { "items", JsonUtility.ToJson(fake.items) }, { "memories", JsonUtility.ToJson(fake.memories) },
                { "calendar", JsonUtility.ToJson(fake.calendar) },
            };
            StoryCatalog good = StoryContent.Load(name => texts[name], node => node.StartsWith("Topic_ask_likes"), null, out string goodMessage);
            Assert.AreEqual(40, good.Facts.Count, "JsonUtility 讀得回來");
            Assert.AreEqual(10, good.Venues.Count);
            StringAssert.Contains("不在對話專案裡", goodMessage, "節點不在對話專案裡的列在同一則說明");
        }

        [Test]
        public void Loader_CatalogSurvivesNullListsFromOmittedFields()
        {
            const string facts = "{\"version\":1,\"facts\":[{\"id\":\"likes_tea\",\"category\":\"Like\",\"depth\":1,\"minStage\":1,\"note\":\"【自動測試】\"}]}";
            StoryCatalog catalog = StoryContent.Load(name => name == "facts" ? facts : null, null, null, out string message);
            Assert.AreEqual(1, catalog.Facts.Count, "欄位省略了也讀得進來（只是會被檢查器提醒）");
            StringAssert.Contains("learn 至少要有一種", message);
        }
    }
}
