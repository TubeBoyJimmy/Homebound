using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Homebound.Core;
using Homebound.Runtime.Look;
using Homebound.Runtime.Save;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 她的衣櫃（第八批 W4-G）的純規則：今天是哪個場合、同場合的第幾天、輪替（相鄰不重複、每一套都會出現、同一個種子結果一樣、換種子順序不同）、
    /// 勾選的預設和「最後一個勾不能取消」、造型小檔的第 2 版（舊的第 1 版讀得進來）、測試模式沒換存檔路徑時不寫檔。
    /// </summary>
    public class WardrobeEditTests
    {
        const int Seed = 20261205;

        static readonly string[] Three = { "outfit_001", "outfit_002", "outfit_003" };

        /// <summary>第 w 週的星期六（第 0 天是星期一）。</summary>
        static int Saturday(int week) => week * 7 + 5;

        // ================================================================ 場合、第幾天

        [Test]
        public void Occasion_MondayToFridayIsWeekday_SaturdayIsHoliday()
        {
            for (int week = 0; week < 3; week++)
            {
                for (int d = 0; d < 5; d++)
                    Assert.AreEqual(WardrobeOccasion.Weekday, WardrobeRules.OccasionOf(week * 7 + d), $"第 {week * 7 + d} 天是星期{d + 1}：平日");
                Assert.AreEqual(WardrobeOccasion.Holiday, WardrobeRules.OccasionOf(Saturday(week)), "星期六：假日");
                Assert.AreEqual(WardrobeOccasion.Holiday, WardrobeRules.OccasionOf(week * 7 + 6), "星期日（不玩）也當假日");
            }
        }

        [Test]
        public void Ordinal_CountsWorkdaysAcrossTheWeekend_AndOneSaturdayPerWeek()
        {
            Assert.AreEqual(4, WardrobeRules.OrdinalOf(4), "第一個星期五是第 5 個上班日（從 0 算是 4）");
            Assert.AreEqual(5, WardrobeRules.OrdinalOf(7), "下個星期一緊接在星期五後面");
            Assert.AreEqual(WardrobeRules.OrdinalOf(11) + 1, WardrobeRules.OrdinalOf(14), "星期五 → 星期一：相鄰");
            for (int week = 0; week < 10; week++)
                Assert.AreEqual(week, WardrobeRules.OrdinalOf(Saturday(week)), "每個星期六一個");
        }

        // ================================================================ 輪替

        [Test]
        public void ThreeHolidayOutfits_EightSaturdays_NoNeighboursRepeat_AllAppear_SameSeedSame_OtherSeedDifferent()
        {
            List<string> first = Saturdays(Seed, 0, 8);
            TestContext.WriteLine("種子 " + Seed + "：" + string.Join("、", first));
            for (int i = 1; i < first.Count; i++)
                Assert.AreNotEqual(first[i - 1], first[i], $"第 {i} 和第 {i + 1} 個星期六不同一套");
            CollectionAssert.IsSubsetOf(Three, first, "八個星期六裡三套都出現過");
            CollectionAssert.AreEqual(first, Saturdays(Seed, 0, 8), "同一個種子重跑：結果一樣");

            List<string> other = Saturdays(Seed + 1, 0, 8);
            TestContext.WriteLine("種子 " + (Seed + 1) + "：" + string.Join("、", other));
            CollectionAssert.AreNotEqual(first, other, "換一個種子：順序不同");
            for (int i = 1; i < other.Count; i++) Assert.AreNotEqual(other[i - 1], other[i]);
        }

        static List<string> Saturdays(int seed, int fromWeek, int count)
        {
            var list = new List<string>();
            for (int w = fromWeek; w < fromWeek + count; w++)
            {
                int day = Saturday(w);
                list.Add(WardrobeRules.Pick(seed, WardrobeRules.OccasionOf(day), WardrobeRules.OrdinalOf(day), Three));
            }
            return list;
        }

        [Test]
        public void Rotation_NeverRepeatsBackToBack_AndEveryWindowOf2nMinus1HasEveryOutfit_ForManySeedsAndSizes()
        {
            for (int n = 2; n <= 5; n++)
            {
                List<string> candidates = Enumerable.Range(1, n).Select(i => $"outfit_{i:000}").ToList();
                for (int seed = 1; seed <= 40; seed++)
                    foreach (WardrobeOccasion occasion in WardrobeRules.Occasions)
                    {
                        List<string> seq = WardrobeRules.Sequence(seed, occasion, 0, 60, candidates);
                        for (int i = 1; i < seq.Count; i++)
                            Assert.AreNotEqual(seq[i - 1], seq[i], $"{n} 套、種子 {seed}、{occasion}：第 {i} 天和前一天同一套");
                        for (int start = 0; start + 2 * n - 1 <= seq.Count; start++)
                            CollectionAssert.IsSubsetOf(candidates, seq.GetRange(start, 2 * n - 1), $"{n} 套、種子 {seed}：連續 {2 * n - 1} 天每一套都有出現");
                    }
            }
        }

        [Test]
        public void Rotation_OneCandidateAlwaysThatOne_NoneIsNull_WeekdayAndHolidayAreIndependent()
        {
            Assert.IsNull(WardrobeRules.Pick(Seed, WardrobeOccasion.Weekday, 3, new string[0]));
            for (int i = 0; i < 10; i++) Assert.AreEqual("outfit_007", WardrobeRules.Pick(Seed, WardrobeOccasion.Holiday, i, new[] { "outfit_007" }));
            List<string> weekday = WardrobeRules.Sequence(Seed, WardrobeOccasion.Weekday, 0, 12, Three);
            List<string> holiday = WardrobeRules.Sequence(Seed, WardrobeOccasion.Holiday, 0, 12, Three);
            CollectionAssert.AreNotEqual(weekday, holiday, "平日和假日各自輪（不同的亂數序列）");
        }

        // ================================================================ 勾選

        [Test]
        public void Slots_DefaultIsOnlyTheOriginal_BothOccasions_AndTheLastCheckCannotGo()
        {
            var data = new WardrobeData();
            var listed = new List<string> { WardrobeData.Original, "outfit_001", "outfit_002" };
            Assert.IsTrue(data.Wears(WardrobeData.Original, WardrobeOccasion.Weekday), "預設：原本的套裝平日穿");
            Assert.IsTrue(data.Wears(WardrobeData.Original, WardrobeOccasion.Holiday), "預設：原本的套裝假日穿");
            Assert.IsFalse(data.Wears("outfit_001", WardrobeOccasion.Weekday), "預設：採用的服裝兩個都沒勾");
            Assert.IsTrue(data.SlotsAreDefault);
            Assert.IsFalse(data.CanUncheck(WardrobeData.Original, WardrobeOccasion.Weekday, listed), "平日只有原本的套裝：最後一個勾不能取消");

            data.Set("outfit_001", WardrobeOccasion.Weekday, true);
            Assert.IsTrue(data.CanUncheck(WardrobeData.Original, WardrobeOccasion.Weekday, listed), "平日多勾了一套：原本的可以取消了");
            data.Set(WardrobeData.Original, WardrobeOccasion.Weekday, false);
            data.Set("outfit_002", WardrobeOccasion.Holiday, true);
            data.Set(WardrobeData.Original, WardrobeOccasion.Holiday, false);
            CollectionAssert.AreEqual(new[] { "outfit_001" }, data.Checked(WardrobeOccasion.Weekday, listed));
            CollectionAssert.AreEqual(new[] { "outfit_002" }, data.Checked(WardrobeOccasion.Holiday, listed));
            Assert.IsFalse(data.SlotsAreDefault);

            // 勾回預設的樣子：記錄裡不留多餘的那幾筆
            data.Set(WardrobeData.Original, WardrobeOccasion.Weekday, true);
            data.Set(WardrobeData.Original, WardrobeOccasion.Holiday, true);
            data.Set("outfit_001", WardrobeOccasion.Weekday, false);
            data.Set("outfit_002", WardrobeOccasion.Holiday, false);
            Assert.IsTrue(data.SlotsAreDefault);
            Assert.IsEmpty(data.slots, "和預設一樣的不寫");
        }

        [Test]
        public void Slots_ListedOrderIsKept_AndPruneDropsUnadoptedOnes()
        {
            var data = new WardrobeData();
            data.Set("outfit_003", WardrobeOccasion.Holiday, true);
            data.Set("outfit_001", WardrobeOccasion.Holiday, true);
            var listed = new List<string> { WardrobeData.Original, "outfit_001", "outfit_003" };
            CollectionAssert.AreEqual(new[] { WardrobeData.Original, "outfit_001", "outfit_003" }, data.Checked(WardrobeOccasion.Holiday, listed), "照畫面上列出來的順序");
            data.Prune(new[] { WardrobeData.Original, "outfit_001" });
            CollectionAssert.AreEqual(new[] { WardrobeData.Original, "outfit_001" }, data.Checked(WardrobeOccasion.Holiday, listed), "取消採用的那一套拿掉");
        }

        // ================================================================ 小檔的格式

        [Test]
        public void LookFile_Version1WithoutWardrobe_ReadsWithDefaults()
        {
            const string v1 = "{\"format\":\"homebound-look\",\"version\":1,\"hair\":{\"part\":\"Hair\",\"color\":\"chestnut\",\"tone\":0,\"vivid\":0}," +
                              "\"eyes\":{\"part\":\"Eyes\",\"color\":\"\",\"tone\":0,\"vivid\":0},\"models\":[],\"outfitId\":\"outfit_003\"}";
            LookBook book = LookBook.FromJson(v1);
            Assert.AreEqual("chestnut", book.hair.color, "原本的欄位照讀");
            Assert.IsNotNull(book.wardrobe, "沒有衣櫃的欄位：補預設");
            Assert.IsTrue(book.wardrobe.SlotsAreDefault, "預設：只有原本的套裝，平日、假日都穿");
            Assert.AreEqual(-1, book.wardrobe.today.day, "沒有固定下來的今天");
            Assert.AreEqual("outfit_003", book.outfitId, "舊的欄位留著（只是紀錄）");
        }

        [Test]
        public void LookFile_Version2_RoundTrips_AndOddWardrobeDataIsCleanedUp()
        {
            var book = new LookBook();
            book.wardrobe.Set("outfit_002", WardrobeOccasion.Holiday, true);
            book.wardrobe.Set(WardrobeData.Original, WardrobeOccasion.Holiday, false);
            book.wardrobe.today = new WardrobeToday { day = 12, seed = Seed, outfitId = "outfit_002", chosen = true };
            string json = book.ToJson();
            StringAssert.Contains("\"wardrobe\"", json);
            LookBook back = LookBook.FromJson(json);
            Assert.AreEqual(LookBook.CurrentVersion, back.version);
            Assert.IsTrue(back.wardrobe.Wears("outfit_002", WardrobeOccasion.Holiday));
            Assert.IsFalse(back.wardrobe.Wears(WardrobeData.Original, WardrobeOccasion.Holiday));
            Assert.IsTrue(back.wardrobe.Wears(WardrobeData.Original, WardrobeOccasion.Weekday));
            Assert.IsTrue(back.wardrobe.today.AppliesTo(12, Seed));
            Assert.IsFalse(back.wardrobe.today.AppliesTo(12, Seed + 1), "別的存檔（種子不同）不算");
            Assert.IsFalse(back.wardrobe.today.AppliesTo(13, Seed), "隔天不算");

            // 同一套寫了兩次（後面的算）、空的一筆、today 是 null：都整理好，不會當掉
            const string odd = "{\"format\":\"homebound-look\",\"version\":2,\"wardrobe\":{\"slots\":[{\"outfitId\":\"outfit_001\",\"weekday\":true,\"holiday\":false}," +
                               "{\"outfitId\":\" outfit_001 \",\"weekday\":false,\"holiday\":true},{}],\"today\":{\"day\":-7}}}";
            LookBook cleaned = LookBook.FromJson(odd);
            Assert.IsFalse(cleaned.wardrobe.Wears("outfit_001", WardrobeOccasion.Weekday), "後面那一筆算");
            Assert.IsTrue(cleaned.wardrobe.Wears("outfit_001", WardrobeOccasion.Holiday));
            Assert.AreEqual(-1, cleaned.wardrobe.today.day);
            Assert.IsTrue(cleaned.IsEmpty, "顏色沒有選：IsEmpty 只看顏色");
        }

        [Test]
        public void LookFile_TestModeWithoutSaveOverride_WardrobeChangesWriteNothing()
        {
            string saveBefore = SaveSlot.PathOverride;
            bool testModeBefore = GameSettings.TestMode;
            string tmp = Path.Combine(Path.GetTempPath(), "hb-wardrobe-edit-" + Guid.NewGuid().ToString("N"));
            try
            {
                // 換了存檔路徑：寫得出來（跟著存檔走）
                Directory.CreateDirectory(tmp);
                SaveSlot.PathOverride = Path.Combine(tmp, "slot.json");
                var book = new LookBook();
                book.wardrobe.Set("outfit_001", WardrobeOccasion.Weekday, true);
                int writes = LookStore.FileWrites;
                Assert.IsTrue(LookStore.Save(book, out string why), why);
                Assert.AreEqual(writes + 1, LookStore.FileWrites);
                Assert.IsTrue(LookStore.Load().wardrobe.Wears("outfit_001", WardrobeOccasion.Weekday), "衣櫃跟著小檔存、讀");

                // 測試模式、沒換存檔路徑：不寫（連看都不看真正的存檔資料夾）
                SaveSlot.PathOverride = null;
                GameSettings.TestMode = true;
                writes = LookStore.FileWrites;
                book.wardrobe.today = new WardrobeToday { day = 3, seed = Seed, outfitId = "outfit_001", chosen = true };
                Assert.IsTrue(LookStore.Save(book, out _), "直接略過（回傳成功）");
                Assert.AreEqual(writes, LookStore.FileWrites, "沒有寫任何檔");
                Assert.IsTrue(LookStore.Load().wardrobe.SlotsAreDefault, "讀檔直接給空的（預設）");
            }
            finally
            {
                SaveSlot.PathOverride = saveBefore;
                GameSettings.TestMode = testModeBefore;
                try
                {
                    Directory.Delete(tmp, true);
                }
                catch (IOException)
                {
                }
            }
        }

        [Test]
        public void Text_HintsAreOneSentence_AndTodayLineSaysTheDayAndOccasion()
        {
            string hint = LookText.HintCantWear("【自動測試】米色風衣", LookText.ReasonMissingFile, true);
            StringAssert.Contains("今天先穿原本的套裝", hint);
            StringAssert.EndsWith("。", hint);
            Assert.AreEqual(1, hint.Count(c => c == '。'), "一句話");
            StringAssert.Contains("先跳過這一套", LookText.HintCantWear("x", LookText.ReasonNotListed, false));
            string line = LookText.TodayLine(5, WardrobeOccasion.Holiday, "【自動測試】風衣");
            StringAssert.Contains("第 6 天", line);
            StringAssert.Contains("星期六", line);
            StringAssert.Contains("假日", line);
        }
    }
}
