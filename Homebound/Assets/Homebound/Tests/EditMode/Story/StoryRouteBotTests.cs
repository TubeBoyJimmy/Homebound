using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Content;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 第八批的驗收：規則核心的機器人玩家（<see cref="RouteSim"/>）用真的班表、她的通勤習慣、事件和同意請求（內容清單），
    /// 加上假的「她的事」（<see cref="StoryFakeData"/>：40 件事、40 個話題、10 個去處、20 樣禮物）從第 1 天玩到結局。
    /// <list type="bullet">
    /// <item>有禮貌、只會乾等的機器人（每個選單都選第一個）：到期限不是戀人。</item>
    /// <item>用心的機器人（選話題、車上找她聊、照她的喜好約、用上知道的事、送對禮物）：第 7–9 週成為戀人、好結局，去過至少 5 個去處、至少 8 筆回憶。</item>
    /// <item>只花錢的機器人（每個去處都去、每次都買禮物，但從來不選話題）：到期限不是戀人。</item>
    /// </list>
    /// 每一天的紀錄寫到 Homebound/Logs/route-sim-*.txt（數字表在 tools-spine/results/numbers.md）。
    /// </summary>
    public class StoryRouteBotTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const int DefaultSeed = 20261205;

        static RouteSim.World World()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            return new RouteSim.World
            {
                Timetable = library.timetable.ToData(),
                HeroineSchedule = library.heroineSchedule.ToData(),
                Events = library.EventDefinitions(),
                ConsentRequests = library.ConsentDefinitions(),
                Route = library.RouteSettings(),
                Story = StoryFakeData.Catalog(string.Empty),
                // 第八批 W4-H：遊戲的里程碑條件照真的內容（51 件事）調了；假資料（40 件、聊得來以前只有 10 件）用當初照它訂的那一組（BalanceLab.FakeDataRules）
                Rules = BalanceLab.FakeDataRules(),
            };
        }

        static RouteSim Play(RouteSim.Bot bot, int seed = DefaultSeed, bool writeLog = true)
        {
            RouteSim sim = new RouteSim(World(), bot, seed).Run();
            if (writeLog)
            {
                string name = bot is AttentiveBot ? "attentive" : bot is SpenderBot spender ? (spender.Name.Contains("以前") ? "spender-topics-until-friends" : "spender")
                    : bot.Name.Contains("隨便聊聊") ? "polite-smalltalk-only" : "polite";
                string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", $"route-sim-{name}-{seed}.txt");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, sim.Report + "\n" + sim.Summary(), Encoding.UTF8);
            }
            return sim;
        }

        [Test]
        public void PoliteBot_WaitingPolitely_IsNotLoversByTheDeadline()
        {
            RouteSim sim = Play(new PoliteBot());
            RelationshipStage stage = sim.State.Relationships.StageOf(CharacterIds.Heroine);
            Assert.AreEqual(Ending.Normal, sim.Ending, sim.Summary());
            Assert.Less(stage, RelationshipStage.Lovers, sim.Summary());
            Assert.AreNotEqual(string.Empty, sim.Story.MissingFor("confess"), "停在告白之前：缺的是什麼寫在紀錄裡");
            Debug.Log("[第八批] 有禮貌、只會乾等的機器人：\n" + sim.Summary());
        }

        [Test]
        public void PoliteBot_OnlySmallTalk_NeverEvenExchangesContacts()
        {
            RouteSim sim = Play(new PoliteBot(smallTalkOnly: true));
            Assert.AreEqual(Ending.Normal, sim.Ending, sim.Summary());
            Assert.AreEqual(RelationshipStage.Chatting, sim.State.Relationships.StageOf(CharacterIds.Heroine), "不了解她，連聯絡方式都換不到：" + sim.Summary());
            Assert.AreEqual(StoryState.MissingFacts, sim.Story.MissingFor("exchange_contacts"));
        }

        [Test]
        public void AttentiveBot_LoversInWeeks7To9_GoodEnding_FiveVenues_EightMemories()
        {
            RouteSim sim = Play(new AttentiveBot());
            string summary = sim.Summary();
            Assert.AreEqual(Ending.Good, sim.Ending, summary);
            Assert.That(sim.LoversWeek, Is.InRange(7, 9), "第 7–9 週成為戀人：" + summary);
            Assert.GreaterOrEqual(sim.Story.VenuesVisited, 5, "去過至少 5 個不同的去處：" + summary);
            Assert.GreaterOrEqual(sim.Story.MemoryCount, 8, "至少 8 筆回憶：" + summary);
            Assert.Greater(sim.Tiers[DateTier.Unforgettable], 0, "有難忘的約會");
            Assert.Greater(sim.Tiers[DateTier.Happy] + sim.Tiers[DateTier.Ordinary], 0, "不是每一次都難忘");
            Debug.Log("[第八批] 用心的機器人：\n" + summary);
        }

        [Test]
        public void AttentiveBot_OverManySeeds_AlwaysGood_MostlyWeeks7To9()
        {
            var weeks = new List<int>();
            var report = new StringBuilder();
            for (int seed = 1; seed <= 20; seed++)
            {
                RouteSim sim = Play(new AttentiveBot(), seed, writeLog: false);
                Assert.AreEqual(Ending.Good, sim.Ending, $"種子 {seed}：" + sim.Summary());
                weeks.Add(sim.LoversWeek);
                report.AppendLine($"種子 {seed}：第 {sim.LoversWeek} 週成為戀人，去過 {sim.Story.VenuesVisited} 個去處、回憶 {sim.Story.MemoryCount} 筆");
            }
            weeks.Sort();
            float median = (weeks[9] + weeks[10]) / 2f;
            int inBand = weeks.Count(w => w >= 7 && w <= 9);
            string text = $"成為戀人的週：{string.Join(",", weeks)}（中位數 {median}，7–9 週 {inBand}/20）\n" + report;
            Assert.That(median, Is.InRange(7f, 9f), text);
            Assert.GreaterOrEqual(inBand, 10, text);
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "route-sim-attentive-20-seeds.txt");
            File.WriteAllText(path, text, Encoding.UTF8);
            Debug.Log("[第八批] 用心的機器人，20 個種子：" + text);
        }

        [Test]
        public void SpenderBot_MoneyAndGiftsAlone_AreNotEnough()
        {
            RouteSim spender = Play(new SpenderBot());
            Assert.AreEqual(Ending.Normal, spender.Ending, spender.Summary());
            Assert.Less(spender.State.Relationships.StageOf(CharacterIds.Heroine), RelationshipStage.Lovers);

            // 就算交換聯絡方式以前選過話題、之後每個去處都去、每次都買禮物：深的事只能聊出來，告白一直開不了口
            RouteSim dates = Play(new SpenderBot(topicsUntilFriends: true));
            string summary = dates.Summary();
            Assert.AreEqual(Ending.Normal, dates.Ending, summary);
            Assert.AreEqual(RelationshipStage.Dating, dates.State.Relationships.StageOf(CharacterIds.Heroine), summary);
            Assert.GreaterOrEqual(dates.Story.VenuesVisited, 5, "每個去處都去了：" + summary);
            Assert.Greater(dates.GiftsGiven, 3, summary);
            Assert.AreEqual(0, dates.Story.KnownDeepCount, "活動和去處只會揭曉淺的、中的事：" + summary);
            Assert.AreEqual(StoryState.MissingFacts, dates.Story.MissingFor("confess"), summary);
            Debug.Log("[第八批] 只花錢的機器人：\n" + spender.Summary() + "\n（交換聯絡方式以前會選話題）\n" + summary);
        }

        [Test]
        public void TheSimulatorsDialogueNumbers_MatchTheYarnFiles()
        {
            Assert.AreEqual(DateSpotTests.DateRelate, $"{RouteSim.DateRelate.f} {RouteSim.DateRelate.a} {RouteSim.DateRelate.t}",
                "約會的事件的 relate：機器人玩家和台詞要一樣");
            string farewell = File.ReadAllText("Assets/Homebound/Dialogue/E9_Farewell.yarn");
            StringAssert.Contains($"<<relate {RouteSim.FarewellRelate.f} {RouteSim.FarewellRelate.a} {RouteSim.FarewellRelate.t} \"送她到路口\">>", farewell);
            StringAssert.Contains($"<<relate {RouteSim.ConfessRelate.f} {RouteSim.ConfessRelate.a} {RouteSim.ConfessRelate.t} \"告白，她答應了\">>", farewell);
            StringAssert.Contains($"<<relate {RouteSim.VisitRelate.f} {RouteSim.VisitRelate.a} {RouteSim.VisitRelate.t} ", File.ReadAllText("Assets/Homebound/Dialogue/E13_Visit.yarn"));
            StringAssert.Contains($"<<relate {RouteSim.BarShiftRelate.f} {RouteSim.BarShiftRelate.a} {RouteSim.BarShiftRelate.t} ", File.ReadAllText("Assets/Homebound/Dialogue/E14_BarShift.yarn"));
            StringAssert.Contains($"<<relate {RouteSim.InviteRelate.f} {RouteSim.InviteRelate.a} {RouteSim.InviteRelate.t} \"約好下車後一起去\">>", File.ReadAllText("Assets/Homebound/Dialogue/E11_AfterWorkInvite.yarn"));
            foreach ((string venue, DeparturePeriod[] _, string activity) in RouteSim.DateSpots)
                Assert.AreEqual(activity, Homebound.Runtime.Events.StoryHooks.MainActivity(venue), $"{venue}：坐下時做的那件事和遊戲一樣");
        }
    }
}
