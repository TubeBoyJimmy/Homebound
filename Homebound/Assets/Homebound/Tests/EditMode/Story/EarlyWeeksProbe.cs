using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 前五週有多空（2026-12-10，平衡 W4-H 之後加的量尺）：平衡把成為戀人拉到第 8 週前後，前五週（第一次約會之前）變成最長、內容最少的一段。
    /// 這裡照十二週的模擬（真的內容＋流程＋日常＋對話＋一個人的回家路，和 <see cref="BalanceRouteTests"/> 同一個世界），把每一個平日分成四種：
    /// <list type="bullet">
    /// <item><b>那一天什麼都沒有</b>（沒遇到她）：沒有任何事件、沒有新知道的事、沒有回憶、沒有約會、沒有花錢，也沒有一個人的那一段。</item>
    /// <item><b>遇到了、但沒有新東西</b>：有和她的事件（聊了幾句），可是沒有新知道的事、新的回憶、約會、花錢。</item>
    /// <item><b>一個人的日子有事做</b>（第八批 early 補的）：她不在你這一班，回家路上演了一段只有你的事（發生紀錄裡有 E41_early_ 開頭的事件）。
    /// 不管那一段有沒有花錢都算在這一類（不算進「有新東西」），這一類的天數就是「她不在、但那一天不是空的」。</item>
    /// <item><b>有新東西</b>：知道了新的事、留下回憶、去約會、或花了錢（買東西、請她喝一罐）。</item>
    /// </list>
    /// 星期六分成「有做事」（打工、買東西、和她出門）和「在家」。表寫到 Homebound/Logs/early-weeks.md。
    /// 每種玩法跑兩次：「沒有一個人的回家路」（StoryRules.earlySegmentChance = 0，等於開工前）和「現在」，前後並排。
    /// 這個測試只量、只寫表（唯一的斷言是模擬跑得起來）；驗收的數字在 Tests/EditMode/Early/EarlyWeeksTests。
    /// </summary>
    public class EarlyWeeksProbe
    {
        public const int EarlyWeeks = 5;

        public sealed class Tally
        {
            public int Weekdays, NotMet, MetNothingNew, AloneBusy, SomethingNew, Saturdays, SaturdaysBusy;
            public int Facts, Memories, Dates, Spends, Events, EarlySpent;
            /// <summary>開工前的「空的平日」（沒遇到她＋遇到了沒有新東西）；一個人的日子有事做不算空的。</summary>
            public int Empty => NotMet + MetNothingNew;
        }

        /// <summary>這一局第 firstDay–lastDay 天的分類（數的方法見類別的說明）。</summary>
        public static Tally Count(RouteSim sim, int firstDay, int lastDay)
        {
            var t = new Tally();
            StoryState story = sim.Story;
            var factDays = new HashSet<int>(story.KnownFacts.Select(f => f.day));
            var memoryDays = new HashSet<int>(story.Memories.Select(m => m.day));
            var dateDays = new HashSet<int>(story.Dates.Select(d => d.day));
            var spendDays = new HashSet<int>(story.Ledger.Where(l => l.amount < 0).Select(l => l.day));
            var earnDays = new HashSet<int>(story.Ledger.Where(l => l.amount > 0).Select(l => l.day));
            var earlyDays = new HashSet<int>(sim.State.Events.History.Where(h => EarlyLife.IsSegmentEvent(h.eventId)).Select(h => h.day));
            var metDays = new HashSet<int>(sim.State.Events.History.Where(h => !EarlyLife.IsSegmentEvent(h.eventId) && h.eventId != EarlyLife.HomeEventId).Select(h => h.day));
            var earlyNotes = new HashSet<string>(EarlyLife.Segments.SelectMany(s => s.Options).Select(o => o.Note));
            for (int day = firstDay; day <= lastDay; day++)
            {
                Weekday weekday = GameClock.WeekdayOf(day);
                bool fresh = factDays.Contains(day) || memoryDays.Contains(day) || dateDays.Contains(day) || spendDays.Contains(day);
                if (weekday == Weekday.Sunday) continue;
                if (weekday == Weekday.Saturday)
                {
                    t.Saturdays++;
                    if (fresh || earnDays.Contains(day)) t.SaturdaysBusy++;
                    continue;
                }
                t.Weekdays++;
                bool met = metDays.Contains(day);
                if (earlyDays.Contains(day) && !met) t.AloneBusy++;
                else if (fresh) t.SomethingNew++;
                else if (met) t.MetNothingNew++;
                else t.NotMet++;
            }
            t.Facts = story.KnownFacts.Count(f => f.day >= firstDay && f.day <= lastDay);
            t.Memories = story.Memories.Count(m => m.day >= firstDay && m.day <= lastDay);
            t.Dates = story.Dates.Count(d => d.day >= firstDay && d.day <= lastDay);
            t.Spends = story.Ledger.Count(l => l.amount < 0 && l.day >= firstDay && l.day <= lastDay);
            t.Events = sim.State.Events.History.Count(h => h.day >= firstDay && h.day <= lastDay && !EarlyLife.IsSegmentEvent(h.eventId));
            t.EarlySpent = -story.Ledger.Where(l => l.amount < 0 && l.day >= firstDay && l.day <= lastDay && earlyNotes.Contains(l.reason)).Sum(l => l.amount);
            return t;
        }

        /// <summary>第五週結束時的錢包（照收支的紀錄從一開始的錢往下算）。</summary>
        public static int WalletAfterEarlyWeeks(RouteSim sim) =>
            sim.Story.Ledger.Where(l => l.day < EarlyWeeks * 7).Sum(l => l.amount) + sim.Story.Rules.startingMoney;

        static string Row(string name, List<Tally> all)
        {
            double M(System.Func<Tally, int> pick) => BalanceLab.Median(all.Select(pick));
            return $"| {name} | {M(t => t.Weekdays)} | **{M(t => t.NotMet)}**（{all.Min(t => t.NotMet)}–{all.Max(t => t.NotMet)}） | {M(t => t.MetNothingNew)} | {M(t => t.AloneBusy)} | {M(t => t.SomethingNew)} | "
                + $"{M(t => t.Empty)} | {M(t => t.SaturdaysBusy)}／{M(t => t.Saturdays)} | {M(t => t.Facts)} | {M(t => t.Memories)} | {M(t => t.Dates)} | {M(t => t.Spends)} | {M(t => t.EarlySpent)} | {M(t => t.Events)} |";
        }

        const string Header =
            "| 玩法 | 平日 | 那一天什麼都沒有（最少–最多） | 遇到了、沒有新東西 | 一個人的日子有事做 | 有新東西 | 開工前的「空的平日」算法 | 星期六有做事 | 新知道的事 | 回憶 | 約會 | 花錢的次數 | 一個人的回家路花的錢 | 和她的事件 |\n" +
            "|---|---|---|---|---|---|---|---|---|---|---|---|---|---|";

        [Test]
        public void EarlyWeeks_HowManyDaysAreEmpty_WritesTheTable()
        {
            var text = new StringBuilder();
            text.AppendLine("# 前五週有多空（EarlyWeeksProbe 寫的；每種玩法 20 個種子，數字是中位數；真的內容＋流程＋日常＋對話＋一個人的回家路）");
            text.AppendLine();
            text.AppendLine("「那一天什麼都沒有」＝沒遇到她，而且那一天沒有任何事件、沒有新知道的事、新的回憶、約會、花錢，也沒有一個人的那一段。");
            text.AppendLine("「一個人的日子有事做」＝她不在你這一班，回家路上演了一段只有你的事（不管有沒有花錢）。「開工前的空的平日」＝沒遇到她＋遇到了沒有新東西（舊的算法，對照用）。");
            text.AppendLine("每種玩法跑兩次：「沒有一個人的回家路」（earlySegmentChance = 0，等於開工前）和「現在」。前五週一共 25 個平日、5 個星期六。");
            text.AppendLine();
            var bots = new List<(string name, System.Func<RouteSim.Bot> make)>
            {
                ("用心的玩家", () => new BalanceAttentiveBot()),
                ("普通的玩家", () => new NormalBot()),
            };
            foreach (var bot in bots)
            {
                foreach ((string label, StoryRules rules) in new[] { ("沒有一個人的回家路（開工前）", new StoryRules { earlySegmentChance = 0 }), ("現在", new StoryRules()) })
                {
                    List<RouteSim> sims = BalanceLab.Play(bot.make, rules);
                    Assert.AreEqual(BalanceLab.Seeds, sims.Count);
                    text.AppendLine($"## {bot.name}：{label}");
                    text.AppendLine();
                    text.AppendLine(Header);
                    text.AppendLine(Row($"第 1–{EarlyWeeks} 週", sims.Select(s => Count(s, 0, EarlyWeeks * 7 - 1)).ToList()));
                    for (int week = 0; week < 12; week++)
                    {
                        int first = week * 7;
                        text.AppendLine(Row($"第 {week + 1} 週", sims.Select(s => Count(s, first, first + 6)).ToList()));
                    }
                    text.AppendLine();
                    // 前五週最常發生的事件（哪幾種、平均幾次）
                    var byEvent = sims.SelectMany(s => s.State.Events.History.Where(h => h.day < EarlyWeeks * 7).Select(h => h.eventId))
                        .GroupBy(id => id).OrderByDescending(g => g.Count()).Take(14)
                        .Select(g => $"{g.Key} {g.Count() / (double)sims.Count:0.#}");
                    text.AppendLine("前五週的事件（平均每局幾次）：" + string.Join("、", byEvent));
                    var bySpend = sims.SelectMany(s => s.Story.Ledger.Where(l => l.amount < 0 && l.day < EarlyWeeks * 7).Select(l => l.reason))
                        .GroupBy(r => r).OrderByDescending(g => g.Count()).Take(10)
                        .Select(g => $"{g.Key} {g.Count() / (double)sims.Count:0.#}");
                    text.AppendLine("前五週花錢的地方（平均每局幾次）：" + string.Join("、", bySpend));
                    text.AppendLine($"第五週結束時的錢包（中位數）：{BalanceLab.Median(sims.Select(WalletAfterEarlyWeeks))}");
                    text.AppendLine();
                }
            }
            BalanceLab.Write("early-weeks.md", text.ToString());
            Debug.Log("[前五週有多空]\n" + text);
        }
    }
}
