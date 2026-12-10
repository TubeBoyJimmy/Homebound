using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Homebound.Core;
using Homebound.Tests.EditMode.StoryLayer;

namespace Homebound.Tests.EditMode.Nights
{
    /// <summary>
    /// 【自動測試】第八批 W4-B（nights）：兩個夜晚的事件的台詞（Dialogue/Nights/E5_LastTrain.yarn、E6_StuckElevator.yarn）和 E9 這一晚的分路，
    /// 照第一輪（lines）的標準檢查。直接讀 .yarn 的文字（註解以外的行），不進 Play Mode：
    /// <list type="bullet">
    /// <item>回憶：E5 留 depot_night、E6 留 stuck_elevator；E6 的回憶只在「好好陪了她」的那條路上（<c>$e6_warm</c>）。</item>
    /// <item>「記得」的選項：每個 <c>&lt;&lt;use "x"&gt;&gt;</c> 都在有 <c>knows("x")</c> 條件的選項裡；兩個事件各至少一個。</item>
    /// <item>每個選單至少兩個沒有條件的選項；說話的人只有她和你；稱呼一律「你」；已知的矛盾和平日才說得通的話不出現。</item>
    /// <item>同意：E5 只有一個 <c>&lt;&lt;offer "lean_on_shoulder"&gt;&gt;</c>（她提出）；機廠的那一段、受困的那一段沒有任何 ask／offer；
    /// 機廠的那一段在 <c>&lt;&lt;event wake&gt;&gt;</c> 之前沒有任何選項（兩個人都睡著，R8）。</item>
    /// <item>用到的她的事、回憶都在資料裡；relate 的數字和機器人的模擬（<see cref="NightsRouteSim"/>）一樣。</item>
    /// <item>E9：E9_Start 一開始就先判斷是不是機廠的那一晚（在 day_variant 輪流的外層）；這一晚的道別沒有 relate、不問要不要來你家。</item>
    /// </list>
    /// </summary>
    public class NightsLinesTests
    {
        const string Folder = "Assets/Homebound/Dialogue/";
        const string E5File = Folder + "Nights/E5_LastTrain.yarn";
        const string E6File = Folder + "Nights/E6_StuckElevator.yarn";
        const string E9File = Folder + "E9_Farewell.yarn";

        sealed class YarnLine
        {
            public int Number;
            public int Indent;
            public string Text;
            public bool IsOption => Text.StartsWith("->", StringComparison.Ordinal);
        }

        sealed class YarnNode
        {
            public string File;
            public string Title;
            public readonly List<YarnLine> Lines = new List<YarnLine>();
            public override string ToString() => $"{File} 的 {Title}";
        }

        static List<YarnNode> Nodes(string path)
        {
            Assert.IsTrue(File.Exists(path), "找不到 " + path);
            var nodes = new List<YarnNode>();
            string[] lines = File.ReadAllText(path).Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string header = lines[i].Trim();
                if (!header.StartsWith("title:", StringComparison.Ordinal)) continue;
                var node = new YarnNode { File = Path.GetFileName(path), Title = header.Substring("title:".Length).Trim() };
                while (i < lines.Length && lines[i].Trim() != "---") i++;
                for (i++; i < lines.Length && lines[i].Trim() != "==="; i++)
                {
                    string raw = lines[i].Replace("\t", "    ");
                    string text = raw.Trim();
                    if (text.Length == 0 || text.StartsWith("//", StringComparison.Ordinal)) continue;
                    node.Lines.Add(new YarnLine { Number = i + 1, Indent = raw.Length - raw.TrimStart(' ').Length, Text = text });
                }
                nodes.Add(node);
            }
            return nodes;
        }

        static List<YarnNode> Nights() => Nodes(E5File).Concat(Nodes(E6File)).ToList();

        static List<YarnNode> NightsAndFarewell() => Nights().Concat(Nodes(E9File).Where(n => n.Title == "E9_DepotNight")).ToList();

        static string Condition(YarnLine option)
        {
            Match m = Regex.Match(option.Text, @"<<if\s+(.*)>>\s*$");
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        static List<List<YarnLine>> Menus(YarnNode node)
        {
            var menus = new List<List<YarnLine>>();
            var taken = new HashSet<int>();
            List<YarnLine> lines = node.Lines;
            for (int k = 0; k < lines.Count; k++)
            {
                if (!lines[k].IsOption || taken.Contains(k)) continue;
                int indent = lines[k].Indent;
                var menu = new List<YarnLine>();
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

        static YarnLine EnclosingOption(YarnNode node, int index)
        {
            int minBetween = node.Lines[index].Indent;
            for (int k = index - 1; k >= 0; k--)
            {
                YarnLine line = node.Lines[k];
                if (line.IsOption && line.Indent < minBetween) return line;
                minBetween = Math.Min(minBetween, line.Indent);
            }
            return null;
        }

        /// <summary>第 index 行外面的 if 那一行（往上找縮排比它小的 &lt;&lt;if …&gt;&gt;）；沒有是 null。</summary>
        static YarnLine EnclosingIf(YarnNode node, int index)
        {
            int indent = node.Lines[index].Indent;
            for (int k = index - 1; k >= 0; k--)
            {
                YarnLine line = node.Lines[k];
                if (line.Indent >= indent) continue;
                if (line.Text.StartsWith("<<if ", StringComparison.Ordinal)) return line;
                indent = line.Indent;
            }
            return null;
        }

        static IEnumerable<string> Ids(string text, string pattern) => Regex.Matches(text, pattern).Cast<Match>().Select(m => m.Groups[1].Value);

        [Test]
        public void Memories_AreLeft_E6OnlyOnTheWarmPath()
        {
            List<YarnNode> e5 = Nodes(E5File), e6 = Nodes(E6File);
            Assert.IsTrue(e5.SelectMany(n => n.Lines).Any(l => l.Text == "<<memory \"depot_night\">>"), "E5 要留下回憶 depot_night");
            YarnNode rescue = e6.Single(n => n.Title == "E6_Rescue");
            int at = rescue.Lines.FindIndex(l => l.Text == "<<memory \"stuck_elevator\">>");
            Assert.GreaterOrEqual(at, 0, "E6 要留下回憶 stuck_elevator");
            YarnLine guard = EnclosingIf(rescue, at);
            Assert.IsNotNull(guard, "E6 的回憶只在好好陪了她的路上");
            StringAssert.Contains("$e6_warm", guard.Text, "E6 的回憶只在 $e6_warm 的那條路上（一路敷衍的不留）");
            Assert.AreEqual(1, e6.SelectMany(n => n.Lines).Count(l => l.Text.StartsWith("<<memory", StringComparison.Ordinal)), "E6 只有一個地方留回憶");
        }

        [Test]
        public void RememberOptions_EachUseIsBehindKnows_AndBothEventsHaveOne()
        {
            int uses = 0;
            foreach (YarnNode node in NightsAndFarewell())
                for (int i = 0; i < node.Lines.Count; i++)
                {
                    Match use = Regex.Match(node.Lines[i].Text, @"^<<\s*use\s+""([^""]+)""\s*>>$");
                    if (!use.Success) continue;
                    uses++;
                    YarnLine option = EnclosingOption(node, i);
                    Assert.IsNotNull(option, $"{node}（第 {node.Lines[i].Number} 行）：<<use>> 要放在「記得」的選項裡");
                    StringAssert.Contains($"knows(\"{use.Groups[1].Value}\")", Condition(option), $"{node}（第 {option.Number} 行）：「記得」的選項只有知道那件事才出現");
                }
            Assert.GreaterOrEqual(uses, 5, "兩個事件加起來的「記得」的選項（解析可能錯了）");
            Assert.IsTrue(Nodes(E6File).Single(n => n.Title == "E6_Stuck").Lines.Any(l => l.Text == "<<use \"afraid_of_small_spaces\">>"), "燈一暗就有「記得」的選項");
            Assert.IsTrue(Nodes(E5File).SelectMany(n => n.Lines).Any(l => l.Text == "<<use \"likes_lit_windows\">>"), "機廠的窗：「記得」的選項");
            Assert.IsTrue(Nodes(E5File).SelectMany(n => n.Lines).Any(l => l.Text == "<<use \"friday_pudding\">>"), "星期五的布丁：「記得」的選項");
        }

        [Test]
        public void EveryMenu_HasAtLeastTwoOptionsWithoutConditions()
        {
            int menus = 0;
            foreach (YarnNode node in NightsAndFarewell())
                foreach (List<YarnLine> menu in Menus(node))
                {
                    menus++;
                    int free = menu.Count(o => Condition(o).Length == 0);
                    Assert.GreaterOrEqual(free, 2, $"{node}（第 {menu[0].Number} 行）：沒有條件的選項至少兩個：" + string.Join("／", menu.Select(o => o.Text)));
                }
            Assert.Greater(menus, 15, "應該找到很多個選單（解析可能錯了）");
        }

        [Test]
        public void Consent_OnlyHerOfferOnTheTrain_NothingWhileAsleep_NothingInTheDepotOrTheElevator()
        {
            List<YarnNode> e5 = Nodes(E5File), e6 = Nodes(E6File);
            string[] all = e5.Concat(e6).SelectMany(n => n.Lines).Select(l => l.Text).ToArray();
            Assert.AreEqual(1, all.Count(t => Regex.IsMatch(t, @"^<<\s*offer\s")), "兩個事件裡只有一個 offer（她問能不能靠一下）");
            Assert.IsTrue(e5.Single(n => n.Title == "E5_LastTrain").Lines.Any(l => l.Text.StartsWith("<<offer \"lean_on_shoulder\"", StringComparison.Ordinal)), "提出的是她（offer）");
            Assert.IsFalse(all.Any(t => Regex.IsMatch(t, @"<<\s*ask\s") || t.Contains("can_ask(")), "兩個事件裡沒有任何你開口問的同意請求");
            foreach (YarnNode node in e5.Where(n => n.Title != "E5_LastTrain").Concat(e6))
                Assert.IsFalse(node.Lines.Any(l => l.Text.Contains("<<offer")), $"{node}：受困的那一段、機廠的那一段沒有任何同意請求");
            YarnNode depot = e5.Single(n => n.Title == "E5_Depot");
            int wake = depot.Lines.FindIndex(l => l.Text == "<<event wake>>");
            Assert.Greater(wake, 0, "機廠的那一段一開始兩個人都在睡，要有 <<event wake>>");
            for (int i = 0; i < wake; i++)
            {
                Assert.IsFalse(depot.Lines[i].IsOption, $"{depot}（第 {depot.Lines[i].Number} 行）：睡著的那一段沒有任何選項（R8）");
                Assert.IsFalse(Regex.IsMatch(depot.Lines[i].Text, @"^她:|^你:"), $"{depot}（第 {depot.Lines[i].Number} 行）：睡著的那一段沒有人說話");
            }
        }

        [Test]
        public void Speakers_AddressWithNi_NoKnownContradictions_NoWeekdayOnlyLines()
        {
            int checkedLines = 0;
            foreach (YarnNode node in NightsAndFarewell())
                foreach (YarnLine line in node.Lines)
                {
                    checkedLines++;
                    Assert.IsFalse(line.Text.Contains("妳"), $"{node}（第 {line.Number} 行）：稱呼對方一律寫「你」");
                    Match speaker = Regex.Match(line.Text, @"^([^\s<>（(\-][^:：]*?):\s");
                    if (speaker.Success) CollectionAssert.Contains(new[] { "她", "你" }, speaker.Groups[1].Value, $"{node}（第 {line.Number} 行）：說話的人只能是她或你");
                    foreach (string word in new[] { "乾杯", "下一站下車", "下一站就到", "年底了嘛", "再繼續。）", "明天車上見", "明天也要上班", "明天還要上班", "酒" })
                        Assert.IsFalse(line.Text.Contains(word), $"{node}（第 {line.Number} 行）：「{word}」：{line.Text}");
                }
            Assert.Greater(checkedLines, 150);
        }

        [Test]
        public void LearnUseMemory_OnlyUseIdsThatAreInTheData_RelateMatchesTheBotSim()
        {
            StoryCatalog catalog = StoryRealContentBotTests.RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message, "真的內容要讀得乾淨");
            int ids = 0;
            foreach (YarnNode node in NightsAndFarewell())
                foreach (YarnLine line in node.Lines)
                {
                    foreach (string id in Ids(line.Text, @"<<\s*(?:learn|use)\s+""([^""]+)""").Concat(Ids(line.Text, @"knows\(""([^""]+)""\)")))
                    {
                        Assert.IsNotNull(catalog.Fact(id), $"{node}（第 {line.Number} 行）：她的事「{id}」不在 facts.json");
                        ids++;
                    }
                    foreach (string id in Ids(line.Text, @"<<\s*memory\s+""([^""]+)""").Concat(Ids(line.Text, @"has_memory\(""([^""]+)""\)")))
                    {
                        Assert.IsNotNull(catalog.Memory(id), $"{node}（第 {line.Number} 行）：回憶「{id}」不在 memories.json");
                        ids++;
                    }
                }
            Assert.Greater(ids, 20);
            string[] relates = Nights().SelectMany(n => n.Lines.Select(l => (n.Title, Match: Regex.Match(l.Text, @"^<<\s*relate\s+(-?\d+)\s+(-?\d+)\s+(-?\d+)"))))
                .Where(x => x.Match.Success).Select(x => $"{x.Title}:{x.Match.Groups[1].Value} {x.Match.Groups[2].Value} {x.Match.Groups[3].Value}").ToArray();
            CollectionAssert.AreEqual(new[]
            {
                $"E5_Rescue:{NightsRouteSim.DepotRelate.f} {NightsRouteSim.DepotRelate.a} {NightsRouteSim.DepotRelate.t}",
                $"E6_Rescue:{NightsRouteSim.StuckRelate.f} {NightsRouteSim.StuckRelate.a} {NightsRouteSim.StuckRelate.t}",
            }, relates, "relate 只有兩個（兩個事件的結尾），數字和機器人的模擬一樣");
        }

        [Test]
        public void Farewell_DepotNightBranch_IsOutsideTheRotation_NoRelate_NoComeOver()
        {
            List<YarnNode> e9 = Nodes(E9File);
            YarnNode start = e9.Single(n => n.Title == "E9_Start");
            Assert.AreEqual("<<if depot_tonight()>>", start.Lines[0].Text, "E9_Start 一開始先判斷是不是機廠的那一晚（在 day_variant 輪流的外層）");
            Assert.AreEqual("<<jump E9_DepotNight>>", start.Lines[1].Text);
            YarnNode depot = e9.Single(n => n.Title == "E9_DepotNight");
            Assert.IsFalse(depot.Lines.Any(l => l.Text.StartsWith("<<relate", StringComparison.Ordinal)), "這一晚的道別沒有 relate（E9 的數字照舊）");
            Assert.IsFalse(depot.Lines.Any(l => l.Text.Contains("come_over")), "已經快兩點了：這一晚不問要不要來你家");
            Assert.IsFalse(depot.Lines.Any(l => l.Text.Contains("Flow_GiftOffer")), "這一晚不拿準備的東西給她");
            Assert.IsTrue(depot.Lines.Any(l => l.Text.Contains("can_ask(\"confess\")")), "告白照樣可以開口（能不能開口照 can_ask，答不答應照她）");
            Assert.IsTrue(depot.Lines.Any(l => l.Text.Contains("$say_see_you_close")), "跳到告白之前先設好她說的「明天見／星期一見」");
        }
    }
}
