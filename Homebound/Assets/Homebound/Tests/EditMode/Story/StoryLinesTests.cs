using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 第八批 W3-B（lines）：現有的事件對話（E1–E18）照小傳改寫、和「她的事」那一套接成一齣戲之後的檢查。
    /// 直接讀 .yarn 的文字（註解以外的行），不進 Play Mode：
    /// <list type="bullet">
    /// <item>十筆事件的回憶：每一筆在它那個事件「真的發生那件事」的節點裡有 <c>&lt;&lt;memory&gt;&gt;</c>（電梯受困、末班車睡過頭、共撐一把傘三個事件還沒有對話：等那個事件寫好時一定要有）。</item>
    /// <item>對話用到的她的事、回憶都在資料裡（learn、use、knows、memory、has_memory）。</item>
    /// <item>「記得」的選項：五個約會事件的 First／Second／Third／Usual 每一段至少一個；E9、E13、E14 至少一個；每個 <c>&lt;&lt;use "x"&gt;&gt;</c> 所在的選項都有 <c>knows("x")</c> 的條件。</item>
    /// <item>每個選單至少兩個沒有條件的選項（「流程」那一邊接手、只改文字的三個選單除外）；沒有一個選單全部都有條件。</item>
    /// <item>已知的矛盾不會回來：整個 Dialogue 沒有「乾杯」「下一站下車」「下一站就到」「年底了嘛」；水族館的長凳沒有椅背。</item>
    /// <item>每條 relate 的數字和開工前一樣（機器人玩家的模擬 RouteSim 照這些數字寫）。</item>
    /// </list>
    /// 範圍：Dialogue/E*.yarn 全部、StoryMenus.yarn 的 TrainChat_Start、Dialogue/Story/Activities.yarn 裡現有五個去處的活動節點
    /// （和約會事件合成一場戲的那幾個）。工具資料夾裡的 check_lines.py 檢查的是同一批規則（不用開 Unity）。
    /// </summary>
    public class StoryLinesTests
    {
        const string Folder = "Assets/Homebound/Dialogue/";

        // ---- 讀 .yarn（只認得這個專案用到的寫法：節點、選項、if、指令）----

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

        /// <summary>一個 .yarn 檔的節點（註解和空行拿掉；縮排照空白數，Tab 算四格）。</summary>
        static List<YarnNode> Nodes(string path)
        {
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

        /// <summary>
        /// 這一輪改寫的事件檔（E1–E18 現有的 14 個）。「流程」那一邊這一波會新增別的 .yarn 檔（星期六、新的去處），
        /// 那些不在這裡的範圍；「已知的矛盾不會回來」那一條照樣查整個 Dialogue。
        /// </summary>
        static string[] EventFiles() => RelatesBefore.Keys.Select(f => Folder + f).OrderBy(f => f).ToArray();

        static List<YarnNode> EventNodes() => EventFiles().SelectMany(Nodes).ToList();

        /// <summary>這一輪改寫的範圍：E*.yarn、車上聊天的開場、現有五個去處的活動節點。</summary>
        static List<YarnNode> Scope()
        {
            List<YarnNode> scope = EventNodes();
            scope.AddRange(Nodes(Folder + "StoryMenus.yarn").Where(n => n.Title == "TrainChat_Start"));
            scope.AddRange(Nodes(Folder + "Story/Activities.yarn").Where(n => Regex.IsMatch(n.Title, @"^Act_(cafe|park|aquarium|restaurant|cinema)_")));
            return scope;
        }

        /// <summary>選項的條件（行尾的 &lt;&lt;if …&gt;&gt; 裡面的運算式）；沒有條件是空字串。</summary>
        static string Condition(YarnLine option)
        {
            Match m = Regex.Match(option.Text, @"<<if\s+(.*)>>\s*$");
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        /// <summary>節點裡的每一個選單（同一個縮排、連在一起的選項；選項底下更深的行是那個選項的內容，裡面的選單另外算一個）。</summary>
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

        /// <summary>包住第 index 行的最裡面那個選項（往上找：縮排比這一行小、中間每一行都比它深的選項）；不在選項裡是 null。</summary>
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

        static IEnumerable<string> Ids(string text, string pattern) => Regex.Matches(text, pattern).Cast<Match>().Select(m => m.Groups[1].Value);

        // ---- 回憶 ----

        /// <summary>十筆事件的回憶 → 留下它的事件檔和節點（真的發生那件事的地方，而且只在好的那條路上）。</summary>
        static readonly (string memory, string file, string node)[] EventMemories =
        {
            ("badge_returned", "E1_DroppedBadge.yarn", "E1_Returned"),
            ("first_talk", "E4_OvertimeMeet.yarn", "E4_FirstTalk"),
            ("first_talk", "E10_PlatformMeet.yarn", "E10_FirstTalk"),
            ("exchanged_contacts", "E8_ExchangeContacts.yarn", "E8_Exchanged"),
            ("first_date", "E12_CafeDate.yarn", "E12_First"),
            ("she_visited", "E13_Visit.yarn", "E13_Start"),
            ("bar_shift", "E14_BarShift.yarn", "E14_End"),
            ("confession", "E9_Farewell.yarn", "E9_Confess"),
        };

        /// <summary>事件還沒有對話的三筆（DESIGN.md §2.7 的 E5 末班車睡過頭、E6 電梯受困、E7 下雨共傘）：檔案出現時一定要留下回憶。</summary>
        static readonly (string memory, string filePrefix)[] PendingMemories =
        {
            ("depot_night", "E5_"),
            ("stuck_elevator", "E6_"),
            ("shared_umbrella", "E7_"),
        };

        [Test]
        public void EventMemories_AreLeftWhereTheyHappen_OnTheGoodPathOnly()
        {
            StoryCatalog catalog = StoryRealContentBotTests.RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message, "真的內容要讀得乾淨");
            List<YarnNode> nodes = EventNodes();
            foreach ((string memory, string file, string title) in EventMemories)
            {
                Assert.IsNotNull(catalog.Memory(memory), $"回憶 {memory} 要在 memories.json 裡");
                YarnNode node = nodes.SingleOrDefault(n => n.File == file && n.Title == title);
                Assert.IsNotNull(node, $"找不到 {file} 的 {title}");
                Assert.IsTrue(node.Lines.Any(l => l.Text == $"<<memory \"{memory}\">>"), $"{node} 要在那件事發生的時候留下回憶 {memory}");
            }
            // 告白：只在她答應的那一條路上；一日店長：只在她真的喝了（至少一杯）的那一條路上
            YarnNode confess = nodes.Single(n => n.Title == "E9_Confess");
            int accepted = confess.Lines.FindIndex(l => l.Text.Contains("consent() == \"accepted\""));
            int notYet = confess.Lines.FindIndex(l => l.Text.StartsWith("<<elseif consent()", StringComparison.Ordinal));
            int memoryAt = confess.Lines.FindIndex(l => l.Text == "<<memory \"confession\">>");
            Assert.That(memoryAt, Is.GreaterThan(accepted).And.LessThan(notYet), "告白的回憶只在她答應的那一條路上");
            YarnNode end = nodes.Single(n => n.Title == "E14_End");
            int cupsElse = end.Lines.FindIndex(l => l.Text == "<<else>>");
            Assert.Greater(end.Lines.FindIndex(l => l.Text == "<<memory \"bar_shift\">>"), cupsElse, "一杯都沒做（按鈴收工）不留一日店長的回憶");
            YarnNode exchanged = nodes.Single(n => n.Title == "E8_SheOffers");
            Assert.IsFalse(exchanged.Lines.Any(l => l.Text.Contains("<<memory")), "她提出、你婉拒的那一條路不留交換聯絡方式的回憶");

            foreach ((string memory, string prefix) in PendingMemories)
            {
                Assert.IsNotNull(catalog.Memory(memory), $"回憶 {memory} 要在 memories.json 裡");
                string[] files = Directory.GetFiles(Folder, prefix + "*.yarn");
                foreach (string file in files)
                    StringAssert.Contains($"<<memory \"{memory}\">>", File.ReadAllText(file), $"{Path.GetFileName(file)} 寫好了：那件事發生的時候要留下回憶 {memory}");
            }
        }

        [Test]
        public void LearnUseMemory_OnlyUseIdsThatAreInTheData()
        {
            StoryCatalog catalog = StoryRealContentBotTests.RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message);
            var titles = new HashSet<string>(Directory.GetFiles(Folder, "*.yarn", SearchOption.AllDirectories).SelectMany(Nodes).Select(n => n.Title));
            int checkedIds = 0;
            foreach (YarnNode node in Scope())
            {
                foreach (YarnLine line in node.Lines)
                {
                    foreach (string id in Ids(line.Text, @"<<\s*(?:learn|use)\s+""([^""]+)""").Concat(Ids(line.Text, @"knows\(""([^""]+)""\)")))
                    {
                        Assert.IsNotNull(catalog.Fact(id), $"{node}（第 {line.Number} 行）：她的事「{id}」不在 facts.json");
                        checkedIds++;
                    }
                    foreach (string id in Ids(line.Text, @"<<\s*memory\s+""([^""]+)""").Concat(Ids(line.Text, @"has_memory\(""([^""]+)""\)")))
                    {
                        Assert.IsNotNull(catalog.Memory(id), $"{node}（第 {line.Number} 行）：回憶「{id}」不在 memories.json");
                        checkedIds++;
                    }
                    foreach (string title in Ids(line.Text, @"visited_count\(""([^""]+)""\)"))
                        Assert.IsTrue(titles.Contains(title), $"{node}（第 {line.Number} 行）：visited_count 的節點 {title} 不存在");
                }
            }
            Assert.Greater(checkedIds, 50, "應該檢查到很多個 id（解析可能錯了）");
        }

        // ---- 「記得」的選項 ----

        [Test]
        public void RememberOptions_EveryDateSection_AndTheFarewellVisitAndBarShift_HaveOne_EachUseIsBehindKnows()
        {
            List<YarnNode> events = EventNodes();
            foreach (string date in new[] { "E12", "E15", "E16", "E17", "E18" })
                foreach (string part in new[] { "First", "Second", "Third", "Usual" })
                {
                    YarnNode node = events.SingleOrDefault(n => n.Title == $"{date}_{part}");
                    Assert.IsNotNull(node, $"找不到 {date}_{part}");
                    Assert.IsTrue(node.Lines.Any(l => l.Text.StartsWith("<<use ", StringComparison.Ordinal)), $"{node}：這一段至少要有一個「記得」的選項");
                }
            foreach (string file in new[] { "E9_Farewell.yarn", "E13_Visit.yarn", "E14_BarShift.yarn" })
                Assert.IsTrue(events.Where(n => n.File == file).SelectMany(n => n.Lines).Any(l => l.Text.StartsWith("<<use ", StringComparison.Ordinal)),
                    $"{file}：至少要有一個「記得」的選項");

            int uses = 0;
            foreach (YarnNode node in Scope())
            {
                for (int i = 0; i < node.Lines.Count; i++)
                {
                    Match use = Regex.Match(node.Lines[i].Text, @"^<<\s*use\s+""([^""]+)""\s*>>$");
                    if (!use.Success) continue;
                    uses++;
                    string fact = use.Groups[1].Value;
                    YarnLine option = EnclosingOption(node, i);
                    Assert.IsNotNull(option, $"{node}（第 {node.Lines[i].Number} 行）：<<use \"{fact}\">> 要放在「記得」的選項裡");
                    StringAssert.Contains($"knows(\"{fact}\")", Condition(option),
                        $"{node}（第 {option.Number} 行）：用上 {fact} 的選項，只有知道那件事才出現（knows 的條件）：{option.Text}");
                }
            }
            Assert.Greater(uses, 30, "應該找到很多個「記得」的選項（解析可能錯了）");
        }

        /// <summary>「流程」那一邊接手的三個選單（只改文字、不增減選項）：選去處、道別。</summary>
        static readonly HashSet<string> FlowOwnedMenus = new HashSet<string> { "E11_Going", "E9_Dating", "E9_LoversChoice" };

        [Test]
        public void EveryMenu_HasAtLeastTwoOptionsWithoutConditions()
        {
            int menus = 0;
            foreach (YarnNode node in Scope())
            {
                foreach (List<YarnLine> menu in Menus(node))
                {
                    menus++;
                    int free = menu.Count(o => Condition(o).Length == 0);
                    Assert.Greater(free, 0, $"{node}（第 {menu[0].Number} 行）：選單裡每個選項都有條件（條件都不成立時整組會被跳過）");
                    if (FlowOwnedMenus.Contains(node.Title)) continue;
                    Assert.GreaterOrEqual(free, 2, $"{node}（第 {menu[0].Number} 行）：沒有條件的選項至少兩個：" + string.Join("／", menu.Select(o => o.Text)));
                }
            }
            Assert.Greater(menus, 80, "應該找到很多個選單（解析可能錯了）");
        }

        // ---- 已知的矛盾 ----

        [Test]
        public void KnownContradictions_DoNotComeBack()
        {
            foreach (string file in Directory.GetFiles(Folder, "*.yarn", SearchOption.AllDirectories))
                foreach (YarnNode node in Nodes(file))
                    foreach (YarnLine line in node.Lines)
                        foreach (string word in new[] { "乾杯", "下一站下車", "下一站就到", "年底了嘛" })
                            Assert.IsFalse(line.Text.Contains(word), $"{node}（第 {line.Number} 行）：「{word}」——沒有酒；她一定在住家站下車；故事從初秋走到年底：{line.Text}");

            var aquarium = Nodes(Folder + "E16_AquariumDate.yarn")
                .Concat(Nodes(Folder + "Story/Activities.yarn").Where(n => n.Title.StartsWith("Act_aquarium_", StringComparison.Ordinal))).ToList();
            Assert.Greater(aquarium.Count, 5);
            foreach (YarnNode node in aquarium)
                foreach (YarnLine line in node.Lines)
                    foreach (string word in new[] { "椅背", "往後靠" })
                        Assert.IsFalse(line.Text.Contains(word), $"{node}（第 {line.Number} 行）：水族館的長凳沒有椅背：{line.Text}");

            foreach (YarnNode node in Scope().Where(n => n.File.StartsWith("E", StringComparison.Ordinal) || n.Title == "TrainChat_Start"))
                foreach (YarnLine line in node.Lines)
                {
                    Assert.IsFalse(line.Text.Contains("妳"), $"{node}（第 {line.Number} 行）：稱呼對方一律寫「你」");
                    Match speaker = Regex.Match(line.Text, @"^([^\s<>（(\-][^:：]*?):\s");
                    if (speaker.Success) CollectionAssert.Contains(new[] { "她", "你" }, speaker.Groups[1].Value, $"{node}（第 {line.Number} 行）：說話的人只能是她或你");
                }
        }

        // ---- relate 的數字 ----

        /// <summary>開工前（第八批 W3-B 改寫之前）每個檔、每條 relate 的節點和三個數字（熟悉度 好感 信任），照檔案裡的順序。</summary>
        static readonly Dictionary<string, string[]> RelatesBefore = new Dictionary<string, string[]>
        {
            { "E1_DroppedBadge.yarn", new[] { "E1_Returned:3 2 0" } },
            { "E2_GiveUpSeat.yarn", new[] { "E2_OfferSeat:2 3 0" } },
            { "E4_OvertimeMeet.yarn", new[] { "E4_Stranger:2 1 0", "E4_Stranger:1 0 0", "E4_Acquaintance:1 0 0", "E4_FirstTalk:3 2 0", "E4_Chat:2 1 0", "E4_Close:2 1 0" } },
            { "E8_ExchangeContacts.yarn", new[] { "E8_Exchanged:2 2 0", "E8_SmallTalk:1 1 0" } },
            { "E9_Farewell.yarn", new[] { "E9_Start:0 1 0", "E9_Confess:2 5 3" } },
            { "E10_PlatformMeet.yarn", new[] { "E10_Stranger:2 1 0", "E10_Acquaintance:1 0 0", "E10_FirstTalk:3 2 0", "E10_Chat:2 1 0", "E10_Close:2 1 0" } },
            { "E11_AfterWorkInvite.yarn", new[] { "E11_Going:1 1 0", "E11_SmallTalk:1 1 0" } },
            { "E12_CafeDate.yarn", new[] { "E12_First:2 0 3", "E12_Second:2 0 3", "E12_Third:2 0 3", "E12_Usual:2 0 3" } },
            { "E13_Visit.yarn", new[] { "E13_Start:2 3 2", "E13_Again:2 3 2" } },
            { "E14_BarShift.yarn", new[] { "E14_End:1 2 1" } },
            { "E15_ParkDate.yarn", new[] { "E15_First:2 0 3", "E15_Second:2 0 3", "E15_Third:2 0 3", "E15_Usual:2 0 3" } },
            { "E16_AquariumDate.yarn", new[] { "E16_First:2 0 3", "E16_Second:2 0 3", "E16_Third:2 0 3", "E16_Usual:2 0 3" } },
            { "E17_RestaurantDate.yarn", new[] { "E17_First:2 0 3", "E17_Second:2 0 3", "E17_Third:2 0 3", "E17_Usual:2 0 3" } },
            { "E18_CinemaDate.yarn", new[] { "E18_First:2 0 3", "E18_Second:2 0 3", "E18_Third:2 0 3", "E18_Usual:2 0 3" } },
        };

        [Test]
        public void RelateNumbers_AreTheSameAsBeforeTheRewrite()
        {
            foreach (string file in RelatesBefore.Keys)
            {
                Assert.IsTrue(File.Exists(Folder + file), $"找不到 {file}");
                string[] relates = Nodes(Folder + file)
                    .SelectMany(n => n.Lines.Select(l => (n.Title, Match: Regex.Match(l.Text, @"^<<\s*relate\s+(-?\d+)\s+(-?\d+)\s+(-?\d+)"))))
                    .Where(x => x.Match.Success)
                    .Select(x => $"{x.Title}:{x.Match.Groups[1].Value} {x.Match.Groups[2].Value} {x.Match.Groups[3].Value}")
                    .ToArray();
                CollectionAssert.AreEqual(RelatesBefore[file], relates, $"{file}：relate 的數字和位置要和改寫之前一樣（RouteSim 照這些數字寫）");
            }
            Assert.AreEqual($"E12_First:{RouteSim.DateRelate.f} {RouteSim.DateRelate.a} {RouteSim.DateRelate.t}", RelatesBefore["E12_CafeDate.yarn"][0], "和機器人玩家的模擬是同一組數字");
            Assert.AreEqual($"E13_Start:{RouteSim.VisitRelate.f} {RouteSim.VisitRelate.a} {RouteSim.VisitRelate.t}", RelatesBefore["E13_Visit.yarn"][0]);
            Assert.AreEqual($"E14_End:{RouteSim.BarShiftRelate.f} {RouteSim.BarShiftRelate.a} {RouteSim.BarShiftRelate.t}", RelatesBefore["E14_BarShift.yarn"][0]);
        }

        // ==== 第八批 W4-E（lines2）：約她、送禮、星期六、五個新去處的活動、拍照 ====

        /// <summary>五個新去處、每個三件事（STORY-DATA.md 第 9 節）。</summary>
        static readonly (string venue, string[] ids)[] NewVenues =
        {
            ("department_store", new[] { "gift_corner", "book_corner", "sweets_counter" }),
            ("arcade", new[] { "crane_game", "rhythm_game", "photo_booth" }),
            ("beach", new[] { "boardwalk", "sunset", "shells" }),
            ("hill_trail", new[] { "trail", "lookout", "pavilion" }),
            ("amusement_park", new[] { "ferris_wheel", "shooting_stall", "crepe_stand" }),
        };

        /// <summary>
        /// 新去處的 15 個活動節點：一次約會可以做兩件事、順序由玩家決定，所以每個節點的開場都問過同一個去處的另外兩件事（did()）；
        /// 每組選項至少兩個沒有條件的；一個節點最多一個「記得」的選項（第一輪自己檢討：「你記得」太密），而且一定有一個；
        /// 每個 <c>&lt;&lt;use "x"&gt;&gt;</c> 所在的選項都有 <c>knows("x")</c>。
        /// </summary>
        [Test]
        public void NewVenueActivities_OpenWithDid_OneRememberPerNode_TwoFreeOptionsInEveryMenu()
        {
            Dictionary<string, YarnNode> acts = Nodes(Folder + "Story/Activities.yarn").ToDictionary(n => n.Title);
            int menus = 0;
            foreach ((string venue, string[] ids) in NewVenues)
                foreach (string id in ids)
                {
                    string title = $"Act_{venue}_{id}";
                    Assert.IsTrue(acts.TryGetValue(title, out YarnNode node), $"找不到 {title}");
                    int nodeMenus = 0;
                    foreach (List<YarnLine> menu in Menus(node))
                    {
                        menus++;
                        nodeMenus++;
                        Assert.GreaterOrEqual(menu.Count(o => Condition(o).Length == 0), 2,
                            $"{node}（第 {menu[0].Number} 行）：沒有條件的選項至少兩個：" + string.Join("／", menu.Select(o => o.Text)));
                    }
                    Assert.Greater(nodeMenus, 0, $"{node}：至少一個選單（「記得」的選項在選單裡）");
                    var uses = node.Lines.Select((line, index) => (line, index)).Where(x => Regex.IsMatch(x.line.Text, @"^<<\s*use\s+""")).ToList();
                    Assert.LessOrEqual(uses.Count, 1, $"{node}：一個節點最多一個「記得」的選項（現在有 {uses.Count} 個）");
                    Assert.AreEqual(1, uses.Count, $"{node}：要有一個「記得」的選項");
                    foreach ((YarnLine line, int index) in uses)
                    {
                        string fact = Regex.Match(line.Text, @"""([^""]+)""").Groups[1].Value;
                        YarnLine option = EnclosingOption(node, index);
                        Assert.IsNotNull(option, $"{node}（第 {line.Number} 行）：<<use>> 要放在「記得」的選項裡");
                        StringAssert.Contains($"knows(\"{fact}\")", Condition(option), $"{node}（第 {option.Number} 行）：用上 {fact} 的選項只有知道那件事才出現");
                    }
                    string text = string.Join("\n", node.Lines.Select(l => l.Text));
                    foreach (string other in ids.Where(o => o != id))
                        StringAssert.Contains($"did(\"{other}\")", text, $"{node}：開場要問過另一件事（{other}）做過了沒——第二件事接著第一件事，不是重新到一次");
                }
            Assert.GreaterOrEqual(menus, 25, "15 個節點，大部分有兩個選單（2026-12-10 是 27 個；少很多的話是解析錯了）");
        }

        /// <summary>
        /// 開工前（第八批 W4-E 改寫之前）Flow.yarn、Photo.yarn 每個節點的指令，照順序（不算 if／elseif／else／endif、face、set、declare）。
        /// 流程的程式照這些指令走：這一輪只能加台詞、加分路，不能動指令。daily 那位幫手只會在現有的 .yarn 加單獨一行 detour 到自己的 Daily_ 節點，那些不算。
        /// </summary>
        static readonly Dictionary<string, Dictionary<string, string[]>> CommandsBefore = new Dictionary<string, Dictionary<string, string[]>>
        {
            {
                "Flow/Flow.yarn", new Dictionary<string, string[]>
                {
                    { "Flow_TrainChatAsk", new[] { "detour Flow_TrainChatAskMenu" } },
                    { "Flow_TrainChatAskMenu", new[] { "ask \"first_date\"", "ask \"go_out\"", "detour E11_Going", "detour E11_Refused", "detour Flow_TrainChatAskMenu",
                        "ask \"saturday_date\"", "detour Flow_SaturdayAccepted", "detour Flow_SaturdayRefused", "detour Flow_TrainChatAskMenu" } },
                    { "Flow_Going", new[] { "pick_venue", "detour Flow_GoingReply" } },
                    { "Flow_GoingReply", new string[0] },
                    { "Flow_SaturdayAccepted", new[] { "plan_saturday", "detour Flow_SaturdayVenueReply" } },
                    { "Flow_SaturdayVenueReply", new string[0] },
                    { "Flow_SaturdayRefused", new[] { "respect_refusal", "respect_refusal" } },
                    { "Flow_SaturdayArrive", new string[0] },
                    { "Flow_ActivityTopic", new[] { "topics_open", "detour {callback_node()}", "detour TopicRound" } },
                    { "Flow_GiftOffer", new[] { "give_gift", "detour {gift_reaction()}" } },
                    { "Flow_Gift_Wish", new string[0] },
                    { "Flow_Gift_Great", new string[0] },
                    { "Flow_Gift_Accepted", new string[0] },
                    { "Flow_Gift_Meh", new string[0] },
                    { "Flow_Gift_Cooldown", new string[0] },
                    { "Flow_Gift_Declined", new string[0] },
                    { "Flow_PhoneSaturday", new[] { "ask \"saturday_date\"", "plan_saturday", "respect_refusal", "respect_refusal" } },
                    { "Flow_CranePrize", new[] { "obtain \"grumpy_cat_plush\"", "obtain \"shark_plush\"", "obtain \"jelly_charm\"" } },
                }
            },
            {
                "Photo/Photo.yarn", new Dictionary<string, string[]>
                {
                    { "Photo_Ask", new[] { "ask \"take_photo\"", "jump Photo_Yes", "jump Photo_Refused" } },
                    { "Photo_Yes", new string[0] },
                    { "Photo_Refused", new[] { "respect_refusal", "respect_refusal" } },
                    { "Photo_Offer", new[] { "offer \"take_photo\" \"好啊，我幫你拍。\" \"今天先不用了。\"" } },
                }
            },
        };

        static readonly HashSet<string> NotCommands = new HashSet<string> { "if", "elseif", "else", "endif", "face", "set", "declare" };

        [Test]
        public void FlowAndPhoto_CommandsInEveryNode_AreTheSameAsBeforeTheRewrite_AndThereIsNoRelate()
        {
            foreach (KeyValuePair<string, Dictionary<string, string[]>> file in CommandsBefore)
            {
                List<YarnNode> nodes = Nodes(Folder + file.Key);
                CollectionAssert.AreEqual(file.Value.Keys.ToList(), nodes.Select(n => n.Title).ToList(), $"{file.Key}：節點的名字和順序和開工前一樣");
                foreach (YarnNode node in nodes)
                {
                    var commands = new List<string>();
                    foreach (YarnLine line in node.Lines)
                        foreach (Match m in Regex.Matches(line.Text, @"<<\s*(\w+)\s*(.*?)\s*>>"))
                        {
                            string name = m.Groups[1].Value, rest = m.Groups[2].Value;
                            if (NotCommands.Contains(name)) continue;
                            if (name == "detour" && rest.StartsWith("Daily_", StringComparison.Ordinal)) continue;
                            Assert.AreNotEqual("relate", name, $"{node}（第 {line.Number} 行）：這裡不加分（開工前沒有 relate）");
                            commands.Add((name + " " + rest).Trim());
                        }
                    CollectionAssert.AreEqual(file.Value[node.Title], commands, $"{node}：指令、參數、順序都要和開工前一樣：{string.Join("；", commands)}");
                }
            }
        }

        // ---- 已知的錯：星期六（明天是星期日）、星期五（明天是星期六）----

        static readonly Regex SaturdayHeader = new Regex(@"^<<(?:else)?if\s+is_saturday\(\)\s*>>$");
        static readonly Regex FridayHeader = new Regex(@"^<<(?:else)?if\s+weekday\(\)\s*==\s*5\s*>>$");

        /// <summary>
        /// 第 index 行外面的每一層分路：（這一條分路的開頭那一行，同一個 if 鏈裡在它前面的分路的開頭）。選項也算一層（前面沒有分路）。
        /// 只認得這個專案的寫法（縮排、if／elseif／else／endif）。
        /// </summary>
        static List<(string own, List<string> before)> EnclosingBranches(YarnNode node, int index)
        {
            var result = new List<(string, List<string>)>();
            int indent = node.Lines[index].Indent;
            for (int k = index - 1; k >= 0; k--)
            {
                YarnLine line = node.Lines[k];
                if (line.Indent >= indent) continue;
                string t = line.Text;
                if (t.StartsWith("<<if ", StringComparison.Ordinal) || t.StartsWith("<<elseif", StringComparison.Ordinal) || t.StartsWith("<<else>>", StringComparison.Ordinal))
                {
                    var before = new List<string>();
                    int j = k;
                    if (!t.StartsWith("<<if ", StringComparison.Ordinal))
                    {
                        for (j = k - 1; j >= 0; j--)
                        {
                            YarnLine other = node.Lines[j];
                            if (other.Indent != line.Indent) continue;
                            if (!other.Text.StartsWith("<<elseif", StringComparison.Ordinal) && !other.Text.StartsWith("<<if ", StringComparison.Ordinal)) continue;
                            before.Add(other.Text);
                            if (other.Text.StartsWith("<<if ", StringComparison.Ordinal)) break;
                        }
                    }
                    result.Add((t, before));
                    indent = line.Indent;
                    k = j;
                }
                else if (line.IsOption)
                {
                    result.Add((t, new List<string>()));
                    indent = line.Indent;
                }
            }
            return result;
        }

        /// <summary>第 index 行所在的分路排除了星期六嗎（某一層是 not is_saturday()，或同一個 if 鏈前面有一條剛好是 is_saturday() 的分路）；星期五同理（weekday() == 5）。</summary>
        static (bool saturday, bool friday) Excludes(YarnNode node, int index)
        {
            bool saturday = false, friday = false;
            foreach ((string own, List<string> before) in EnclosingBranches(node, index))
            {
                if (own.Contains("not is_saturday()") || before.Any(h => SaturdayHeader.IsMatch(h))) saturday = true;
                if (Regex.IsMatch(own, @"weekday\(\)\s*!=\s*5") || before.Any(h => FridayHeader.IsMatch(h))) friday = true;
            }
            return (saturday, friday);
        }

        /// <summary>只在平日說得通的話（星期六白天的約會、星期五的道別都會走到同一段對話）；後面的 true 是星期五也不能說。</summary>
        static readonly (string phrase, bool friday)[] WeekdayOnlyPhrases =
        {
            ("明天車上見", true), ("晚上的水族館", false), ("明天也要上班", true), ("明天還要上班", true),
        };

        [Test]
        public void KnownErrors_DoNotComeBack_NoWeekdayLinesOnSaturdayPaths_AndNoStageDirections()
        {
            int guarded = 0;
            foreach (string file in Directory.GetFiles(Folder, "*.yarn", SearchOption.AllDirectories))
                foreach (YarnNode node in Nodes(file))
                    for (int i = 0; i < node.Lines.Count; i++)
                    {
                        string text = node.Lines[i].Text;
                        Assert.IsFalse(text.Contains("再繼續。）"), $"{node}（第 {node.Lines[i].Number} 行）：像操作說明的旁白，改成戲裡的話：{text}");
                        foreach ((string phrase, bool friday) in WeekdayOnlyPhrases)
                        {
                            if (!text.Contains(phrase)) continue;
                            (bool saturday, bool notFriday) = Excludes(node, i);
                            Assert.IsTrue(saturday, $"{node}（第 {node.Lines[i].Number} 行）：「{phrase}」在星期六（is_saturday() 為真）的路上也會出現：{text}");
                            if (friday) Assert.IsTrue(notFriday, $"{node}（第 {node.Lines[i].Number} 行）：「{phrase}」在星期五的路上也會出現（明天是星期六）：{text}");
                            guarded++;
                        }
                    }
            Assert.Greater(guarded, 0, "平日才說的那幾句還在（都放在排除星期六的分路裡）：一處都沒找到，代表解析可能錯了");

            // 道別時你說的那一句，哪一天都對
            YarnNode dating = Nodes(Folder + "E9_Farewell.yarn").Single(n => n.Title == "E9_Dating");
            Assert.IsFalse(dating.Lines.Any(l => l.IsOption && l.Text.Contains("明天")), "E9_Dating 的道別選項不說「明天」（星期六、星期五的明天不上班）");
        }

        /// <summary>改壞會失敗：分路的解析抓得到「明天車上見」放在星期六也會走到的地方，也認得排除了星期六、星期五的寫法。</summary>
        [Test]
        public void WeekdayGuard_CatchesALineThatSaturdayCanReach()
        {
            string path = Path.Combine(Path.GetTempPath(), "【自動測試】lines2_" + Guid.NewGuid().ToString("N") + ".yarn");
            File.WriteAllText(path,
                "title: A\n---\n<<if is_saturday()>>\n    她: 星期一見。\n<<elseif weekday() == 5>>\n    她: 星期一見。\n<<else>>\n    她: 明天車上見。\n<<endif>>\n" +
                "-> 選項\n    <<if stage() == 5>>\n        她: 明天車上見。\n    <<endif>>\n<<if not is_saturday()>>\n    她: 晚上的水族館。\n<<endif>>\n===\n");
            try
            {
                YarnNode node = Nodes(path).Single();
                int guarded = node.Lines.FindIndex(l => l.Text == "她: 明天車上見。");
                int reachable = node.Lines.FindLastIndex(l => l.Text == "她: 明天車上見。");
                int aquarium = node.Lines.FindIndex(l => l.Text == "她: 晚上的水族館。");
                Assert.AreEqual((true, true), Excludes(node, guarded), "if 鏈前面有星期六、星期五的分路：排除了");
                Assert.AreEqual((false, false), Excludes(node, reachable), "選項裡面、只看階段的分路：星期六也會走到");
                Assert.AreEqual((true, false), Excludes(node, aquarium), "not is_saturday()：排除了星期六");
            }
            finally
            {
                File.Delete(path);
            }
        }

        /// <summary>
        /// 送禮的反應用 gift_name()（剛才拿給她的東西的名稱）分路：比對的名稱都要是 items.json 裡真的名稱（改了名稱這裡會抓到）；
        /// 她說過想要的那幾樣在 Wish 裡各有一段；不合她的（Meh）她不會表現得很開心。
        /// </summary>
        [Test]
        public void GiftReactions_BranchOnRealItemNames_EachWishItemHasItsOwnScene_AndMehIsNotHappy()
        {
            StoryCatalog catalog = StoryRealContentBotTests.RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message);
            var names = new HashSet<string>(catalog.Items.Select(i => i.Name));
            List<YarnNode> flow = Nodes(Folder + "Flow/Flow.yarn");
            var compared = flow.SelectMany(n => n.Lines).SelectMany(l => Ids(l.Text, @"gift_name\(\)\s*==\s*""([^""]+)""")).ToList();
            Assert.Greater(compared.Count, 10, "每樣東西有自己的話");
            foreach (string name in compared) CollectionAssert.Contains(names, name, $"Flow.yarn 比對的「{name}」不是 items.json 裡的名稱");
            YarnNode wish = flow.Single(n => n.Title == "Flow_Gift_Wish");
            List<ItemInfo> wished = catalog.Items.Where(i => !string.IsNullOrEmpty(i.WishFact)).ToList();
            Assert.GreaterOrEqual(wished.Count, 3);
            foreach (ItemInfo item in wished)
                Assert.IsTrue(wish.Lines.Any(l => l.Text.Contains($"gift_name() == \"{item.Name}\"")), $"她說過想要的「{item.Name}」在 Flow_Gift_Wish 裡要有自己的一段");
            YarnNode meh = flow.Single(n => n.Title == "Flow_Gift_Meh");
            Assert.IsFalse(meh.Lines.Any(l => l.Text.Contains("<<face Happy>>")), "不合她的禮物：她會客氣，但不會表現得很開心");
            YarnNode offer = flow.Single(n => n.Title == "Flow_GiftOffer");
            Assert.IsTrue(offer.Lines.Any(l => l.Text.Contains("{gift_name()}")), "拿出來的那一刻說得出是哪一樣東西");
        }

        /// <summary>改壞會失敗：解析的工具本身抓得到沒有 knows 的「記得」、只有一個沒有條件的選項、深一層的選單。</summary>
        [Test]
        public void Parser_CatchesTheMistakesItIsMeantFor()
        {
            string path = Path.Combine(Path.GetTempPath(), "【自動測試】lines_" + Guid.NewGuid().ToString("N") + ".yarn");
            File.WriteAllText(path,
                "title: A\n---\n// 註解\n-> 一 <<if knows(\"x\")>>\n    <<use \"x\">>\n-> 二\n    -> 二之一\n        <<use \"y\">>\n    -> 二之二\n-> 三 <<if can_ask(\"greet\")>>\n===\n");
            try
            {
                YarnNode node = Nodes(path).Single();
                Assert.AreEqual(7, node.Lines.Count, "註解不算");
                List<List<YarnLine>> menus = Menus(node);
                Assert.AreEqual(2, menus.Count, "外面一組、選項裡面一組");
                Assert.AreEqual(3, menus[0].Count);
                Assert.AreEqual(1, menus[0].Count(o => Condition(o).Length == 0), "沒有條件的只有一個");
                Assert.AreEqual(2, menus[1].Count(o => Condition(o).Length == 0));
                YarnLine first = EnclosingOption(node, node.Lines.FindIndex(l => l.Text == "<<use \"x\">>"));
                StringAssert.Contains("knows(\"x\")", Condition(first));
                YarnLine inner = EnclosingOption(node, node.Lines.FindIndex(l => l.Text == "<<use \"y\">>"));
                Assert.AreEqual("-> 二之一", inner.Text, "最裡面那個選項");
                Assert.AreEqual(string.Empty, Condition(inner), "沒有 knows 的「記得」會被抓到");
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
