using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Content;
using Homebound.Runtime.Dialogue;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 第八批：同一個機器人玩家（<see cref="RouteSim"/>），但「她的事」換成遊戲真的內容
    /// （Content/Story/Resources/Story 的七個 .json），從第 1 天玩到結局。
    /// <see cref="StoryRouteBotTests"/> 用的是假資料（40 件事）：規則對不對看那邊；這裡看的是「真的內容配上這套規則，走不走得到」。
    /// <list type="bullet">
    /// <item>用心的機器人：好結局（有買禮物、沒買禮物各看一次：禮品樓層接進遊戲之前，玩家買不到禮物）。</item>
    /// <item>只會乾等的、只花錢的：到期限不是戀人。</item>
    /// </list>
    /// 每一次的紀錄寫到 Homebound/Logs/route-sim-real-*.txt。內容或數字改了，這裡的結果會跟著變：先看紀錄再決定改哪一邊。
    /// </summary>
    public class StoryRealContentBotTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const int DefaultSeed = 20261205;

        /// <summary>讀遊戲真的內容（和開機讀的是同一批檔案、同一個檢查器；這裡不檢查對話節點）。</summary>
        internal static StoryCatalog RealCatalog(out string message)
        {
            string folder = Path.Combine(Application.dataPath, "Homebound/Content/Story/Resources/Story");
            return StoryContent.Load(name =>
            {
                string path = Path.Combine(folder, name + ".json");
                return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
            }, null, new StoryRules(), out message);
        }

        static RouteSim.World World()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            StoryCatalog story = RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message, "真的內容要讀得乾淨");
            return new RouteSim.World
            {
                Timetable = library.timetable.ToData(),
                HeroineSchedule = library.heroineSchedule.ToData(),
                Events = library.EventDefinitions(),
                ConsentRequests = library.ConsentDefinitions(),
                Route = library.RouteSettings(),
                Story = story,
                Rules = new StoryRules(),
            };
        }

        static RouteSim Play(RouteSim.Bot bot, string logName, int seed = DefaultSeed, bool writeLog = true)
        {
            RouteSim sim = new RouteSim(World(), bot, seed).Run();
            if (writeLog) Write($"route-sim-real-{logName}-{seed}.txt", sim.Report + "\n" + sim.Summary());
            return sim;
        }

        static void Write(string fileName, string text)
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, Encoding.UTF8);
        }

        /// <summary>【自動測試】用心的機器人，但不買禮物（禮品樓層還沒接進遊戲時，玩家走得到的路）。</summary>
        sealed class NoGiftAttentiveBot : RouteSim.Bot
        {
            readonly AttentiveBot _inner = new AttentiveBot();
            public override string Name => "用心的機器人（不買禮物）";
            public override bool TalksOnTrain => _inner.TalksOnTrain;
            public override bool MakesCoffee => _inner.MakesCoffee;
            public override bool AsksComeOverBeforeConfessing => _inner.AsksComeOverBeforeConfessing;
            public override int ChooseTopic(RouteSim sim, IReadOnlyList<TopicInfo> offer) => _inner.ChooseTopic(sim, offer);
            public override string ChooseVenue(RouteSim sim, IReadOnlyList<string> options) => _inner.ChooseVenue(sim, options);
        }

        [Test]
        public void RealContent_ReadsCleanly_AndIsBigEnough()
        {
            StoryCatalog catalog = RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message, "檢查器沒有問題");
            Assert.IsTrue(catalog.HasStoryLayer);
            Assert.GreaterOrEqual(catalog.Facts.Count, 40, "她的事");
            Assert.GreaterOrEqual(catalog.Topics.Count, 40, "話題");
            Assert.GreaterOrEqual(catalog.SmallTalk.Count, 20, "隨便聊聊");
            Assert.GreaterOrEqual(catalog.Venues.Count, 10, "去處");
            Assert.GreaterOrEqual(catalog.Items.Count, 20, "禮物");
            Assert.GreaterOrEqual(catalog.Memories.Count, 30, "回憶");
            MilestoneRequirement confess = new StoryRules().milestones.First(m => m.requestId == "confess");
            Assert.GreaterOrEqual(catalog.Facts.Count, confess.facts + 10, "告白要知道的事，資料裡要有餘裕");
            Assert.GreaterOrEqual(catalog.Facts.Count(f => f.IsDeep), confess.deepFacts + 2, "深的事要有餘裕");
            foreach (string text in catalog.Facts.Select(f => f.Note).Concat(catalog.Topics.Select(t => t.Prompt)).Concat(catalog.Memories.Select(m => m.Title)))
                StringAssert.DoesNotContain("【自動測試】", text, "真的內容裡不能有測試用的假資料");
        }

        [Test]
        public void AttentiveBot_RealContent_ReachesTheGoodEnding()
        {
            RouteSim sim = Play(new AttentiveBot(), "attentive");
            string summary = sim.Summary();
            Debug.Log("[第八批・真的內容] 用心的機器人：\n" + summary);
            Assert.AreEqual(Ending.Good, sim.Ending, summary);
            Assert.GreaterOrEqual(sim.Story.VenuesVisited, 5, "去過至少 5 個不同的去處：" + summary);
            Assert.Greater(sim.Tiers[DateTier.Unforgettable], 0, "有難忘的約會：" + summary);
        }

        [Test]
        public void AttentiveBot_RealContent_WithoutGifts_StillReachesTheGoodEnding()
        {
            RouteSim sim = Play(new NoGiftAttentiveBot(), "attentive-no-gifts");
            string summary = sim.Summary();
            Debug.Log("[第八批・真的內容] 用心的機器人（不買禮物）：\n" + summary);
            Assert.AreEqual(0, sim.GiftsGiven);
            Assert.AreEqual(Ending.Good, sim.Ending, "禮物是加分，不是必要的：" + summary);
        }

        [Test]
        public void AttentiveBot_RealContent_TwentySeeds_Report()
        {
            var text = new StringBuilder();
            var goodCounts = new List<int>();
            foreach (bool gifts in new[] { true, false })
            {
                var weeks = new List<int>();
                int good = 0;
                var lines = new StringBuilder();
                for (int seed = 1; seed <= 20; seed++)
                {
                    RouteSim sim = Play(gifts ? (RouteSim.Bot)new AttentiveBot() : new NoGiftAttentiveBot(), "x", seed, writeLog: false);
                    if (sim.Ending == Ending.Good) good++;
                    weeks.Add(sim.LoversWeek);
                    string exhausted = sim.TopicsExhaustedDay < 0 ? "沒有聊完" : $"第 {sim.TopicsExhaustedDay / 7 + 1} 週聊完";
                    lines.AppendLine($"  種子 {seed}：{sim.Ending}，第 {sim.LoversWeek} 週成為戀人；知道 {sim.Story.KnownCount} 件（深 {sim.Story.KnownDeepCount}）、" +
                        $"約會 {sim.DatesHad} 次、去處 {sim.Story.VenuesVisited}、回憶 {sim.Story.MemoryCount}（難忘 {sim.Story.CountMemories(MemoryKind.Unforgettable)}）、" +
                        $"禮物 {sim.GiftsGiven}、錢包 {sim.Story.Money}、話題{exhausted}");
                }
                weeks.Sort();
                text.AppendLine($"{(gifts ? "有買禮物" : "不買禮物")}：好結局 {good}/20；成為戀人的週 {string.Join(",", weeks)}（0 是沒走到）");
                text.Append(lines);
                goodCounts.Add(good);
            }
            Write("route-sim-real-attentive-20-seeds.txt", text.ToString());
            Debug.Log("[第八批・真的內容] 用心的機器人，20 個種子：\n" + text);
            // 2026-12-10 量到的：有買禮物 20/20（第 6–12 週，中位數第 8–9 週）、不買禮物 19/20（種子 14 約會 16 次都沒有難忘的一次）。
            Assert.AreEqual(20, goodCounts[0], "有買禮物：每個種子都要走得到好結局\n" + text);
            Assert.GreaterOrEqual(goodCounts[1], 17, "不買禮物：絕大多數的種子也要走得到（禮物是加分，不是必要的）\n" + text);
        }

        [Test]
        public void PoliteAndSpenderBots_RealContent_AreNotLoversByTheDeadline()
        {
            RouteSim polite = Play(new PoliteBot(), "polite");
            RouteSim smallTalk = Play(new PoliteBot(smallTalkOnly: true), "polite-smalltalk-only");
            RouteSim spender = Play(new SpenderBot(), "spender");
            RouteSim spenderTopics = Play(new SpenderBot(topicsUntilFriends: true), "spender-topics-until-friends");
            string text = "只會乾等的：\n" + polite.Summary() + "\n只會隨便聊聊的：\n" + smallTalk.Summary() + "\n只花錢的：\n" + spender.Summary() +
                "\n只花錢的（交換聯絡方式以前會選話題）：\n" + spenderTopics.Summary();
            Debug.Log("[第八批・真的內容] 另外三種玩法：\n" + text);
            foreach (RouteSim sim in new[] { polite, smallTalk, spender, spenderTopics })
            {
                Assert.AreEqual(Ending.Normal, sim.Ending, sim.Player.Name + "：\n" + sim.Summary());
                Assert.Less(sim.State.Relationships.StageOf(CharacterIds.Heroine), RelationshipStage.Lovers, sim.Player.Name);
            }
        }
    }
}
