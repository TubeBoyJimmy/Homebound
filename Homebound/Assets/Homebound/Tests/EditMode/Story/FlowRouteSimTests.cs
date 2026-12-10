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
    /// 【自動測試】第八批第三波（flow）的機器人玩家：同一個 <see cref="RouteSim"/>，但打開 <see cref="RouteSim.World.Flow"/>——
    /// 車上聊完會主動約（今天下車後、這個星期六）、星期六是可以玩的一天（約好了就出門，沒有就打工）、新的去處和第二件事、整次約會合計最多兩個話題。
    /// 假資料（StoryFakeData）、真的內容各跑一次四種機器人，數字寫到 Homebound/Logs/route-sim-flow-*.txt（回報和 tools-flow/results/numbers.md 照這裡抄）。
    /// <para>
    /// 這裡只檢查流程本身（有沒有真的約、星期六有沒有走、錢有沒有變成負的、乾等的照舊到不了），<b>不檢查第幾週成為戀人</b>：
    /// 說明書第 2 節——數字不合理先不要自己調規則的數字，寫進回報（調整是規則核心的人的工作）。
    /// </para>
    /// </summary>
    public class FlowRouteSimTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const int DefaultSeed = 20261205;

        static RouteSim.World World(bool realContent)
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            StoryCatalog story = realContent ? StoryRealContentBotTests.RealCatalog(out _) : StoryFakeData.Catalog(string.Empty);
            return new RouteSim.World
            {
                Timetable = library.timetable.ToData(),
                HeroineSchedule = library.heroineSchedule.ToData(),
                Events = library.EventDefinitions(),
                ConsentRequests = library.ConsentDefinitions(),
                Route = library.RouteSettings(),
                Story = story,
                // 第八批 W4-H：假資料用照它的大小訂的里程碑條件（BalanceLab.FakeDataRules）；真的內容用遊戲的預設
                Rules = realContent ? new StoryRules() : BalanceLab.FakeDataRules(),
                Flow = true,
            };
        }

        static RouteSim Play(RouteSim.Bot bot, bool realContent, int seed = DefaultSeed) => new RouteSim(World(realContent), bot, seed).Run();

        static void Write(string fileName, string text)
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, Encoding.UTF8);
        }

        static string Row(string name, RouteSim sim)
        {
            return $"| {name} | {sim.Ending} | {(sim.LoversWeek == 0 ? "沒有" : $"第 {sim.LoversWeek} 週")} | {sim.DatesHad} | {sim.SaturdayOutings} | {sim.SaturdayShifts} | " +
                $"{sim.Story.VenuesVisited} | {sim.Story.MemoryCount}（難忘 {sim.Story.CountMemories(MemoryKind.Unforgettable)}） | {sim.GiftsGiven} | {sim.Story.Money} |";
        }

        static readonly string Header = "| 機器人 | 結局 | 戀人 | 約會 | 星期六出門 | 星期六打工 | 去處 | 回憶 | 禮物 | 最後的錢包 |\n|---|---|---|---|---|---|---|---|---|---|";

        [Test]
        public void FourBots_FakeAndRealContent_TheFlowIsActuallyPlayed()
        {
            var text = new StringBuilder();
            foreach (bool real in new[] { false, true })
            {
                RouteSim polite = Play(new PoliteBot(), real);
                RouteSim attentive = Play(new AttentiveBot(), real);
                RouteSim spender = Play(new SpenderBot(), real);
                RouteSim spenderTopics = Play(new SpenderBot(topicsUntilFriends: true), real);
                text.AppendLine(real ? "## 真的內容（Content/Story）" : "## 假資料（StoryFakeData）");
                text.AppendLine(Header);
                text.AppendLine(Row("有禮貌、只會乾等", polite));
                text.AppendLine(Row("用心", attentive));
                text.AppendLine(Row("只花錢", spender));
                text.AppendLine(Row("只花錢（交換聯絡方式以前會選話題）", spenderTopics));
                text.AppendLine();
                Write($"route-sim-flow-{(real ? "real" : "fake")}-attentive-{DefaultSeed}.txt", attentive.Report + "\n" + attentive.Summary());
                Write($"route-sim-flow-{(real ? "real" : "fake")}-polite-{DefaultSeed}.txt", polite.Report + "\n" + polite.Summary());

                foreach (RouteSim sim in new[] { polite, attentive, spender, spenderTopics })
                {
                    Assert.GreaterOrEqual(sim.Story.Money, 0, sim.Player.Name + "：錢不會變成負的");
                    Assert.Greater(sim.SaturdaysPlayed, 0, sim.Player.Name + "：星期六是可以玩的一天\n" + sim.Summary());
                    Assert.LessOrEqual(sim.SaturdayOutings + sim.SaturdayShifts, sim.SaturdaysPlayed, sim.Player.Name + "：一個星期六只做一件事");
                    Assert.LessOrEqual(sim.SaturdayOutings, sim.SaturdaysPlanned, sim.Player.Name + "：星期六出門一定是她答應過的約（R4）");
                }
                Assert.AreEqual(0, polite.SaturdayOutings, "有禮貌的機器人不會主動約：星期六沒有出門");
                Assert.AreEqual(0, polite.TrainInvitesAccepted);
                Assert.AreEqual(Ending.Normal, polite.Ending, "乾等的照舊到不了戀人：\n" + polite.Summary());
                Assert.Greater(attentive.TrainInvitesAccepted, 0, "用心的機器人會在車上主動約她：\n" + attentive.Summary());
                Assert.Greater(attentive.SaturdayOutings, 0, "用心的機器人會約星期六、真的出門：\n" + attentive.Summary());
                Assert.IsTrue(attentive.Story.Dates.Any(d => d.venue == "beach" || d.venue == "hill_trail" || d.venue == "amusement_park"),
                    "用心的機器人會去遠的去處（只有星期六去得了的）：\n" + attentive.Summary());
                Assert.Greater(attentive.ExtraActivities, 0, "用心的機器人會在活動點做第二件事");
                Assert.IsTrue(attentive.Story.Dates.All(d => d.activities.Count <= new StoryRules().maxActivitiesPerDate), "一次約會最多兩件事");
            }
            Write("route-sim-flow-four-bots.txt", text.ToString());
            Debug.Log("[第八批第三波] 四種機器人（流程打開）：\n" + text);
        }

        [Test]
        public void AttentiveBot_TwentySeeds_Report()
        {
            var text = new StringBuilder();
            foreach (bool real in new[] { false, true })
            {
                var weeks = new List<int>();
                var dates = new List<int>();
                var money = new List<int>();
                int good = 0;
                var lines = new StringBuilder();
                for (int seed = 1; seed <= 20; seed++)
                {
                    RouteSim sim = Play(new AttentiveBot(), real, seed);
                    if (sim.Ending == Ending.Good) good++;
                    weeks.Add(sim.LoversWeek);
                    dates.Add(sim.DatesHad);
                    money.Add(sim.Story.Money);
                    lines.AppendLine($"  種子 {seed}：{sim.Ending}，第 {sim.LoversWeek} 週成為戀人；約會 {sim.DatesHad} 次（星期六 {sim.SaturdayOutings}）、打工 {sim.SaturdayShifts}、" +
                        $"去處 {sim.Story.VenuesVisited}、回憶 {sim.Story.MemoryCount}（難忘 {sim.Story.CountMemories(MemoryKind.Unforgettable)}）、禮物 {sim.GiftsGiven}、錢包 {sim.Story.Money}");
                    Assert.GreaterOrEqual(sim.Story.Money, 0);
                }
                weeks.Sort();
                dates.Sort();
                money.Sort();
                text.AppendLine($"{(real ? "真的內容" : "假資料")}：好結局 {good}/20；成為戀人的週 {string.Join(",", weeks)}（中位數 {(weeks[9] + weeks[10]) / 2f}）；" +
                    $"約會 {dates.First()}–{dates.Last()} 次（中位數 {(dates[9] + dates[10]) / 2f}）；最後的錢包 {money.First()}–{money.Last()}（中位數 {(money[9] + money[10]) / 2f}）");
                text.Append(lines);
            }
            // 第八批 W4-H：真的內容的告白條件（回憶 22 筆、難忘 2 筆）要算進對話裡的回憶和拍照，這裡的世界沒有打開 World.Dialogue，
            // 所以真的內容那一半走不到戀人是正常的（這個測試本來就只看流程）；十二週的節奏看 BalanceRouteTests（Logs/balance-report.md）
            text.AppendLine("（第八批 W4-H：真的內容那一半沒有算對話裡的回憶和拍照，走不到新的告白條件；節奏看 Logs/balance-report.md）");
            Write("route-sim-flow-attentive-20-seeds.txt", text.ToString());
            Debug.Log("[第八批第三波] 用心的機器人，20 個種子（流程打開）：\n" + text);
        }
    }
}
