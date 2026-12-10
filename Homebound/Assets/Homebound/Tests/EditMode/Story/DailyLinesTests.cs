using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using Homebound.Core;
using Homebound.Runtime.Content;
using Homebound.Runtime.Events;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 【自動測試】第八批 W4-A（日常）的對話（Dialogue/Daily/*.yarn）照現有對話的同一個標準（StoryLinesTests）：
    /// 每個選單至少兩個沒有條件的選項；「記得」的選項（&lt;&lt;use&gt;&gt;）都有 knows 的條件；用到的她的事、回憶都在資料裡；說話的人只有她（和她的訊息）、你；
    /// 稱呼一律「你」；沒有酒；沒有 relate（加分只經過 daily_bonus，數字在 StoryRules）。另外：現有的對話只多了一行 detour。
    /// </summary>
    public class DailyLinesTests
    {
        const string Folder = "Assets/Homebound/Dialogue/";

        sealed class Line
        {
            public int Number;
            public int Indent;
            public string Text;
            public bool IsOption => Text.StartsWith("->", StringComparison.Ordinal);
        }

        sealed class Node
        {
            public string File;
            public string Title;
            public readonly List<Line> Lines = new List<Line>();
            public override string ToString() => $"{File} 的 {Title}";
        }

        static List<Node> Nodes(string path)
        {
            var nodes = new List<Node>();
            string[] lines = File.ReadAllText(path).Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string header = lines[i].Trim();
                if (!header.StartsWith("title:", StringComparison.Ordinal)) continue;
                var node = new Node { File = Path.GetFileName(path), Title = header.Substring("title:".Length).Trim() };
                while (i < lines.Length && lines[i].Trim() != "---") i++;
                for (i++; i < lines.Length && lines[i].Trim() != "==="; i++)
                {
                    string raw = lines[i].Replace("\t", "    ");
                    string text = raw.Trim();
                    if (text.Length == 0 || text.StartsWith("//", StringComparison.Ordinal)) continue;
                    node.Lines.Add(new Line { Number = i + 1, Indent = raw.Length - raw.TrimStart(' ').Length, Text = text });
                }
                nodes.Add(node);
            }
            return nodes;
        }

        static List<Node> DailyNodes() => Directory.GetFiles(Folder + "Daily", "*.yarn").OrderBy(f => f).SelectMany(Nodes).ToList();

        static string Condition(Line option)
        {
            Match m = Regex.Match(option.Text, @"<<if\s+(.*)>>\s*$");
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        static List<List<Line>> Menus(Node node)
        {
            var menus = new List<List<Line>>();
            var taken = new HashSet<int>();
            List<Line> lines = node.Lines;
            for (int k = 0; k < lines.Count; k++)
            {
                if (!lines[k].IsOption || taken.Contains(k)) continue;
                int indent = lines[k].Indent;
                var menu = new List<Line>();
                int j = k;
                while (j < lines.Count && lines[j].IsOption && lines[j].Indent == indent)
                {
                    taken.Add(j);
                    menu.Add(lines[j]);
                    j++;
                    while (j < lines.Count && lines[j].Indent > indent) j++;
                }
                menus.Add(menu);
            }
            return menus;
        }

        static Line EnclosingOption(Node node, int index)
        {
            int minBetween = node.Lines[index].Indent;
            for (int k = index - 1; k >= 0; k--)
            {
                Line line = node.Lines[k];
                if (line.IsOption && line.Indent < minBetween) return line;
                minBetween = Math.Min(minBetween, line.Indent);
            }
            return null;
        }

        [Test]
        public void DailyNodes_AreInTheProject_EveryMenuHasTwoFreeOptions_EveryUseIsBehindKnows()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>("Assets/Homebound/Content/ContentLibrary.asset");
            string[] project = library.dialogue.NodeNames;
            foreach (string node in new[] { DailyDrinkEvent.Node, DailyDozeEvent.Node, DailyBadDayEvent.Node, DailyDelayEvent.Node, DailyReplyEvent.Node,
                         DailyUmbrellaEvent.Node, DailyUmbrellaWalkEvent.Node, "Daily_Followup", "Topic_ask_paperback", "Topic_ask_obi_line", "Topic_ask_book_finished" })
                CollectionAssert.Contains(project, node, $"對話專案裡要有 {node}");

            List<Node> nodes = DailyNodes();
            Assert.Greater(nodes.Count, 10);
            int menus = 0, uses = 0;
            foreach (Node node in nodes)
            {
                foreach (List<Line> menu in Menus(node))
                {
                    menus++;
                    int free = menu.Count(o => Condition(o).Length == 0);
                    Assert.GreaterOrEqual(free, 2, $"{node}（第 {menu[0].Number} 行）：沒有條件的選項至少兩個：" + string.Join("／", menu.Select(o => o.Text)));
                }
                for (int i = 0; i < node.Lines.Count; i++)
                {
                    Match use = Regex.Match(node.Lines[i].Text, @"^<<\s*use\s+""([^""]+)""\s*>>$");
                    if (!use.Success) continue;
                    uses++;
                    Line option = EnclosingOption(node, i);
                    Assert.IsNotNull(option, $"{node}：<<use>> 要放在「記得」的選項裡");
                    StringAssert.Contains($"knows(\"{use.Groups[1].Value}\")", Condition(option), $"{node}（第 {option.Number} 行）：「記得」的選項只有知道才出現");
                }
            }
            Assert.Greater(menus, 25, "應該找到很多個選單（解析可能錯了）");
            Assert.Greater(uses, 0, "請她喝一罐有「記得」的選項");
        }

        [Test]
        public void DailyLines_UseRealIds_SpeakersAreHerAndYou_NoAlcohol_NoRelate()
        {
            StoryCatalog catalog = StoryRealContentBotTests.RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message, "真的內容（加了她在看的書）要讀得乾淨");
            foreach (Node node in DailyNodes())
                foreach (Line line in node.Lines)
                {
                    foreach (Match m in Regex.Matches(line.Text, @"(?:<<\s*(?:learn|use)\s+""|knows\("")([^""]+)"""))
                        Assert.IsNotNull(catalog.Fact(m.Groups[1].Value), $"{node}（第 {line.Number} 行）：她的事「{m.Groups[1].Value}」不在 facts.json");
                    foreach (Match m in Regex.Matches(line.Text, @"<<\s*memory\s+""([^""]+)"""))
                        Assert.IsNotNull(catalog.Memory(m.Groups[1].Value), $"{node}（第 {line.Number} 行）：回憶「{m.Groups[1].Value}」不在 memories.json");
                    Assert.IsFalse(line.Text.Contains("妳"), $"{node}（第 {line.Number} 行）：稱呼一律寫「你」");
                    Assert.IsFalse(line.Text.Contains("酒"), $"{node}（第 {line.Number} 行）：沒有酒");
                    Assert.IsFalse(Regex.IsMatch(line.Text, @"^<<\s*relate\b"), $"{node}（第 {line.Number} 行）：日常不用 relate（加分只經過 daily_bonus，數字在 StoryRules）");
                    Match speaker = Regex.Match(line.Text, @"^([^\s<>（(\-][^:：]*?):\s");
                    if (speaker.Success)
                        CollectionAssert.Contains(new[] { "她", "你", "她（訊息）" }, speaker.Groups[1].Value, $"{node}（第 {line.Number} 行）：說話的人只能是她或你");
                }
        }

        [Test]
        public void DozeNode_AsksNothing_AndNeverDescribesHer()
        {
            // R8：她睡著的那一段沒有任何詢問（ask、offer），旁白不寫她的樣子（只寫她在睡、她醒來之後的動作）
            Node doze = DailyNodes().Single(n => n.Title == DailyDozeEvent.Node);
            foreach (Line line in doze.Lines)
            {
                Assert.IsFalse(Regex.IsMatch(line.Text, @"<<\s*(ask|offer)\b"), $"睡著的那一段不能問任何事：{line.Text}");
                // 旁白（括號裡的那幾行）不寫她的樣子；她自己說的「好丟臉」不算
                if (!line.Text.StartsWith("（", StringComparison.Ordinal) && !line.Text.StartsWith("->", StringComparison.Ordinal)) continue;
                foreach (string word in new[] { "臉", "嘴", "睫毛", "呼吸", "身體", "腿", "裙", "胸", "可愛", "靠在" })
                    Assert.IsFalse(line.Text.Contains(word), $"睡著的那一段不寫她的樣子（{word}）：{line.Text}");
            }
            int wake = doze.Lines.FindIndex(l => l.Text == "<<event she_wakes>>");
            int bonus = doze.Lines.FindIndex(l => l.Text == "<<daily_bonus \"wake\">>");
            Assert.That(bonus, Is.GreaterThan(wake), "先醒來，才有叫醒她的那一點信任");
        }

        [Test]
        public void ExistingDialogues_OnlyGainOneDetourLinePerPlace()
        {
            foreach ((string file, int count) in new[] { ("E10_PlatformMeet.yarn", 2), ("E4_OvertimeMeet.yarn", 2), ("StoryMenus.yarn", 1) })
            {
                string text = File.ReadAllText(Folder + file);
                Assert.AreEqual(count, Regex.Matches(text, @"^<<detour Daily_Followup>>\s*$", RegexOptions.Multiline).Count, $"{file}：只多了單獨一行的 detour");
            }
        }
    }
}
