using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 【自動測試】第八批 W4-A（日常）的規則（Core 的 DailyLife、StoryState 的日常那一段、StoryRules 的數字）：
    /// 雨天和誤點照種子固定、她每天在做的小事只挑看得到、看得懂的、小事件的加分有每天的上限、她晚上的訊息一則只能回一次、存檔讀得回來。
    /// </summary>
    public class DailyRulesTests
    {
        const string Tag = "【自動測試】";

        /// <summary>【自動測試】日常用的小資料：九件可以觀察的事（真的 id）、她在看的書、圍巾要先知道的毛衣、日曆的特展和上映。</summary>
        public static StoryCatalog DailyFixture(bool deepScarf = false)
        {
            FactData Fact(string id, string category, int depth, int stage, params string[] learn) => new FactData
            {
                id = id, category = category, depth = depth, minStage = stage, note = Tag + id, learn = new List<string>(learn),
            };
            var data = new StoryContentData
            {
                facts = new FactsFile
                {
                    version = 1,
                    facts =
                    {
                        Fact("likes_hot_cocoa", "Like", 1, 1, "topic", "observe"),
                        Fact("likes_window_seat", "Like", 1, 1, "topic", "observe"),
                        Fact("counts_stations", "Daily", 1, 1, "topic", "observe"),
                        Fact(DailyLife.BookFact, "Daily", 1, 1, "observe"),
                        Fact("sensitive_to_cold", "Dislike", 1, 2, "topic", "observe"),
                        Fact("shark_keychain", "Past", 1, 2, "topic", "observe"),
                        Fact("likes_lit_windows", "Like", 1, 2, "topic", "observe"),
                        Fact("wants_jelly_exhibit", "Wish", 1, 2, "topic", "observe"),
                        Fact("wants_dusk_film", "Wish", 1, 3, "topic", "observe"),
                        Fact("wants_matching_scarf", "Wish", deepScarf ? 3 : 2, 4, "topic", "observe"),
                        Fact("favorite_sweater", "Like", 1, 3, "topic"),
                        Fact("project_rejected", "Daily", 2, 3, "topic", "event"),
                    },
                },
                calendar = new CalendarFile
                {
                    version = 1,
                    days =
                    {
                        new CalendarDayData { id = "jelly_1", kind = "Exhibit", week = 6, weekday = 1, venue = "aquarium", revealFact = "", memory = "", node = "" },
                        new CalendarDayData { id = "jelly_6", kind = "Exhibit", week = 6, weekday = 6, venue = "aquarium", revealFact = "", memory = "", node = "" },
                        new CalendarDayData { id = "film", kind = "Premiere", week = 10, weekday = 6, venue = "cinema", revealFact = "wants_dusk_film", memory = "", node = "" },
                    },
                },
            };
            return new StoryCatalog(data);
        }

        static int Day(int week, int weekday) => (week - 1) * 7 + (weekday - 1);

        // ---- 日子 ----

        [Test]
        public void RainAndDelay_AreFixedBySeed_OnWeekdays_OneOrTwoRainyDaysAndOneDelayPerFortnight()
        {
            var rules = new StoryRules();
            foreach (int seed in new[] { 1, 7, 42, 20261205 })
            {
                int rainyDays = 0;
                for (int block = 0; block < 6; block++)
                {
                    List<int> rain = DailyLife.RainDays(seed, block, rules);
                    CollectionAssert.AreEqual(rain, DailyLife.RainDays(seed, block, rules), "同一個種子、同一個兩週，結果一樣");
                    Assert.That(rain.Count, Is.InRange(rules.rainPerFortnightMin, rules.rainPerFortnightMax), "每兩週一兩個雨天");
                    foreach (int d in rain)
                    {
                        Assert.IsTrue(DailyLife.IsWeekday(d), "雨天是平日");
                        Assert.GreaterOrEqual(d, DailyLife.FirstSpecialDay, "開頭兩天沒有");
                        Assert.AreEqual(block, d / 14);
                        Assert.IsTrue(DailyLife.IsRainy(seed, d, rules));
                    }
                    rainyDays += rain.Count;
                    int delay = DailyLife.DelayDay(seed, block, rules);
                    Assert.GreaterOrEqual(delay, DailyLife.FirstSpecialDay);
                    Assert.IsTrue(DailyLife.IsWeekday(delay), "誤點是平日");
                    CollectionAssert.DoesNotContain(rain, delay, "誤點和雨天不同一天");
                    int delays = 0;
                    for (int d = block * 14; d < block * 14 + 14; d++)
                        if (DailyLife.DelayMinutes(seed, d, rules) > 0) delays++;
                    Assert.AreEqual(1, delays, "每兩週一次誤點");
                    Assert.AreEqual(rules.delayMinutes, DailyLife.DelayMinutes(seed, delay, rules));
                }
                Assert.That(rainyDays, Is.InRange(6, 12), "十二週裡六到十二個雨天");
                Assert.IsFalse(DailyLife.IsRainy(seed, 5, rules) || DailyLife.IsRainy(seed, 6, rules), "週末不算（沒有通勤）");
            }
        }

        [Test]
        public void SameSeedSameDay_SameDozeBadDayUmbrellaAndNight_DifferentDaysDiffer()
        {
            var rules = new StoryRules();
            int dozes = 0, bad = 0, umbrella = 0, night = 0;
            for (int day = 0; day < 200; day++)
            {
                Assert.AreEqual(DailyLife.Dozes(7, day, rules), DailyLife.Dozes(7, day, rules));
                if (DailyLife.Dozes(7, day, rules)) dozes++;
                if (DailyLife.BadDayShows(7, day, rules)) bad++;
                if (DailyLife.SheHasUmbrella(7, day)) umbrella++;
                if (DailyLife.PlainNightMessage(7, day, rules)) night++;
            }
            Assert.That(dozes, Is.InRange(120, 180), "睡著的機率（累、坐著的日子）約四分之三");
            Assert.That(bad, Is.InRange(90, 150), "今天很糟約六成");
            Assert.That(umbrella, Is.InRange(40, 95), "傘在她手上約三分之一");
            Assert.That(night, Is.InRange(55, 110), "平常的晚上約四成會傳訊息");
        }

        // ---- 她每天在做的小事 ----

        [Test]
        public void HabitToday_OnlyObservableShallowFacts_ThatHerStageAllows_SameDaySameHabit()
        {
            GameState state = StoryTestUtil.NewState(RelationshipStage.Recognized, DailyFixture());
            Assert.IsNull(DailyLife.HabitToday(7, 3, state.Story, RelationshipStage.Recognized), "認得臉的時候還看不懂她在做什麼");
            var seen = new HashSet<string>();
            for (int day = 0; day < 70; day++)
            {
                HabitInfo h = DailyLife.HabitToday(7, day, state.Story, RelationshipStage.Acquaintance);
                Assert.IsNotNull(h);
                Assert.AreSame(h, DailyLife.HabitToday(7, day, state.Story, RelationshipStage.Acquaintance), "同一天重來一樣");
                seen.Add(h.FactId);
            }
            CollectionAssert.AreEquivalent(new[] { "likes_hot_cocoa", "likes_window_seat", "counts_stations", DailyLife.BookFact }, seen, "點頭之交：只有階段 1 的事");
            Assert.Greater(seen.Count, 2, "每天不一樣（不是每天同一件）");
        }

        [Test]
        public void HabitToday_PostersFollowTheCalendar_ScarfNeedsTheSweater_DeepFactsAreNeverObserved()
        {
            GameState state = StoryTestUtil.NewState(RelationshipStage.Dating, DailyFixture());
            StoryCatalog catalog = state.Story.Catalog;
            // 水母特展：第 6 週星期一到星期六，海報在三週前貼出來
            Assert.IsFalse(DailyLife.PosterUp(DailyLife.PosterJelly, Day(6, 1) - DailyLife.PosterLeadDays - 1, catalog));
            Assert.IsTrue(DailyLife.PosterUp(DailyLife.PosterJelly, Day(6, 1) - DailyLife.PosterLeadDays, catalog));
            Assert.IsTrue(DailyLife.PosterUp(DailyLife.PosterJelly, Day(6, 6), catalog), "特展最後一天還貼著");
            Assert.IsFalse(DailyLife.PosterUp(DailyLife.PosterJelly, Day(7, 1), catalog), "特展結束就撕掉");
            Assert.IsTrue(DailyLife.PosterUp(DailyLife.PosterDuskFilm, Day(10, 6), catalog));
            Assert.IsFalse(DailyLife.PosterUp(DailyLife.PosterDuskFilm, Day(10, 6) + 1, catalog));
            Assert.IsFalse(DailyLife.PosterUp(DailyLife.PosterScarf, Day(DailyLife.ScarfAdFromWeek, 1) - 1, catalog));
            Assert.IsTrue(DailyLife.PosterUp(DailyLife.PosterScarf, Day(DailyLife.ScarfAdFromWeek, 1), catalog));
            Assert.IsFalse(DailyLife.PosterUp(DailyLife.PosterJelly, Day(6, 1), StoryCatalog.Empty), "沒有日曆就沒有特展的海報");

            HabitInfo scarf = DailyLife.Habit("wants_matching_scarf");
            int scarfDay = Day(9, 2);
            Assert.IsFalse(DailyLife.Possible(scarf, scarfDay, state.Story, RelationshipStage.Dating), "還不知道那件毛衣：看不懂她為什麼盯著圍巾");
            StoryTestUtil.Know(state, 1, "favorite_sweater");
            Assert.IsTrue(DailyLife.Possible(scarf, scarfDay, state.Story, RelationshipStage.Dating));
            Assert.IsFalse(DailyLife.Possible(scarf, Day(7, 2), state.Story, RelationshipStage.Dating), "廣告還沒貼出來");

            GameState deep = StoryTestUtil.NewState(RelationshipStage.Dating, DailyFixture(deepScarf: true));
            StoryTestUtil.Know(deep, 1, "favorite_sweater");
            Assert.IsFalse(DailyLife.Possible(scarf, scarfDay, deep.Story, RelationshipStage.Dating), "深的事只能聊出來，不會被觀察到");
        }

        [Test]
        public void HabitToday_UnknownFirst_ThenKnownOnesJustToMakeTheDayDifferent()
        {
            GameState state = StoryTestUtil.NewState(RelationshipStage.Acquaintance, DailyFixture());
            StoryTestUtil.Know(state, 0, "likes_hot_cocoa", "likes_window_seat", "counts_stations");
            for (int day = 0; day < 30; day++)
                Assert.AreEqual(DailyLife.BookFact, DailyLife.HabitToday(7, day, state.Story, RelationshipStage.Acquaintance).FactId, "還不知道的優先");
            Assert.IsTrue(state.Story.Learn(DailyLife.BookFact, 0, LearnWays.Observe).IsNew, "觀察到：知道了那件事");
            Assert.AreEqual("observe", state.Story.KnownFacts.First(f => f.id == DailyLife.BookFact).via);
            HabitInfo known = DailyLife.HabitToday(7, 3, state.Story, RelationshipStage.Acquaintance);
            Assert.IsNotNull(known, "都知道了：從知道的裡面挑（只是讓每天不一樣）");
            Assert.IsTrue(state.Story.Knows(known.FactId));
        }

        // ---- 小事件的加分、上限 ----

        [Test]
        public void DailyBonus_IsCappedPerDay_NeverTouchesAffection_AndResetsTheNextDay()
        {
            GameState state = StoryTestUtil.NewState(RelationshipStage.Chatting, DailyFixture());
            RelationshipState before = StoryTestUtil.Her(state).Clone();
            StoryRules rules = state.Story.Rules;
            Assert.AreEqual(2, rules.dailyBonusCap, "一天最多兩點");
            Assert.AreEqual(1, state.Story.DailyBonus(5, 0, rules.wakeTrust, Tag + "叫醒她"));
            Assert.AreEqual(1, state.Story.DailyBonus(5, rules.delayChatFamiliarity, 0, Tag + "誤點"));
            Assert.AreEqual(0, state.Story.DailyBonus(5, 0, rules.umbrellaTrust, Tag + "共撐一把傘"), "到上限了：不再加");
            RelationshipState after = StoryTestUtil.Her(state);
            Assert.AreEqual(before.trust + 1, after.trust);
            Assert.AreEqual(before.familiarity + 1, after.familiarity);
            Assert.AreEqual(before.affection, after.affection, "日常的小事件不加好感");
            Assert.AreEqual(2, state.Story.DailyBonusOn(5));
            Assert.AreEqual(1, state.Story.DailyBonus(6, 0, 1, Tag + "隔天"), "隔天重新算");
            Assert.AreEqual((0, 1), rules.DailyBonusFor("wake"));
            Assert.AreEqual((0, 1), rules.DailyBonusFor("quiet"));
            Assert.AreEqual((1, 0), rules.DailyBonusFor("delay"));
            Assert.AreEqual((0, 1), rules.DailyBonusFor("umbrella"));
            Assert.AreEqual((0, 0), rules.DailyBonusFor("stare"), "不認得的沒有加分");
        }

        [Test]
        public void Rules_RejectNegativeDailyNumbers_AndOutOfRangeChances()
        {
            Assert.IsEmpty(new StoryRules().Validate());
            Assert.IsNotEmpty(new StoryRules { wakeTrust = -1 }.Validate());
            Assert.IsNotEmpty(new StoryRules { dailyBonusCap = -1 }.Validate());
            Assert.IsNotEmpty(new StoryRules { dozeChance = 1.5 }.Validate());
            Assert.IsNotEmpty(new StoryRules { rainPerFortnightMin = 3, rainPerFortnightMax = 2 }.Validate());
            Assert.IsNotEmpty(new StoryRules { observeSeconds = 0 }.Validate());
        }

        // ---- 她晚上的訊息、你的回覆 ----

        [Test]
        public void NightReply_OncePerMessage_FollowupOnLaterDays_WindowsExpire()
        {
            GameState state = StoryTestUtil.NewState(RelationshipStage.Friends, DailyFixture());
            StoryState story = state.Story;
            Assert.IsFalse(story.CanReply(3), "還沒有訊息");
            story.RecordNightMessage(3, "woke");
            Assert.IsTrue(story.CanReply(3), "當天晚上就可以回");
            Assert.IsTrue(story.CanReply(4), "隔天早上也可以");
            Assert.IsFalse(story.CanReply(3 + StoryState.ReplyWindowDays + 1), "太久了就算了");
            Assert.IsFalse(story.FollowupPending(4), "還沒回");
            Assert.IsTrue(story.Reply(4, "warm"));
            Assert.IsFalse(story.Reply(4, "sticker"), "一則只能回一次");
            Assert.IsFalse(story.CanReply(4));
            Assert.AreEqual("woke", story.ReplyKind);
            Assert.AreEqual("warm", story.ReplyId);
            Assert.IsFalse(story.FollowupPending(3), "同一天不接");
            Assert.IsTrue(story.FollowupPending(4), "隔天遇到她時她接一句");
            Assert.IsFalse(story.FollowupPending(3 + StoryState.FollowupWindowDays + 1), "太久了就不提");
            story.MarkFollowupHeard();
            Assert.IsFalse(story.FollowupPending(4), "接過了就不再提");
            story.RecordNightMessage(5, "plain");
            Assert.IsTrue(story.CanReply(5), "新的一則可以回");
            story.RecordNightMessage(6, string.Empty);
            Assert.AreEqual(5, story.NightMessageDay, "沒有種類的不記");
        }

        [Test]
        public void DailySave_RoundTripsThroughJson_AndOldSavesGetDefaults()
        {
            GameState state = StoryTestUtil.NewState(RelationshipStage.Friends, DailyFixture());
            state.Story.RecordNightMessage(8, "drink_cocoa");
            state.Story.Reply(8, "tease");
            StorySaveData data = state.Story.Capture();
            string json = JsonUtility.ToJson(data);
            StorySaveData back = JsonUtility.FromJson<StorySaveData>(json);
            GameState restored = StoryTestUtil.NewState(RelationshipStage.Friends, DailyFixture());
            restored.Story.Restore(back);
            Assert.AreEqual(8, restored.Story.NightMessageDay);
            Assert.AreEqual("drink_cocoa", restored.Story.NightMessageKind);
            Assert.AreEqual("tease", restored.Story.ReplyId);
            Assert.IsTrue(restored.Story.FollowupPending(9));
            StringAssert.DoesNotContain("cafe", json, "存檔裡沒有地點的名字");

            StorySaveData old = JsonUtility.FromJson<StorySaveData>("{\"money\":4200}");
            Assert.AreEqual(-1, old.nightDay, "舊存檔沒有這幾個欄位：用預設值");
            Assert.AreEqual(-1, old.replyDay);
            Assert.AreEqual(string.Empty, old.replyId);
            GameState upgraded = StoryTestUtil.NewState(RelationshipStage.Friends, DailyFixture());
            upgraded.Story.Restore(old);
            Assert.IsFalse(upgraded.Story.CanReply(10));
            Assert.IsFalse(upgraded.Story.FollowupPending(10));
            Assert.AreEqual(4200, upgraded.Story.Money);
        }
    }
}
