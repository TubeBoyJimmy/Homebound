using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Content;
using Homebound.Tests.EditMode.StoryLayer;

namespace Homebound.Tests.EditMode.Nights
{
    /// <summary>
    /// 【自動測試】第八批 W4-B（nights）：照平常的玩法，十二週裡玩家看得到這兩個事件嗎？
    /// 用心的機器人（<see cref="AttentiveBot"/>，流程打開；日常開、關各一次）跑二十個種子，數每個事件在幾個種子裡發生、第幾週；
    /// 現有的路線（好結局的比例）不能因為加了這兩個事件變差。結果寫到 Homebound/Logs/nights-route-sim.md（回報和 tools-nights/results/numbers.md 照這裡抄）。
    /// 說明書的門檻：用心的玩家至少七成看得到 E6、五成看得到 E5。
    /// </summary>
    public class NightsRouteSimTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const int Seeds = 20;

        /// <summary>
        /// 2026-12-10（平衡 W4-H 合併之後）：量法換成平衡用的世界——真的內容＋流程＋對話裡留下的回憶（<see cref="BalanceLab.World"/>）、
        /// 遊戲現在的規則，機器人用平衡的那一個用心玩家（<see cref="BalanceAttentiveBot"/>）。舊的世界沒有對話裡的回憶，
        /// 在新的里程碑條件下幾乎走不到戀人，這兩個事件量不出來。
        /// </summary>
        static RouteSim.World World(bool daily)
        {
            var rules = new StoryRules();
            StoryCatalog catalog = BalanceLab.Catalog(rules, null, out string message);
            Assert.AreEqual(string.Empty, message, "真的內容要讀得乾淨");
            RouteSim.World world = BalanceLab.World(rules, catalog);
            world.Daily = daily;
            return world;
        }

        sealed class Row
        {
            public int Seed;
            public RouteSim Without;
            public RouteSim With;
            public NightsRouteSim Nights;
        }

        static List<Row> Run(bool daily, bool lastTrainHint, bool staysLate)
        {
            var rows = new List<Row>();
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var nights = new NightsRouteSim { LastTrainHint = lastTrainHint, StaysLate = staysLate };
                rows.Add(new Row
                {
                    Seed = seed,
                    Without = new RouteSim(World(daily), new BalanceAttentiveBot(), seed).Run(),
                    With = new RouteSim(nights.Install(World(daily)), new BalanceAttentiveBot(), seed).Run(),
                    Nights = nights,
                });
            }
            return rows;
        }

        static string Week(int day) => day < 0 ? "－" : $"第 {day / 7 + 1} 週（第 {day + 1} 天）";

        static string Table(string title, List<Row> rows)
        {
            var text = new StringBuilder();
            int e5 = rows.Count(r => r.Nights.E5Day >= 0), e6 = rows.Count(r => r.Nights.E6Day >= 0);
            int goodWithout = rows.Count(r => r.Without.Ending == Ending.Good), goodWith = rows.Count(r => r.With.Ending == Ending.Good);
            text.AppendLine($"### {title}");
            text.AppendLine();
            text.AppendLine($"- E5（末班車睡過頭）：{e5}/{rows.Count} 個種子看得到；E6（電梯受困）：{e6}/{rows.Count} 個種子看得到。");
            text.AppendLine($"- 好結局：加這兩個事件之前 {goodWithout}/{rows.Count}、之後 {goodWith}/{rows.Count}。");
            text.AppendLine($"- 成為戀人的週：之前 中位數 {LoversMedian(rows, false)}（最早 {LoversEarliest(rows, false)}）、之後 中位數 {LoversMedian(rows, true)}（最早 {LoversEarliest(rows, true)}）。");
            text.AppendLine($"- E5 發生之前「E5 的日子」（曖昧以上、她累、她搭末班車）合計 {rows.Sum(r => r.Nights.Opportunities)} 天，一次都沒有的種子 {rows.Count(r => r.Nights.Opportunities == 0)} 個；" +
                $"她早上傳「今天搭末班車」的天數合計：{rows.Sum(r => r.Nights.MorningHints)}；E5 的條件都符合、但那天已經和她約好去別的地方而沒發生：{rows.Sum(r => r.Nights.E5SkippedForCompany)} 次。");
            text.AppendLine();
            text.AppendLine("| 種子 | E5 | E6 | 戀人（之前→之後） | 結局（之前→之後） | 回憶（之前→之後） |");
            text.AppendLine("|---|---|---|---|---|---|");
            foreach (Row r in rows)
                text.AppendLine($"| {r.Seed} | {Week(r.Nights.E5Day)} | {Week(r.Nights.E6Day)} | 第 {r.Without.LoversWeek} 週 → 第 {r.With.LoversWeek} 週 | " +
                    $"{r.Without.Ending} → {r.With.Ending} | {r.Without.Story.MemoryCount} → {r.With.Story.MemoryCount} |");
            text.AppendLine();
            return text.ToString();
        }

        static double LoversMedian(List<Row> rows, bool with) =>
            BalanceLab.Median(rows.Select(r => with ? r.With.LoversWeek : r.Without.LoversWeek).Where(w => w > 0));

        static int LoversEarliest(List<Row> rows, bool with) =>
            rows.Select(r => with ? r.With.LoversWeek : r.Without.LoversWeek).Where(w => w > 0).DefaultIfEmpty(0).Min();

        static void Write(string fileName, string text)
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, Encoding.UTF8);
        }

        /// <summary>
        /// 二十個種子：E6 至少七成、E5 至少五成（說明書的門檻）；加了之後好結局不比之前少。日常開、關都量。
        /// 目前的設定（調整之後）：E5 那一天（曖昧以上、她累、她搭末班車）她早上會傳一句「今天要搭末班車了」（遊戲裡 CommuteLoop.Nights 的 ReceiveNightsHint），
        /// 而且她累、本來是加班的日子，加班會拖到末班車（NightsAdjustPlan）。調整之前、只有早上那一句的數字也一起量。
        /// </summary>
        [Test]
        public void AttentiveBot_TwentySeeds_SeesBothNights_AndGoodEndingsDoNotDrop()
        {
            var text = new StringBuilder();
            text.AppendLine("# 兩個夜晚的事件：用心的機器人，二十個種子（第八批 W4-B nights）");
            text.AppendLine();
            text.AppendLine("流程打開（車上主動約、星期六、新的去處）；真的內容。E5 是條件都符合的第一次就發生（機器人一定答應）；E6 是她第二次以後來你家、一半的機會。");
            text.AppendLine();
            List<Row> before = Run(daily: false, lastTrainHint: false, staysLate: false);
            text.Append(Table("調整之前（只有班表本來就是末班車的日子；她不會特別傳訊息；日常關）", before));
            List<Row> hintOnly = Run(daily: false, lastTrainHint: true, staysLate: false);
            text.Append(Table("只加早上的訊息（她累、搭末班車的那一天早上傳「今天要搭末班車了」；日常關）——還不夠", hintOnly));
            List<Row> tuned = Run(daily: false, lastTrainHint: true, staysLate: true);
            text.Append(Table("調整之後（早上的訊息＋她累的日子加班拖到末班車；日常關）", tuned));
            List<Row> tunedDaily = Run(daily: true, lastTrainHint: true, staysLate: true);
            text.Append(Table("調整之後（日常也打開）", tunedDaily));
            Write("nights-route-sim.md", text.ToString());
            Debug.Log("[第八批 W4-B] 兩個夜晚的事件和機器人玩家：\n" + text);

            // 出現的比例和節奏：只對遊戲真的設定（日常也開）要求。平衡（W4-H）之後，日常關的世界比較慢（成為戀人的中位數第 11 週），
            // E6 要她第二次以後來你家，到第 12 週底出現得少——那一組只留在報表裡對照。
            {
                int e5 = tunedDaily.Count(r => r.Nights.E5Day >= 0), e6 = tunedDaily.Count(r => r.Nights.E6Day >= 0);
                Assert.GreaterOrEqual(e6, Seeds * 7 / 10, "用心的玩家至少七成看得到 E6：\n" + text);
                Assert.GreaterOrEqual(e5, Seeds / 2, "用心的玩家至少五成看得到 E5：\n" + text);
                // 節奏（和 BalanceRouteTests 同一把尺）：加了這兩個事件（各多一筆回憶、一點信任）之後，成為戀人的週不能被拉早
                List<int> weeks = tunedDaily.Select(r => r.With.LoversWeek).Where(w => w > 0).ToList();
                Assert.That(BalanceLab.Median(weeks), Is.InRange(7.5, 8.5), "加了這兩個事件，成為戀人的週中位數還是第 8 週：\n" + text);
                Assert.GreaterOrEqual(weeks.Min(), 6, "最早不早於第 6 週：\n" + text);
                Assert.GreaterOrEqual(weeks.Count(w => w >= 7 && w <= 10), 16, "大多數在第 7–10 週：\n" + text);
            }
            foreach (List<Row> rows in new[] { tuned, tunedDaily })
            {
                Assert.GreaterOrEqual(rows.Count(r => r.With.Ending == Ending.Good), rows.Count(r => r.Without.Ending == Ending.Good),
                    "加了這兩個事件，好結局不能變少：\n" + text);
                foreach (Row r in rows)
                {
                    Assert.LessOrEqual(r.With.Story.Memories.Count(m => m.id == "depot_night"), 1, "E5 整份存檔只發生一次");
                    Assert.LessOrEqual(r.With.Story.Memories.Count(m => m.id == "stuck_elevator"), 1, "E6 整份存檔只發生一次");
                    if (r.Nights.E6Day >= 0)
                        Assert.IsTrue(r.With.State.Events.History.Count(h => h.eventId == "E13_visit" && h.day < r.Nights.E6Day) > 0, "E6 不在她第一次來你家的那一趟");
                }
            }
        }

        /// <summary>只會乾等的機器人（不找她聊、不主動約）：E6 一定看不到（她沒來過你家）；E5 的那一天它也搭末班車的話照樣會遇到（遊戲裡會自己開始）。</summary>
        [Test]
        public void PoliteBot_NeverGetsStuckInTheElevator_ItNeverInvitesHerHome()
        {
            for (int seed = 1; seed <= 5; seed++)
            {
                var nights = new NightsRouteSim();
                RouteSim sim = new RouteSim(nights.Install(World(daily: false)), new PoliteBot(), seed).Run();
                if (!sim.State.Relationships.HasFlag(CharacterIds.Heroine, "visited"))
                    Assert.AreEqual(-1, nights.E6Day, $"種子 {seed}：她沒來過你家，就不會困在去你家的電梯裡");
                Assert.AreNotEqual(Ending.Good, sim.Ending, $"種子 {seed}：乾等的照舊到不了戀人（兩個夜晚的事件不會讓它走到）：\n" + sim.Summary());
            }
        }
    }
}
