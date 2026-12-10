using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using Homebound.Core;
using Homebound.Tests.EditMode.StoryLayer;

namespace Homebound.Tests.EditMode.Early
{
    /// <summary>
    /// 【自動測試】第八批（early）的驗收數字（說明書 tools-early/BRIEF.md 第 2 節）：和 <see cref="BalanceRouteTests"/> 同一個世界（<see cref="BalanceLab"/>），
    /// 每種機器人 20 個種子，「沒有一個人的回家路」（earlySegmentChance = 0，等於開工前）和「現在」各跑一次：
    /// <list type="number">
    /// <item>第 1–5 週「那一天什麼都沒有」的平日（數法照 <see cref="EarlyWeeksProbe.Count"/>）：用心的 4 天以下、普通的 6 天以下。</item>
    /// <item>十二週的節奏沒有被拉快：成為戀人的週中位數不比沒有的時候早、最早不早於第 6 週（其他門檻照 BalanceRouteTests）。</item>
    /// <item>錢在前五週有出口：用心的玩家第五週結束時的錢包比沒有的時候少；到結局時「想做的事錢不夠」的星期在 2–4 個。</item>
    /// <item>同一段兩個禮拜內不重複（每一局的發生紀錄）。</item>
    /// </list>
    /// 前後的表寫到 Homebound/Logs/early-balance.md（回報照這裡抄）。
    /// </summary>
    public class EarlyWeeksTests
    {
        sealed class Results
        {
            public List<RouteSim> AttentiveBefore, Attentive, NormalBefore, Normal, NoGiftBefore, NoGift;
            public string Text;
        }

        static Results _results;

        static StoryRules Off() => new StoryRules { earlySegmentChance = 0 };

        static Results Get()
        {
            if (_results != null) return _results;
            var r = new Results
            {
                AttentiveBefore = BalanceLab.Play(() => new BalanceAttentiveBot(), Off()),
                Attentive = BalanceLab.Play(() => new BalanceAttentiveBot()),
                NormalBefore = BalanceLab.Play(() => new NormalBot(), Off()),
                Normal = BalanceLab.Play(() => new NormalBot()),
                NoGiftBefore = BalanceLab.Play(() => new BalanceAttentiveBot(gifts: false), Off()),
                NoGift = BalanceLab.Play(() => new BalanceAttentiveBot(gifts: false)),
            };
            var text = new StringBuilder();
            text.AppendLine("# 第八批（early）：前五週的一個人的回家路，前後的數字（EarlyWeeksTests 寫的；每種機器人 20 個種子，中位數）");
            text.AppendLine();
            text.AppendLine("「之前」＝沒有一個人的回家路（earlySegmentChance = 0）；「之後」＝現在的遊戲。世界和 BalanceRouteTests 一樣（真的內容＋流程＋日常＋對話）。");
            text.AppendLine();
            text.AppendLine("| 玩法 | 第 1–5 週那一天什麼都沒有（最少–最多） | 一個人的日子有事做 | 第五週結束的錢包 | 前五週花在一個人的回家路的錢 | 好結局 | 戀人的週（中位數／最早） | 結局的錢包 | 錢不夠的星期 | 聊得來／朋友／曖昧（週） |");
            text.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach ((string name, List<RouteSim> sims) in new[]
                     {
                         ("用心：之前", r.AttentiveBefore), ("用心：之後", r.Attentive), ("普通：之前", r.NormalBefore), ("普通：之後", r.Normal),
                         ("用心、不買禮物：之前", r.NoGiftBefore), ("用心、不買禮物：之後", r.NoGift),
                     })
                text.AppendLine(Row(name, sims));
            text.AppendLine();
            text.AppendLine("## 用心的玩家（之後）：前五週每一局的段落");
            text.AppendLine();
            foreach (RouteSim s in r.Attentive)
            {
                EarlyRouteSim early = EarlyRouteSim.Of(s);
                if (early == null) continue;
                var firstWeeks = early.Log.Where(l => l.day < EarlyWeeksProbe.EarlyWeeks * 7).Select(l => $"第 {l.day + 1} 天 {l.option}");
                text.AppendLine($"- 種子 {s.State.Seed}：{string.Join("、", firstWeeks)}｜十二週：段落 {early.Segments}、說起 {early.SeedsTold}、問她要不要 {early.Offers}（收下 {early.Accepted}、說不要 {early.Declined}）、花 {early.Spent} 圓");
            }
            r.Text = text.ToString();
            BalanceLab.Write("early-balance.md", r.Text);
            Debug.Log("[第八批 early] 前後的數字：\n" + r.Text);
            _results = r;
            return r;
        }

        static string Row(string name, List<RouteSim> sims)
        {
            List<EarlyWeeksProbe.Tally> early = sims.Select(s => EarlyWeeksProbe.Count(s, 0, EarlyWeeksProbe.EarlyWeeks * 7 - 1)).ToList();
            List<int> weeks = BalanceLab.LoversWeeks(sims);
            string stages = string.Join("／", new[] { 2, 3, 4 }.Select(st => BalanceLab.Median(BalanceLab.StageWeeks(sims, st)).ToString("0.#")));
            return $"| {name} | **{BalanceLab.Median(early.Select(t => t.NotMet))}**（{early.Min(t => t.NotMet)}–{early.Max(t => t.NotMet)}） | {BalanceLab.Median(early.Select(t => t.AloneBusy))} | " +
                $"{BalanceLab.Median(sims.Select(EarlyWeeksProbe.WalletAfterEarlyWeeks)):N0} | {BalanceLab.Median(early.Select(t => t.EarlySpent)):N0} | {BalanceLab.Good(sims)}/{sims.Count} | " +
                $"{(weeks.Count == 0 ? "—" : $"{BalanceLab.Median(weeks)}／{weeks.Min()}")} | {BalanceLab.Median(sims.Select(s => s.Story.Money)):N0} | {BalanceLab.Median(sims.Select(s => s.ShortfallWeeks))} | {stages} |";
        }

        static double EmptyDays(List<RouteSim> sims) => BalanceLab.Median(sims.Select(s => EarlyWeeksProbe.Count(s, 0, EarlyWeeksProbe.EarlyWeeks * 7 - 1).NotMet));

        [Test]
        public void FirstFiveWeeks_EmptyDays_AttentiveFourOrFewer_NormalSixOrFewer()
        {
            Results r = Get();
            Assert.LessOrEqual(EmptyDays(r.Attentive), 4, "用心的玩家：第 1–5 週「那一天什麼都沒有」的平日 4 天以下\n" + r.Text);
            Assert.LessOrEqual(EmptyDays(r.Normal), 6, "普通的玩家：6 天以下\n" + r.Text);
            Assert.Greater(EmptyDays(r.AttentiveBefore), EmptyDays(r.Attentive), "比沒有的時候少\n" + r.Text);
        }

        [Test]
        public void Pacing_IsNotFaster_LoversNotEarlier()
        {
            Results r = Get();
            foreach ((List<RouteSim> before, List<RouteSim> after) in new[] { (r.AttentiveBefore, r.Attentive), (r.NoGiftBefore, r.NoGift) })
            {
                List<int> weeks = BalanceLab.LoversWeeks(after);
                Assert.GreaterOrEqual(BalanceLab.Median(weeks), BalanceLab.Median(BalanceLab.LoversWeeks(before)) - 0.01, "成為戀人的週中位數不比沒有的時候早\n" + r.Text);
                Assert.GreaterOrEqual(weeks.Min(), 6, "最早不早於第 6 週\n" + r.Text);
                for (int stage = 2; stage <= 4; stage++)
                    Assert.GreaterOrEqual(BalanceLab.Median(BalanceLab.StageWeeks(after, stage)), BalanceLab.Median(BalanceLab.StageWeeks(before, stage)) - 0.01,
                        $"第 {stage} 階不比沒有的時候早\n" + r.Text);
            }
        }

        [Test]
        public void Money_HasAnOutletEarly_ButLaterWeeksStillWork()
        {
            Results r = Get();
            double before = BalanceLab.Median(r.AttentiveBefore.Select(EarlyWeeksProbe.WalletAfterEarlyWeeks));
            double after = BalanceLab.Median(r.Attentive.Select(EarlyWeeksProbe.WalletAfterEarlyWeeks));
            Assert.Less(after, before, "第五週結束的錢包比沒有的時候少（錢有出口）\n" + r.Text);
            Assert.GreaterOrEqual(after, 20000, "只是降一些（還要留給第一次約會）\n" + r.Text);
            Assert.That(BalanceLab.Median(r.Attentive.Select(s => s.ShortfallWeeks)), Is.InRange(2, 4), "到結局時「想做的事錢不夠」的星期 2–4 個\n" + r.Text);
        }

        [Test]
        public void EverySim_NoSegmentRepeatsWithinTwoWeeks()
        {
            Results r = Get();
            int repeat = new StoryRules().earlyRepeatDays;
            foreach (RouteSim s in r.Attentive.Concat(r.Normal))
            {
                var last = new Dictionary<string, int>();
                foreach (EventFireRecord h in s.State.Events.History.Where(h => EarlyLife.IsSegmentEvent(h.eventId)).OrderBy(h => h.day))
                {
                    if (last.TryGetValue(h.eventId, out int previous))
                        Assert.GreaterOrEqual(h.day - previous, repeat, $"種子 {s.State.Seed}：{h.eventId} 在第 {previous + 1} 天和第 {h.day + 1} 天");
                    last[h.eventId] = h.day;
                }
            }
        }
    }
}
