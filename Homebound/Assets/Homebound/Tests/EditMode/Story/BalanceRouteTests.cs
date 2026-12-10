using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 第八批 W4-H（balance）的驗收：十二週的節奏。機器人玩家（<see cref="RouteSim"/>）在「真的內容＋流程＋日常＋對話」的世界裡
    /// （<see cref="BalanceLab"/>），每一種跑 20 個種子（1–20），看結局、成為戀人的週、每個階段待幾天、約會的三種結果、去處、錢包、
    /// 「想做的事錢不夠」的星期。數字的出處和每一次調整在 tools-balance/results/（tuning-log.md、after.md）；表也寫到 Homebound/Logs/balance-report.md。
    /// <list type="bullet">
    /// <item>用心的（選話題、記得用上、主動約、星期六出門、偶爾買她提過的東西、每次約會拍照）：絕大多數好結局，第 7–10 週成為戀人、中位數第 8 週、
    /// 最早不早於第 6 週；錢包到結局時不到 2 萬，而且碰過「想做的事錢不夠」。</item>
    /// <item>不買禮物的用心玩家也到得了（禮物看得到效果，但不是必要的）。</item>
    /// <item>普通的（話題會選、不踩雷、一週約一次、不特別買禮物、星期六一半在家）：大約一半好結局，成功的比用心的晚。</item>
    /// <item>只會乾等的、只花錢的：到不了戀人（R4、R9：錢、禮物、知道幾件事都不是她答應的理由，只決定能不能開口）。</item>
    /// <item>加班賺錢的（每天搭最晚的一班）：錢最多，但到不了、或很晚才到。</item>
    /// <item>照片不算進告白的條件（<see cref="StoryRules.photosCountForMilestones"/> 預設關著、回憶 14 筆；2026-12-10 照量到的結果定的）：
    /// 拍不拍照的用心玩家都走得到。「算、回憶 22 筆」的那一組只留在報表裡對照（那樣的話從不拍照的用心玩家很難走到）。</item>
    /// </list>
    /// 內容（對話、事件、去處）改了，這裡的數字會跟著變：先看 Logs/balance-report.md 再決定改哪一邊。
    /// </summary>
    public class BalanceRouteTests
    {
        /// <summary>照片算進條件時，告白要的回憶（對照用；預設是照片不算、14 筆，寫在 <see cref="StoryRules.milestones"/>）。</summary>
        public const int ConfessMemoriesWithPhotos = 22;

        sealed class Results
        {
            public List<RouteSim> Attentive, AttentiveNoPhoto, AttentiveNoGift, Normal, NormalNoPhoto, Idle, IdleWatching, Spender, SpenderTopics, Overtime;
            public List<RouteSim> CountedAttentive, CountedAttentiveNoPhoto, CountedNormal;
            public string Text;
        }

        static Results _results;

        static StoryRules PhotosCounted()
        {
            var rules = new StoryRules { photosCountForMilestones = true };
            rules.Requirement("confess").memories = ConfessMemoriesWithPhotos;
            return rules;
        }

        static Results Get()
        {
            if (_results != null) return _results;
            var r = new Results
            {
                Attentive = BalanceLab.Play(() => new BalanceAttentiveBot()),
                AttentiveNoPhoto = BalanceLab.Play(() => new BalanceAttentiveBot(photos: RouteSim.PhotoHabit.Never)),
                AttentiveNoGift = BalanceLab.Play(() => new BalanceAttentiveBot(gifts: false)),
                Normal = BalanceLab.Play(() => new NormalBot()),
                NormalNoPhoto = BalanceLab.Play(() => new NormalBot(RouteSim.PhotoHabit.Never)),
                Idle = BalanceLab.Play(() => new IdleBot()),
                IdleWatching = BalanceLab.Play(() => new IdleBot(watching: true)),
                Spender = BalanceLab.Play(() => new SpenderBot()),
                SpenderTopics = BalanceLab.Play(() => new SpenderBot(topicsUntilFriends: true)),
                Overtime = BalanceLab.Play(() => new OvertimeBot()),
                CountedAttentive = BalanceLab.Play(() => new BalanceAttentiveBot(), PhotosCounted()),
                CountedAttentiveNoPhoto = BalanceLab.Play(() => new BalanceAttentiveBot(photos: RouteSim.PhotoHabit.Never), PhotosCounted()),
                CountedNormal = BalanceLab.Play(() => new NormalBot(), PhotosCounted()),
            };
            var text = new StringBuilder();
            text.AppendLine("# 第八批 W4-H：十二週的節奏（BalanceRouteTests 寫的；每種機器人 20 個種子，真的內容＋流程＋日常＋對話）");
            text.AppendLine();
            var rows = new List<(string name, List<RouteSim> sims)>
            {
                ("用心（每次約會拍照）", r.Attentive), ("用心（從不拍照）", r.AttentiveNoPhoto), ("用心（不買禮物）", r.AttentiveNoGift),
                ("普通（每次約會拍照）", r.Normal), ("普通（從不拍照）", r.NormalNoPhoto), ("只會乾等", r.Idle), ("只會乾等（每天看著她）", r.IdleWatching),
                ("只花錢", r.Spender), ("只花錢（朋友以前會選話題）", r.SpenderTopics), ("加班賺錢（每天最晚一班）", r.Overtime),
                ($"對照：照片算（回憶 {ConfessMemoriesWithPhotos}）：用心（每次拍照）", r.CountedAttentive),
                ($"對照：照片算（回憶 {ConfessMemoriesWithPhotos}）：用心（從不拍照）", r.CountedAttentiveNoPhoto),
                ($"對照：照片算（回憶 {ConfessMemoriesWithPhotos}）：普通", r.CountedNormal),
            };
            text.AppendLine(BalanceLab.Header);
            foreach (var row in rows) text.AppendLine(BalanceLab.Row(row.name, row.sims));
            text.AppendLine();
            text.AppendLine(BalanceLab.StageHeader);
            foreach (var row in rows) text.AppendLine(BalanceLab.StageRow(row.name, row.sims));
            text.AppendLine();
            text.AppendLine(BalanceLab.WeeklyMoney("用心（每次約會拍照）", r.Attentive));
            text.AppendLine(BalanceLab.WeeklyMoney("用心（不買禮物）", r.AttentiveNoGift));
            text.AppendLine(BalanceLab.WeeklyMoney("普通（每次約會拍照）", r.Normal));
            text.AppendLine(BalanceLab.WeeklyMoney("加班賺錢", r.Overtime));
            text.AppendLine($"用心的約會的分數：{BalanceLab.ScoreSpread(r.Attentive)}");
            text.AppendLine($"普通的約會的分數：{BalanceLab.ScoreSpread(r.Normal)}");
            text.AppendLine($"用心的玩家「想做的事錢不夠」是哪些事：{BalanceLab.ShortfallSpread(r.Attentive)}");
            text.AppendLine();
            text.AppendLine("## 每一局（用心、普通）");
            text.AppendLine(BalanceLab.Lines(r.Attentive));
            text.AppendLine(BalanceLab.Lines(r.Normal));
            r.Text = text.ToString();
            BalanceLab.Write("balance-report.md", r.Text);
            Debug.Log("[第八批 W4-H] 十二週的節奏：\n" + r.Text);
            _results = r;
            return r;
        }

        static string Show() => Get().Text;

        [Test]
        public void Attentive_MostlyGood_LoversAroundWeek8_NotBeforeWeek6()
        {
            List<RouteSim> sims = Get().Attentive;
            List<int> weeks = BalanceLab.LoversWeeks(sims);
            Assert.GreaterOrEqual(BalanceLab.Good(sims), 18, "20 個種子至少 18 個好結局\n" + Show());
            Assert.That(BalanceLab.Median(weeks), Is.InRange(7.5, 8.5), "成為戀人的週，中位數第 8 週\n" + Show());
            Assert.GreaterOrEqual(weeks.Min(), 6, "最早不早於第 6 週\n" + Show());
            Assert.GreaterOrEqual(weeks.Count(w => w >= 7 && w <= 10), 16, "大多數在第 7–10 週\n" + Show());
        }

        [Test]
        public void Attentive_MoneyIsAChoice_WalletUnder20000_AndSomeWeeksAreShort()
        {
            List<RouteSim> sims = Get().Attentive;
            Assert.Less(BalanceLab.Median(sims.Select(s => s.Story.Money)), 20000, "最後的錢包中位數不到 2 萬\n" + Show());
            Assert.GreaterOrEqual(BalanceLab.Median(sims.Select(s => s.ShortfallWeeks)), 2, "有幾個星期「想做的事錢不夠，得選」\n" + Show());
            foreach (RouteSim s in sims) Assert.GreaterOrEqual(s.Story.Money, 0, "錢不會變成負的");
        }

        /// <summary>這一局某一階待了幾天（走到這一階到走到下一階；沒走到下一階是 -1）。</summary>
        static int StageDays(RouteSim s, int stage) => s.StageDay[stage] >= 0 && s.StageDay[stage + 1] >= 0 ? s.StageDay[stage + 1] - s.StageDay[stage] : -1;

        [Test]
        public void Attentive_StagesTakeTheirTime()
        {
            List<RouteSim> sims = Get().Attentive;
            Assert.That(BalanceLab.Median(BalanceLab.StageWeeks(sims, 2)), Is.InRange(2, 3), "第 2–3 週聊得來\n" + Show());
            Assert.That(BalanceLab.Median(BalanceLab.StageWeeks(sims, 3)), Is.InRange(4, 5), "第 4–5 週朋友\n" + Show());
            Assert.That(BalanceLab.Median(BalanceLab.StageWeeks(sims, 4)), Is.InRange(5.5, 7), "第 6–7 週曖昧\n" + Show());
            // 聊得來、朋友、曖昧各至少待五個通勤日左右（不會兩天跳兩級）。點頭之交→聊得來只看她在月台的心情（E10），常常隔天就聊開，不算在這裡
            foreach (int stage in new[] { 2, 3, 4 })
                foreach (RouteSim s in sims)
                {
                    int days = StageDays(s, stage);
                    if (days >= 0) Assert.GreaterOrEqual(days, 5, $"{RouteSim.StageName((RelationshipStage)stage)}只待了 {days} 天（種子 {s.State.Seed}）\n" + Show());
                }
        }

        [Test]
        public void Attentive_DatesHaveThreeOutcomes_AndThereIsStillSomethingNewAfterConfessing()
        {
            List<RouteSim> sims = Get().Attentive;
            int ordinary = sims.Sum(s => s.Tiers[DateTier.Ordinary]), happy = sims.Sum(s => s.Tiers[DateTier.Happy]), unforgettable = sims.Sum(s => s.Tiers[DateTier.Unforgettable]);
            double share = unforgettable / (double)Math.Max(1, ordinary + happy + unforgettable);
            Assert.That(share, Is.InRange(0.15, 0.35), "難忘大約兩到三成\n" + Show());
            Assert.Greater(ordinary, 0, "也有普通的約會");
            Assert.GreaterOrEqual(BalanceLab.Median(sims.Select(s => s.Story.VenuesVisited)), 7, "到結局時去過 7 個以上的去處\n" + Show());
            Assert.IsTrue(sims.All(s => BalanceLab.VenuesBy(s, 41) < 10), "不是第 6 週就把十個去處全部去完\n" + Show());
        }

        [Test]
        public void Attentive_WithoutGifts_StillReachesTheGoodEnding()
        {
            Results r = Get();
            Assert.AreEqual(0, r.AttentiveNoGift.Sum(s => s.GiftsGiven), "這個機器人不買禮物");
            Assert.GreaterOrEqual(BalanceLab.Good(r.AttentiveNoGift), 16, "不買禮物的用心玩家至少 16／20 好結局（禮物是加分，不是必要的）\n" + Show());
            Assert.Greater(BalanceLab.Median(r.AttentiveNoGift.Select(s => s.Story.Money)), BalanceLab.Median(r.Attentive.Select(s => s.Story.Money)),
                "不買禮物的錢包比較多：禮物真的花錢\n" + Show());
        }

        [Test]
        public void Normal_AboutHalf_AndLater()
        {
            List<RouteSim> sims = Get().Normal;
            // 目標：20 個種子 8–13 個（2026-12-10 量到 8 個）。內容改了會上下一兩個，這裡留一點餘裕；差太多才是平衡跑掉了
            Assert.That(BalanceLab.Good(sims), Is.InRange(6, 14), "普通的玩家大約一半好結局\n" + Show());
            Assert.GreaterOrEqual(BalanceLab.Median(BalanceLab.LoversWeeks(sims)), 10, "普通的玩家成功的在第 10–12 週才到\n" + Show());
        }

        [Test]
        public void Idle_NeverLovers()
        {
            Results r = Get();
            foreach (List<RouteSim> sims in new[] { r.Idle, r.IdleWatching })
                foreach (RouteSim s in sims)
                {
                    Assert.AreEqual(0, s.LoversWeek, $"只會乾等的到不了戀人（種子 {s.State.Seed}）：\n" + s.Summary());
                    Assert.AreNotEqual(Ending.Good, s.Ending);
                    Assert.LessOrEqual(s.Story.CountMemories(MemoryKind.Unforgettable), 1, "只去咖啡廳的人最多一筆難忘（告白要兩筆）");
                }
        }

        [Test]
        public void SpendingAlone_NeverLovers()
        {
            Results r = Get();
            foreach (List<RouteSim> sims in new[] { r.Spender, r.SpenderTopics })
                foreach (RouteSim s in sims)
                {
                    Assert.AreEqual(0, s.LoversWeek, $"只花錢的到不了戀人（種子 {s.State.Seed}）：\n" + s.Summary());
                    Assert.AreEqual(0, s.Story.KnownDeepCount, "深的事只能聊出來");
                }
        }

        [Test]
        public void Overtime_MoreMoney_ButTimeWithHerMatters()
        {
            Results r = Get();
            Assert.Greater(BalanceLab.Median(r.Overtime.Select(s => s.MoneyEarned)), BalanceLab.Median(r.Attentive.Select(s => s.MoneyEarned)), "加班賺錢的錢最多\n" + Show());
            List<int> weeks = BalanceLab.LoversWeeks(r.Overtime);
            Assert.IsTrue(weeks.Count <= 2 || BalanceLab.Median(weeks) >= 11, "加班賺錢的到不了、或很晚才到\n" + Show());
        }

        /// <summary>
        /// 里程碑多出來的條件（第八批 W4-H：交換聯絡方式 14 件、第一次約會 26 件）只決定能不能開口、她會不會先提（R4）：
        /// 還不到時選項不出現、她也不提；到了之後答不答應照舊是她的決定（她累的時候說現在不要）。用真的內容、遊戲的預設數字。
        /// </summary>
        [Test]
        public void Milestones_ContactsAndFirstDate_OnlyDecideWhetherYouCanAsk()
        {
            StoryCatalog real = StoryRealContentBotTests.RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message, "真的內容要讀得乾淨");
            var rules = new StoryRules();
            foreach ((string request, RelationshipStage stage) in new[] { ("exchange_contacts", RelationshipStage.Chatting), ("first_date", RelationshipStage.Friends) })
            {
                int need = rules.Requirement(request).facts;
                Assert.Greater(need, 0, request + "：有條件");
                GameState state = StoryTestUtil.NewState(stage, real, new StoryRules(), Mood.Happy);
                TestUtil.SetValues(state, StoryTestUtil.Heroine, 40, 30, 10);
                List<string> learnable = real.Facts.Where(f => f.MinStage <= stage && !f.IsDeep).Select(f => f.Id).ToList();
                Assert.GreaterOrEqual(learnable.Count, need, request + "：這個階段聽得到的事要夠多");
                StoryTestUtil.Know(state, 0, learnable.Take(need - 1).ToArray());
                EventSession before = state.BeginEvent(StoryTestUtil.Talk, 0);
                Assert.AreEqual(StoryState.MissingFacts, before.MissingFor(request), request);
                Assert.IsFalse(before.CanAsk(request), request + "：還不到時選項不出現");
                Assert.IsNull(before.Offer(request), request + "：她也不會先提");
                before.End();
                StoryTestUtil.Know(state, 0, learnable[need - 1]);
                EventSession after = state.BeginEvent(StoryTestUtil.Talk, 1);
                Assert.IsTrue(after.CanAsk(request), request + "：知道夠多件之後可以開口");
                after.End();
                state.Relationships.SetMood(StoryTestUtil.Heroine, Mood.Stressed);
                EventSession tired = state.BeginEvent(StoryTestUtil.Talk, 2);
                Assert.IsTrue(tired.CanAsk(request));
                Assert.AreEqual(ConsentOutcome.NotNow, tired.Ask(request).Outcome, request + "：條件到了，答不答應還是她的決定（R4、R6）");
                tired.End();
            }
        }

        [Test]
        public void PhotosNotCounted_WithFourteenMemories_PhotoHabitDoesNotDecideIt()
        {
            Results r = Get();
            Assert.IsFalse(new StoryRules().photosCountForMilestones, "預設：照片不算進里程碑的回憶筆數");
            foreach (List<RouteSim> sims in new[] { r.Attentive, r.AttentiveNoPhoto })
            {
                Assert.GreaterOrEqual(BalanceLab.Good(sims), 18, "照片不算的時候，拍不拍照的用心玩家都走得到\n" + Show());
                Assert.That(BalanceLab.Median(BalanceLab.LoversWeeks(sims)), Is.InRange(7.5, 8.5), "一樣是第 8 週左右\n" + Show());
            }
            foreach (List<RouteSim> sims in new[] { r.Normal, r.NormalNoPhoto })
                Assert.That(BalanceLab.Good(sims), Is.InRange(5, 14), "普通的玩家拍不拍照都是大約一半到三分之一\n" + Show());
        }
    }
}
