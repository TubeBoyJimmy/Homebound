using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 吧台第二輪 B 段（barmilk）：台詞裡用到的飲料、狀況的名字都是程式認得的（merge.md 第 3 節第 9 點的建議：不認得的點單在 Matches 裡「什麼都算」，
    /// 打錯字不會被發現，所以在這裡抓）；E14 的熱可可那幾句照設計 §2.8 的位置。
    /// </summary>
    public class BarMilkDialogueTests
    {
        const string Folder = "Assets/Homebound/Dialogue/";

        static string E14() => File.ReadAllText(Folder + "E14_BarShift.yarn", Encoding.UTF8);

        [Test]
        public void EveryOrderNext_InEveryDialogue_IsADrinkOnTheMenu()
        {
            int found = 0;
            foreach (string file in Directory.GetFiles(Folder, "*.yarn", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(file, Encoding.UTF8), @"<<\s*order_next\s+""([^""]+)""\s*>>"))
                {
                    found++;
                    Assert.IsTrue(DrinkMenu.Exists(m.Groups[1].Value), $"{Path.GetFileName(file)}：order_next 的「{m.Groups[1].Value}」不在飲料表（DrinkMenu）");
                }
            Assert.GreaterOrEqual(found, 3, "E14 用了 order_next（熱可可、拿鐵）");
        }

        [Test]
        public void DrinkKindsAndNotes_UsedInTheBarShift_AreNamesTheGameKnows()
        {
            string text = E14();
            foreach (Match m in Regex.Matches(text, @"drink_kind\(\)\s*==\s*""([^""]*)"""))
                if (m.Groups[1].Value.Length > 0)
                    Assert.IsTrue(Enum.IsDefined(typeof(DrinkKind), m.Groups[1].Value), $"drink_kind 的「{m.Groups[1].Value}」不是 DrinkKind 的名字");
            foreach (Match m in Regex.Matches(text, @"drink_has\(""([^""]+)""\)"))
                Assert.IsTrue(Enum.IsDefined(typeof(DrinkNotes), m.Groups[1].Value), $"drink_has 的「{m.Groups[1].Value}」不是 DrinkNotes 的名字");
            foreach (Match m in Regex.Matches(text, @"drink_wanted\(\)\s*==\s*""([^""]+)"""))
                Assert.IsTrue(DrinkMenu.Exists(m.Groups[1].Value), $"drink_wanted 的「{m.Groups[1].Value}」不在飲料表");
        }

        [Test]
        public void E14_HotCocoa_IsAskedAfterTheSecondCup_TheMemoryIsBehindKnows_AndSaturdayIsMentionedOnce()
        {
            string text = E14().Replace("\r\n", "\n");
            int taste = text.IndexOf("title: E14_Taste", StringComparison.Ordinal);
            int end = text.IndexOf("title: E14_End", StringComparison.Ordinal);
            Assert.Greater(taste, 0);
            Assert.Greater(end, taste);
            string tasteNode = text.Substring(taste, end - taste);
            string endNode = text.Substring(end);
            // 第二杯之後（把空杯推回來之後、宣布下一杯之前）問推薦
            int pushedBack = tasteNode.IndexOf("把空杯推了回來", StringComparison.Ordinal);
            int ask = tasteNode.IndexOf("<<if cups_served() == 2 and bar_has_milk()>>", StringComparison.Ordinal);
            int announce = tasteNode.IndexOf("<<if drink_next() == \"pour_over\">>", StringComparison.Ordinal);
            Assert.That(ask, Is.GreaterThan(pushedBack).And.LessThan(announce), "推薦的問題在第二杯喝完、宣布下一杯之前");
            StringAssert.Contains("-> 熱可可，對吧？ <<if knows(\"likes_hot_cocoa\")>>", tasteNode, "知道她喜歡熱可可才有「記得」的選項");
            StringAssert.Contains("<<order_next \"hot_cocoa\">>", tasteNode);
            // 那一晚的熱可可：只有知道那件事才有，而且就是用上那件事的選項
            StringAssert.Contains("-> 那一晚的熱可可，也是這樣捧著喝的吧。 <<if knows(\"cocoa_first_winter\")>>", tasteNode);
            StringAssert.Contains("那一罐，太甜了。……這一杯，剛剛好。", tasteNode);
            // 收工：最後一杯是熱可可的那一句在回憶之前；星期六打工只說一次
            Assert.Less(endNode.IndexOf("今天的最後一杯，是熱可可。", StringComparison.Ordinal), endNode.IndexOf("<<memory \"bar_shift\">>", StringComparison.Ordinal));
            StringAssert.Contains("<<if not has_flag(\"told_shift\")>>", endNode);
            StringAssert.Contains("<<flag \"told_shift\">>", endNode);
            Assert.IsFalse(Regex.IsMatch(text, @"<<\s*relate\s+[^>]*>>") && Regex.Matches(text, @"<<\s*relate\s").Count != 1, "E14 不加新的 relate（平衡不變）");
            Assert.AreEqual(1, Regex.Matches(text, @"<<\s*memory\s").Count, "E14 不加新的回憶");
        }
    }
}
