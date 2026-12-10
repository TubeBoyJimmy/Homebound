using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using Homebound.Core;
using Homebound.Runtime.Content;
using Homebound.Tests.EditMode.StoryLayer;

namespace Homebound.Tests.EditMode.Early
{
    /// <summary>
    /// 【自動測試】一個人的回家路（第八批 early）的對話（Dialogue/Early/*.yarn）照現有對話的同一個標準（StoryLinesTests）：
    /// 每個選單至少兩個沒有條件的選項；用到的她的事、節點都在資料和專案裡；說話的人只有她、你；稱呼一律「你」；沒有酒。另外：
    /// <list type="bullet">
    /// <item>她不在場的那幾段（Early.yarn）：她不說話；沒有任何詢問（ask、offer）；不多給「知道的事」（整個 Early 資料夾沒有 learn、use、memory、relate）。</item>
    /// <item>每一段的選項和 Core 的表（EarlyLife.Segments）一一對上、順序一樣；要花錢、要買給她的選項才有條件（early_can），條件裡就是它自己。</item>
    /// <item>有「下次的話」的每一段都有說起它的節點（Early_Tell_段落 id），裡面最後說完（early_told）。</item>
    /// <item>問她要不要你帶的東西：一定有她說不要的路，好好接受（respect_refusal），沒有再問一次的路。</item>
    /// <item>不寫「四下無人」這一類的話；現有的對話只多了一行 detour（Daily.yarn 的 Daily_Followup 最後）。</item>
    /// </list>
    /// </summary>
    public class EarlyLinesTests
    {
        const string Folder = "Assets/Homebound/Dialogue/";
        const string EarlyFolder = Folder + "Early/";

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

        static List<Node> EarlyNodes() => Directory.GetFiles(EarlyFolder, "*.yarn").OrderBy(f => f).SelectMany(Nodes).ToList();
        static List<Node> AloneNodes() => Nodes(EarlyFolder + "Early.yarn");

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

        /// <summary>這個選項底下（更深的那幾行）的文字。</summary>
        static List<Line> Body(Node node, Line option)
        {
            var body = new List<Line>();
            int start = node.Lines.IndexOf(option);
            for (int k = start + 1; k < node.Lines.Count && node.Lines[k].Indent > option.Indent; k++) body.Add(node.Lines[k]);
            return body;
        }

        [Test]
        public void EveryNode_IsInTheProject()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>("Assets/Homebound/Content/ContentLibrary.asset");
            string[] project = library.dialogue.NodeNames;
            var needed = new List<string> { EarlyLife.HomeNode, EarlyLife.AskHomeNode, EarlyLife.FollowupNode, EarlyLife.OfferNode, "Early_OfferYes", "Early_OfferNo" };
            foreach (EarlySegment s in EarlyLife.Segments)
            {
                needed.Add(s.Node);
                if (s.HasSeed) needed.Add(s.TellNode);
            }
            foreach (string node in needed) CollectionAssert.Contains(project, node, $"對話專案裡要有 {node}");
        }

        [Test]
        public void EveryMenu_HasTwoFreeOptions()
        {
            int menus = 0;
            foreach (Node node in EarlyNodes())
                foreach (List<Line> menu in Menus(node))
                {
                    menus++;
                    int free = menu.Count(o => Condition(o).Length == 0);
                    Assert.GreaterOrEqual(free, 2, $"{node}（第 {menu[0].Number} 行）：沒有條件的選項至少兩個：" + string.Join("／", menu.Select(o => o.Text)));
                }
            Assert.GreaterOrEqual(menus, EarlyLife.Segments.Count + 5, "應該找到很多個選單（解析可能錯了）");
        }

        /// <summary>每一段的選單和 Core 的表一一對上：每個選項底下都是 early_choose 自己那一個 id，順序和表一樣；只有花錢、買給她的選項有條件，條件是 early_can 它自己。</summary>
        [Test]
        public void SegmentMenus_MatchTheTable_OptionByOption()
        {
            Dictionary<string, Node> alone = AloneNodes().ToDictionary(n => n.Title);
            foreach (EarlySegment segment in EarlyLife.Segments)
            {
                Assert.IsTrue(alone.TryGetValue(segment.Node, out Node node), $"Early.yarn 裡要有 {segment.Node}");
                List<List<Line>> menus = Menus(node);
                Assert.AreEqual(1, menus.Count, $"{node}：一段一個選單");
                List<Line> menu = menus[0];
                Assert.AreEqual(segment.Options.Count, menu.Count, $"{node}：選項的數目和表一樣");
                for (int i = 0; i < menu.Count; i++)
                {
                    EarlyOption expected = segment.Options[i];
                    List<string> chosen = Body(node, menu[i]).Select(l => Regex.Match(l.Text, @"^<<early_choose\s+""([^""]+)""\s*>>$")).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
                    CollectionAssert.AreEqual(new[] { expected.Id }, chosen, $"{node}（第 {menu[i].Number} 行）：第 {i + 1} 個選項是 {expected.Id}");
                    bool paid = expected.Cost > 0 || expected.Item.Length > 0;
                    string condition = Condition(menu[i]);
                    if (paid) Assert.AreEqual($"early_can(\"{expected.Id}\")", condition.Trim(), $"{node}（第 {menu[i].Number} 行）：要花錢、要買給她的選項，條件是 early_can 它自己");
                    else Assert.AreEqual(string.Empty, condition, $"{node}（第 {menu[i].Number} 行）：不用錢的選項沒有條件（玩家可以選不做）");
                }
            }
        }

        [Test]
        public void AloneNodes_SheDoesNotSpeak_NoQuestionsToHer_NoKnowledge()
        {
            List<Node> alone = AloneNodes();
            Assert.GreaterOrEqual(alone.Count, EarlyLife.Segments.Count + 2);
            foreach (Node node in alone)
                foreach (Line line in node.Lines)
                {
                    Assert.IsFalse(Regex.IsMatch(line.Text, @"^她\s*:"), $"{node}（第 {line.Number} 行）：她不在場，不說話：{line.Text}");
                    Assert.IsFalse(Regex.IsMatch(line.Text, @"<<\s*(ask|offer|respect_refusal|face)\b"), $"{node}（第 {line.Number} 行）：她不在場，沒有任何對她的詢問：{line.Text}");
                }
            foreach (Node node in EarlyNodes())
                foreach (Line line in node.Lines)
                {
                    Assert.IsFalse(Regex.IsMatch(line.Text, @"<<\s*(learn|use|memory|relate|spend)\b"), $"{node}（第 {line.Number} 行）：不多給「知道的事」、回憶、數值（錢只經過 early_choose）：{line.Text}");
                    // 遇到她時的節點是從別人的對話 detour 過來的：<<stop>> 會把整段對話停掉
                    Assert.IsFalse(Regex.IsMatch(line.Text, @"<<\s*stop\b"), $"{node}（第 {line.Number} 行）：不要用 <<stop>>（detour 過來的節點會把整段對話停掉）");
                }
        }

        [Test]
        public void EarlyLines_UseRealIds_SpeakersAreHerAndYou_NoAlcohol_NoWatcherLines()
        {
            StoryCatalog catalog = StoryRealContentBotTests.RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message);
            var titles = new HashSet<string>(Directory.GetFiles(Folder, "*.yarn", SearchOption.AllDirectories).SelectMany(Nodes).Select(n => n.Title));
            var options = new HashSet<string>(EarlyLife.Segments.SelectMany(s => s.Options).Select(o => o.Id));
            int checkedIds = 0;
            foreach (Node node in EarlyNodes())
                foreach (Line line in node.Lines)
                {
                    foreach (Match m in Regex.Matches(line.Text, @"knows\(""([^""]+)""\)"))
                    {
                        Assert.IsNotNull(catalog.Fact(m.Groups[1].Value), $"{node}（第 {line.Number} 行）：她的事「{m.Groups[1].Value}」不在 facts.json");
                        checkedIds++;
                    }
                    foreach (Match m in Regex.Matches(line.Text, @"visited_count\(""([^""]+)""\)"))
                        Assert.IsTrue(titles.Contains(m.Groups[1].Value), $"{node}（第 {line.Number} 行）：visited_count 的節點 {m.Groups[1].Value} 不存在");
                    foreach (Match m in Regex.Matches(line.Text, @"early_(?:can|cost|choose)\s*\(?\s*""([^""]+)"""))
                        Assert.IsTrue(options.Contains(m.Groups[1].Value), $"{node}（第 {line.Number} 行）：選項 {m.Groups[1].Value} 不在 EarlyLife 的表裡");
                    foreach (Match m in Regex.Matches(line.Text, @"early_seed_opt\(\)\s*==\s*""([^""]+)"""))
                        Assert.IsTrue(options.Contains(m.Groups[1].Value), $"{node}（第 {line.Number} 行）：選項 {m.Groups[1].Value} 不在表裡");
                    Assert.IsFalse(line.Text.Contains("妳"), $"{node}（第 {line.Number} 行）：稱呼一律寫「你」");
                    Assert.IsFalse(line.Text.Contains("酒"), $"{node}（第 {line.Number} 行）：沒有酒");
                    foreach (string word in new[] { "四下無人", "沒有人看到", "沒人看到", "沒有人在看", "沒人在看", "趁沒人", "沒有人發現", "只剩下你" })
                        Assert.IsFalse(line.Text.Contains(word), $"{node}（第 {line.Number} 行）：不寫「{word}」這一類的話");
                    Match speaker = Regex.Match(line.Text, @"^([^\s<>（(\-][^:：]*?):\s");
                    if (speaker.Success) CollectionAssert.Contains(new[] { "她", "你" }, speaker.Groups[1].Value, $"{node}（第 {line.Number} 行）：說話的人只能是她或你");
                }
            Assert.Greater(checkedIds, 15, "應該檢查到很多個 knows（解析可能錯了）");
        }

        [Test]
        public void TellNodes_EndWithTold_OfferHasARefusalPath_NoAskingAgain()
        {
            Dictionary<string, Node> nodes = EarlyNodes().ToDictionary(n => n.Title);
            foreach (EarlySegment s in EarlyLife.Segments.Where(s => s.HasSeed))
            {
                Assert.IsTrue(nodes.TryGetValue(s.TellNode, out Node tell), $"要有 {s.TellNode}");
                Assert.AreEqual("<<early_told>>", tell.Lines.Last().Text, $"{tell}：最後一行是 <<early_told>>（說完了才不再提）");
                Assert.IsTrue(tell.Lines.Any(l => l.Text.StartsWith("你:", StringComparison.Ordinal)), $"{tell}：是你說起那件事");
                Assert.IsTrue(tell.Lines.Any(l => l.Text.StartsWith("她:", StringComparison.Ordinal)), $"{tell}：她回一兩句");
            }
            foreach (EarlySegment s in EarlyLife.Segments.Where(s => !s.HasSeed))
                Assert.IsFalse(nodes.ContainsKey(s.TellNode), $"{s.Id} 沒有下次的話，不要有 {s.TellNode}");

            Node offer = nodes[EarlyLife.OfferNode];
            Line ask = offer.Lines.Single(l => l.Text == $"<<ask \"{EarlyLife.OfferRequestId}\">>");
            Line option = offer.Lines.Last(l => l.IsOption && offer.Lines.IndexOf(l) < offer.Lines.IndexOf(ask));
            StringAssert.Contains($"can_ask(\"{EarlyLife.OfferRequestId}\")", Condition(option), "問得出口才有這個選項");
            Assert.AreEqual(1, offer.Lines.Count(l => l.Text.StartsWith("<<ask", StringComparison.Ordinal)), "只問一次");
            Assert.IsTrue(offer.Lines.Any(l => l.Text == "<<detour Early_OfferNo>>"), "她說不要的那一條路");
            Node no = nodes["Early_OfferNo"];
            List<List<Line>> menus = Menus(no);
            Assert.AreEqual(1, menus.Count);
            foreach (Line o in menus[0])
                Assert.IsTrue(Body(no, o).Any(l => l.Text == "<<respect_refusal>>"), $"{no}（第 {o.Number} 行）：每一條路都好好接受她的拒絕");
            foreach (Node node in EarlyNodes())
                Assert.IsFalse(node.Lines.Any(l => l.Text.Contains("再問")), $"{node}：沒有再問一次的路");
        }

        /// <summary>現有的對話只多了一行：Daily.yarn 的 Daily_Followup 最後一行 detour 到 Early_Followup；其他現有的檔都沒有提到 Early_ 的節點。</summary>
        [Test]
        public void ExistingDialogues_OnlyGainOneDetourLine()
        {
            string daily = File.ReadAllText(Folder + "Daily/Daily.yarn");
            Assert.AreEqual(1, Regex.Matches(daily, @"^<<detour Early_Followup>>\s*$", RegexOptions.Multiline).Count, "Daily.yarn：只多了單獨一行的 detour");
            Node followup = Nodes(Folder + "Daily/Daily.yarn").Single(n => n.Title == "Daily_Followup");
            Assert.AreEqual("<<detour Early_Followup>>", followup.Lines.Last().Text, "加在 Daily_Followup 的最後（她接完你昨晚的訊息之後）");
            foreach (string file in Directory.GetFiles(Folder, "*.yarn", SearchOption.AllDirectories))
            {
                if (file.Replace('\\', '/').Contains("/Early/") || file.Replace('\\', '/').EndsWith("Daily/Daily.yarn")) continue;
                StringAssert.DoesNotContain("Early_", File.ReadAllText(file), $"{Path.GetFileName(file)}：現有的對話不改");
            }
        }
    }
}
