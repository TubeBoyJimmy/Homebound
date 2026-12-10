using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using Homebound.Core;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Content;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 【自動測試】第八批 thread（把現有的東西串成「章」）：章的資料、下一步的提示、走過的路、Chapters.yarn 的台詞。
    /// <list type="bullet">
    /// <item>每一個關係階段都對得到一章，通往下一章的請求就是那個階段的里程碑。</item>
    /// <item>每一種「缺什麼」、每一級「還差多遠」都有提示；提示裡沒有阿拉伯數字和「好感」「信任」「熟悉度」，也不寫成她的條件（R4）。</item>
    /// <item>下一步照 StoryState.MissingFor／MissingOnlyUnforgettable 走（真的資料、真的規則）。</item>
    /// <item>Chapters.yarn：一章一個節點，只有旁白和你心裡的話（沒有詢問、不加數值），照 StoryLinesTests 的標準。</item>
    /// </list>
    /// </summary>
    public class StoryChaptersTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string ChaptersYarn = "Assets/Homebound/Dialogue/Story/Chapters.yarn";
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";

        /// <summary>畫面上不出現的詞（數值的名字、遊戲術語）。</summary>
        static readonly string[] ValueWords = { "好感", "信任", "熟悉度", "攻略", "數值", "點數", "分數" };
        /// <summary>R4：提示寫成你自己的心情，不寫成她的條件、不寫成「做滿就會答應」。</summary>
        static readonly string[] HerConditions = { "就會答應", "一定會答應", "她就會", "她要你", "她需要你", "條件", "門檻", "解鎖" };
        /// <summary>過場的台詞不寫接觸、不寫「四下無人」、沒有酒。</summary>
        static readonly string[] NotInChapterLines = { "四下無人", "沒有人看", "沒人看", "牽", "抱", "吻", "摸", "碰", "靠在", "酒", "乾杯" };

        static readonly string[] Requests = { "greet", "talk", "exchange_contacts", "first_date", "confess", string.Empty };

        static void CheckShownText(string text, string where)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(text), where + "：不能是空的");
            Assert.IsFalse(Regex.IsMatch(text, "[0-9０-９]"), $"{where}：全部用字，不用數字：{text}");
            foreach (string word in ValueWords) Assert.IsFalse(text.Contains(word), $"{where}：不出現「{word}」：{text}");
            Assert.IsFalse(text.Contains("妳"), $"{where}：稱呼一律寫「你」：{text}");
        }

        // ---- 章 ----

        [Test]
        public void EveryStage_HasItsOwnChapter_InOrder_AndTheRequestToTheNextIsThatStagesMilestone()
        {
            var stages = (RelationshipStage[])Enum.GetValues(typeof(RelationshipStage));
            Assert.AreEqual(stages.Length, StoryChapters.All.Count, "一個階段一章");
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library);
            List<ConsentRequestDefinition> consents = library.ConsentDefinitions();
            foreach (RelationshipStage stage in stages)
            {
                ChapterInfo c = StoryChapters.For(stage);
                Assert.AreEqual(stage, c.Stage);
                Assert.AreSame(c, StoryChapters.All[(int)stage], "照順序");
                Assert.AreEqual(CommuteLoop.StageName(stage), c.StageName, "階段的名字和總結、機器人的報表一樣");
                Assert.AreEqual("Chapter_" + (int)stage, c.Node);
                Assert.AreEqual(Requests[(int)stage], c.NextRequest, $"{c.Number}：通往下一章的請求");
                foreach (string text in new[] { c.Number, c.Title, c.Subtitle, c.Now }) CheckShownText(text, c.Number);
                Assert.AreEqual(stage == RelationshipStage.Recognized, c.MilestoneLine.Length == 0, $"{c.Number}：走過的路上跨進這一章的那一句（序章沒有）");
                if (c.NextRequest.Length == 0) continue;
                ConsentRequestDefinition request = consents.FirstOrDefault(r => r.id == c.NextRequest);
                Assert.IsNotNull(request, $"內容清單裡要有同意請求 {c.NextRequest}");
                Assert.IsTrue(request.isMilestone, $"{c.NextRequest} 是里程碑");
                Assert.AreEqual(stage + 1, request.milestoneStage, $"{c.NextRequest} 通往下一個階段");
            }
            Assert.AreEqual(StoryChapters.All.Count, StoryChapters.All.Select(c => c.Number).Distinct().Count(), "第幾章不重複");
            Assert.AreEqual(StoryChapters.All.Count, StoryChapters.All.Select(c => c.Title).Distinct().Count(), "章的名字不重複");
            Assert.AreEqual("序章", StoryChapters.For(RelationshipStage.Recognized).Number);
            Assert.AreEqual("第三章　一則訊息", StoryChapters.For(RelationshipStage.Friends).Heading);
        }

        [Test]
        public void Flags_SeenAndTheDayItStarted_AreReadBack()
        {
            Assert.AreEqual("chapter_3_seen", StoryChapters.SeenFlag(3));
            Assert.AreEqual("chapter_2_day_17", StoryChapters.DayFlag(2, 17));
            var flags = new List<string> { "contacts_exchanged", StoryChapters.DayFlag(2, 17), StoryChapters.SeenFlag(2), StoryChapters.DayFlag(1, 3) };
            Assert.AreEqual(17, StoryChapters.ReachedDay(flags, 2));
            Assert.AreEqual(3, StoryChapters.ReachedDay(flags, 1));
            Assert.AreEqual(-1, StoryChapters.ReachedDay(flags, 4), "沒有記到是 -1");
            Assert.AreEqual(-1, StoryChapters.ReachedDay(new List<string> { "chapter_2_day_" }, 2), "壞掉的旗標當成沒有");
            Assert.AreEqual(-1, StoryChapters.ReachedDay(null, 2));
        }

        // ---- 提示 ----

        [Test]
        public void EveryKindOfNeed_HasOneToThreeLines_AtEveryLevel_NoDigits_NoValueWords_NotHerConditions()
        {
            int lines = 0;
            var needs = (ChapterNeed[])Enum.GetValues(typeof(ChapterNeed));
            foreach (ChapterNeed need in needs)
                foreach (ChapterProgress progress in Enum.GetValues(typeof(ChapterProgress)))
                    foreach (string request in Requests)
                        for (int day = 0; day < 4; day++)
                            foreach (int unforgettable in new[] { 0, 1, 2 })
                                foreach (int places in new[] { 0, 1, 6 })
                                    foreach (bool storyLayer in new[] { true, false })
                                    {
                                        string where = $"{need}／{progress}／{request}";
                                        IReadOnlyList<string> hint = StoryChapters.LinesFor(new ChapterStep(need, progress, request), day, unforgettable, places, storyLayer);
                                        Assert.That(hint.Count, Is.InRange(1, 3), where + "：下一步是一到三行");
                                        foreach (string line in hint)
                                        {
                                            CheckShownText(line, where);
                                            foreach (string phrase in HerConditions)
                                                Assert.IsFalse(line.Contains(phrase), $"{where}（R4）：寫成你自己的心情，不寫成她的條件：{line}");
                                            lines++;
                                        }
                                    }
            Assert.Greater(lines, 5000, "每一種都檢查到了");
            // 每一種缺的東西，主要的那一句都不一樣（不是同一句換個名字）
            var main = needs.Select(n => StoryChapters.LinesFor(new ChapterStep(n, ChapterProgress.Far, "confess"), 0, 0, 3, true)[0]).ToList();
            Assert.AreEqual(main.Count, main.Distinct().Count(), "每一種缺的東西有自己的一句：" + string.Join("／", main));
        }

        [Test]
        public void WhenYouCanAsk_TheLineStillSaysItIsHerChoice_R4()
        {
            foreach (string request in new[] { "exchange_contacts", "first_date", "confess" })
            {
                string line = StoryChapters.LinesFor(new ChapterStep(ChapterNeed.Ready, ChapterProgress.Near, request), 0, 0, 0, true)[0];
                Assert.IsTrue(new[] { "也沒關係", "就改天", "她的決定" }.Any(line.Contains), $"{request}：開得了口的那一句要說她可以說不：{line}");
            }
        }

        [Test]
        public void Progress_IsWordsFromARatio()
        {
            Assert.AreEqual(ChapterProgress.Far, StoryChapters.ProgressOf(3, 14));
            Assert.AreEqual(ChapterProgress.Halfway, StoryChapters.ProgressOf(7, 14));
            Assert.AreEqual(ChapterProgress.Near, StoryChapters.ProgressOf(12, 14));
            Assert.AreEqual(ChapterProgress.Near, StoryChapters.ProgressOf(0, 0), "沒有要求時算快了");
            Assert.AreEqual(ChapterProgress.Far, StoryChapters.ProgressOf(-2, 14));
        }

        /// <summary>真的資料、遊戲預設的規則：關係推到 stage。</summary>
        static GameState RealState(RelationshipStage stage, out StoryCatalog catalog)
        {
            catalog = StoryRealContentBotTests.RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message, "真的內容要讀得乾淨");
            var state = new GameState(7, Array.Empty<EventDefinition>(), StoryTestUtil.Requests(), null, catalog, new StoryRules());
            TestUtil.AdvanceTo(state, Heroine, stage);
            return state;
        }

        static void Learn(GameState state, IEnumerable<FactInfo> facts)
        {
            foreach (FactInfo f in facts) Assert.AreEqual(LearnOutcome.Learned, state.Story.Learn(f.Id, 1, LearnWays.Event).Outcome, f.Id);
        }

        [Test]
        public void NextStep_GreetTalk_ThenFollowsMissingFor_ExchangeContactsAndFirstDate()
        {
            GameState state = RealState(RelationshipStage.Recognized, out StoryCatalog catalog);
            Assert.AreEqual(ChapterNeed.Greet, StoryChapters.NextStep(state).Need, "認得臉：打招呼");
            TestUtil.AdvanceTo(state, Heroine, RelationshipStage.Acquaintance);
            Assert.AreEqual(ChapterNeed.Talk, StoryChapters.NextStep(state).Need, "點頭之交：找她聊聊");

            TestUtil.AdvanceTo(state, Heroine, RelationshipStage.Chatting);
            int need = state.Story.Rules.Requirement("exchange_contacts").facts;
            List<FactInfo> easy = catalog.Facts.Where(f => f.MinStage <= RelationshipStage.Chatting && !f.IsDeep).ToList();
            Assert.GreaterOrEqual(easy.Count, need, "聊得來的時候知道得到的事要夠");
            ChapterStep step = StoryChapters.NextStep(state);
            Assert.AreEqual((ChapterNeed.Facts, ChapterProgress.Far, "exchange_contacts"), (step.Need, step.Progress, step.RequestId));
            Learn(state, easy.Take(need / 2));
            Assert.AreEqual(ChapterProgress.Halfway, StoryChapters.NextStep(state).Progress, "一半");
            Learn(state, easy.Skip(need / 2).Take(need - need / 2 - 1));
            Assert.AreEqual(ChapterProgress.Near, StoryChapters.NextStep(state).Progress, "快了");
            Learn(state, easy.Skip(need - 1).Take(1));
            Assert.AreEqual(string.Empty, state.Story.MissingFor("exchange_contacts"));
            Assert.AreEqual(ChapterNeed.Ready, StoryChapters.NextStep(state).Need, "條件到了：開得了口（答不答應照舊是她的事）");

            TestUtil.AdvanceTo(state, Heroine, RelationshipStage.Friends);
            step = StoryChapters.NextStep(state);
            Assert.AreEqual((ChapterNeed.Facts, "first_date"), (step.Need, step.RequestId), "朋友：第一次約會要先多知道她一點");
            StringAssert.Contains("約", StoryChapters.NextStepLines(state, 0)[0], "朋友的提示說的是約她");
        }

        [Test]
        public void NextStep_Confess_FactsDeepMemoriesUnforgettableAffectionTrust_ThenReady()
        {
            GameState state = RealState(RelationshipStage.Dating, out StoryCatalog catalog);
            MilestoneRequirement req = state.Story.Rules.Requirement("confess");
            Assert.AreEqual(ChapterNeed.Facts, StoryChapters.NextStep(state).Need);

            // 件數夠了、深的不夠 → 她心裡最深的那幾件
            List<FactInfo> shallow = catalog.Facts.Where(f => !f.IsDeep && f.MinStage <= RelationshipStage.Dating).ToList();
            List<FactInfo> deep = catalog.Facts.Where(f => f.IsDeep && f.MinStage <= RelationshipStage.Dating).ToList();
            Assert.GreaterOrEqual(deep.Count, req.deepFacts);
            int shallowToLearn = Math.Min(shallow.Count, req.facts - 1);
            Learn(state, shallow.Take(shallowToLearn));
            Learn(state, deep.Take(Math.Max(1, req.facts - shallowToLearn)).Take(req.deepFacts - 1));
            if (state.Story.KnownCount < req.facts) Learn(state, shallow.Skip(shallowToLearn).Take(req.facts - state.Story.KnownCount));
            Assume.That(state.Story.KnownCount, Is.GreaterThanOrEqualTo(req.facts), "真的資料在曖昧之前知道得到的事要夠");
            Assert.AreEqual(ChapterNeed.DeepFacts, StoryChapters.NextStep(state).Need, "件數夠了，缺的是深的");
            Learn(state, deep.Where(f => !state.Story.Knows(f.Id)).Take(req.deepFacts - state.Story.KnownDeepCount));

            // 回憶：筆數 → 難忘的那幾天
            Assert.AreEqual(StoryState.MissingMemories, state.Story.MissingFor("confess"));
            ChapterStep step = StoryChapters.NextStep(state);
            Assert.AreEqual((ChapterNeed.Memories, ChapterProgress.Far), (step.Need, step.Progress));
            List<MemoryInfo> plain = catalog.Memories.Where(m => m.Kind == MemoryKind.FirstVisit || m.Kind == MemoryKind.Event).ToList();
            foreach (MemoryInfo m in plain.Take(req.memories)) state.Story.AddMemory(m.Id, 2);
            step = StoryChapters.NextStep(state);
            Assert.AreEqual(ChapterNeed.Unforgettable, step.Need, "筆數夠了，缺的是難忘的那幾天（MissingOnlyUnforgettable）");
            StringAssert.Contains("還沒有一天", StoryChapters.LinesFor(step, 0, 0, 3, true)[0]);
            List<MemoryInfo> unforgettable = catalog.Memories.Where(m => m.Kind == MemoryKind.Unforgettable).ToList();
            state.Story.AddMemory(unforgettable[0].Id, 3);
            Assert.AreEqual(ChapterNeed.Unforgettable, StoryChapters.NextStep(state).Need);
            StringAssert.Contains("那一天", StoryChapters.NextStepLines(state, 0)[0], "已經有一天難忘的：想再給她一次那樣的日子");
            foreach (MemoryInfo m in unforgettable.Skip(1).Take(req.unforgettable - 1)) state.Story.AddMemory(m.Id, 4);

            // 好感 → 信任 → 開得了口
            Assert.AreEqual(ChapterNeed.Affection, StoryChapters.NextStep(state).Need);
            state.Relationships.Apply(Heroine, new RelationshipDelta(affection: req.affection), ChangeSource.Debug, "【自動測試】");
            Assert.AreEqual(ChapterNeed.Trust, StoryChapters.NextStep(state).Need);
            state.Relationships.Apply(Heroine, new RelationshipDelta(trust: req.trust), ChangeSource.Debug, "【自動測試】");
            Assert.AreEqual(string.Empty, state.Story.MissingFor("confess"));
            step = StoryChapters.NextStep(state);
            Assert.AreEqual((ChapterNeed.Ready, "confess"), (step.Need, step.RequestId));
            StringAssert.Contains("她的決定", StoryChapters.NextStepLines(state, 0)[0]);

            TestUtil.AdvanceTo(state, Heroine, RelationshipStage.Lovers);
            Assert.AreEqual(ChapterNeed.Together, StoryChapters.NextStep(state).Need, "戀人：沒有下一個請求");
            Assert.AreEqual(2, StoryChapters.NextStepLines(state, 0).Count, "還沒一起去過的地方有幾個（用字說）");
        }

        [Test]
        public void NextStep_WhenSheKeepsHerDistance_OrHasLeftTheLine()
        {
            GameState state = RealState(RelationshipStage.Chatting, out _);
            List<RelationshipState> states = state.Relationships.Capture();
            RelationshipState her = states.First(s => s.characterId == Heroine);
            her.strikes = 1;
            her.avoidDaysLeft = 2;
            state.Relationships.Restore(states);
            Assert.AreEqual(ChapterNeed.Distance, StoryChapters.NextStep(state).Need, "她在躲你：給她一點空間（不催你開口）");
            her.strikes = 3;
            state.Relationships.Restore(states);
            Assert.AreEqual(ChapterNeed.Gone, StoryChapters.NextStep(state).Need);
            GameState normal = RealState(RelationshipStage.Friends, out _);
            normal.Route.Restore(new RouteSaveData { ending = (int)Ending.Normal, endingDay = 81, endingStage = (int)RelationshipStage.Friends });
            Assert.AreEqual(ChapterNeed.Gone, StoryChapters.NextStep(normal).Need, "普通結局之後她調職了");
        }

        [Test]
        public void NoStoryData_TheOldRules_TheNextStepIsJustToAsk()
        {
            var state = new GameState(7, Array.Empty<EventDefinition>(), StoryTestUtil.Requests());
            TestUtil.AdvanceTo(state, Heroine, RelationshipStage.Chatting);
            Assert.AreEqual(ChapterNeed.Ready, StoryChapters.NextStep(state).Need, "沒有她的事的資料：里程碑沒有多出來的條件（第七批的規則）");
            Assert.AreEqual(1, StoryChapters.NextStepLines(state, 0).Count);
        }

        [Test]
        public void SummaryLine_IsTheChapterAndTheFirstLineOfTheNextStep()
        {
            GameState state = RealState(RelationshipStage.Chatting, out _);
            string line = StoryChapters.SummaryLine(state, 5);
            StringAssert.StartsWith("〈第二章　下次再聊〉　下一步：", line);
            Assert.AreEqual("〈第二章　下次再聊〉　下一步：" + StoryChapters.NextStepLines(state, 5)[0], line);
            Assert.IsFalse(Regex.IsMatch(line, "[0-9]"), "總結多的那一段沒有數字：" + line);
        }

        // ---- 走過的路 ----

        [Test]
        public void Timeline_UsesTheDayFlags_ThenTheMemories_ThenTheFirstDate_OrNoDay()
        {
            GameState state = RealState(RelationshipStage.Dating, out _);
            state.Relationships.SetFlag(Heroine, StoryChapters.DayFlag(2, 8));
            state.Story.AddMemory("first_talk", 6);
            state.Story.AddMemory("exchanged_contacts", 20);
            state.Story.BeginDate("park", 30);
            state.Story.FinishDate();
            List<ChapterMilestone> road = StoryChapters.Timeline(state);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, road.Select(m => m.Index).ToArray(), "跨過的每一個階段一行");
            Assert.AreEqual(("第一次打招呼", -1), (road[0].Line, road[0].Day), "沒有紀錄：只寫那一句、不寫日子");
            Assert.AreEqual(8, road[1].Day, "跨進那一章時記下的旗標優先（比回憶可靠）");
            Assert.AreEqual(20, road[2].Day, "沒有旗標：那件事的回憶");
            Assert.AreEqual(("第一次約會（公園）", 30), (road[3].Line, road[3].Day), "第一次約會：約會的紀錄，寫去了哪裡");
            Assert.AreEqual(0, StoryChapters.Timeline(RealState(RelationshipStage.Recognized, out _)).Count, "序章：還沒有走過的路");
        }

        // ---- Chapters.yarn ----

        sealed class Node
        {
            public string Title;
            public readonly List<(int number, string text)> Lines = new List<(int, string)>();
        }

        static List<Node> ChapterNodes()
        {
            Assert.IsTrue(File.Exists(ChaptersYarn), "要有 " + ChaptersYarn);
            var nodes = new List<Node>();
            string[] lines = File.ReadAllText(ChaptersYarn).Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string header = lines[i].Trim();
                if (!header.StartsWith("title:", StringComparison.Ordinal)) continue;
                var node = new Node { Title = header.Substring("title:".Length).Trim() };
                while (i < lines.Length && lines[i].Trim() != "---") i++;
                for (i++; i < lines.Length && lines[i].Trim() != "==="; i++)
                {
                    string text = lines[i].Trim();
                    if (text.Length == 0 || text.StartsWith("//", StringComparison.Ordinal)) continue;
                    node.Lines.Add((i + 1, text));
                }
                nodes.Add(node);
            }
            return nodes;
        }

        static readonly HashSet<string> FlowCommands = new HashSet<string> { "if", "elseif", "else", "endif" };
        static readonly HashSet<string> Functions = new HashSet<string>
        {
            "chapter_framing", "chapter_where", "knows", "has_memory", "unforgettable_count", "days_since_date", "last_date_venue",
            "venue_name", "period", "day_variant", "stage", "weekday", "is_saturday", "known_count", "memory_count",
        };

        [Test]
        public void ChaptersYarn_OneNodePerChapter_OnlyNarrationAndYourThoughts_NoAsking_NoValues()
        {
            List<Node> nodes = ChapterNodes();
            CollectionAssert.AreEquivalent(StoryChapters.All.Select(c => c.Node), nodes.Select(n => n.Title), "一章一個節點");
            StoryCatalog catalog = StoryRealContentBotTests.RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message);
            int ids = 0;
            foreach (Node node in nodes)
            {
                List<string> spoken = node.Lines.Select(l => l.text).Where(t => !t.StartsWith("<<", StringComparison.Ordinal)).ToList();
                Assert.GreaterOrEqual(spoken.Count, 2, $"{node.Title}：至少兩句");
                foreach ((int number, string text) in node.Lines)
                {
                    string where = $"{node.Title}（第 {number} 行）";
                    Assert.IsFalse(text.StartsWith("->", StringComparison.Ordinal), $"{where}：過場沒有選項");
                    foreach (Match m in Regex.Matches(text, @"<<\s*(\w+)"))
                        CollectionAssert.Contains(FlowCommands, m.Groups[1].Value, $"{where}：過場只有台詞和分路，不用 <<{m.Groups[1].Value}>>（沒有詢問、不加任何數值）");
                    foreach (Match m in Regex.Matches(text, @"([a-z_]+)\("))
                        CollectionAssert.Contains(Functions, m.Groups[1].Value, $"{where}：不認得的函式 {m.Groups[1].Value}()");
                    foreach (Match m in Regex.Matches(text, @"knows\(""([^""]+)""\)"))
                    {
                        Assert.IsNotNull(catalog.Fact(m.Groups[1].Value), $"{where}：她的事「{m.Groups[1].Value}」不在 facts.json");
                        ids++;
                    }
                    foreach (Match m in Regex.Matches(text, @"has_memory\(""([^""]+)""\)"))
                    {
                        Assert.IsNotNull(catalog.Memory(m.Groups[1].Value), $"{where}：回憶「{m.Groups[1].Value}」不在 memories.json");
                        ids++;
                    }
                    foreach (Match m in Regex.Matches(text, @"chapter_framing\(\)\s*==\s*""(\w*)"""))
                        CollectionAssert.Contains(new[] { "start", "night", "more", "replay" }, m.Groups[1].Value, where);
                    foreach (Match m in Regex.Matches(text, @"chapter_where\(\)\s*==\s*""(\w*)"""))
                        CollectionAssert.Contains(new[] { "platform", "train", "date", "junction", "home", "" }, m.Groups[1].Value, where);
                    if (text.StartsWith("<<", StringComparison.Ordinal)) continue;
                    // 說的話：說話的人只有她或你（這一檔只有旁白）；稱呼寫「你」；沒有數字、數值的名字；不寫接觸、不寫「四下無人」、沒有酒
                    Match speaker = Regex.Match(text, @"^([^\s<>（(\-][^:：]*?):\s");
                    if (speaker.Success) CollectionAssert.Contains(new[] { "她", "你" }, speaker.Groups[1].Value, $"{where}：說話的人只能是她或你");
                    string shown = Regex.Replace(text, @"\{[^}]*\}", "某處");
                    CheckShownText(shown, where);
                    foreach (string word in NotInChapterLines) Assert.IsFalse(shown.Contains(word), $"{where}：「{word}」：{text}");
                    Assert.IsFalse(shown.Contains("明天"), $"{where}：星期五、星期六的明天不上班，過場不說「明天」：{text}");
                }
            }
            Assert.Greater(ids, 5, "台詞會照你知道的事、有的回憶換說法");

            // 序章：三到五句，交代你、每天搭的那班車、她總是站在哪一扇門旁邊
            Node prologue = nodes.Single(n => n.Title == StoryChapters.For(RelationshipStage.Recognized).Node);
            List<string> prologueLines = prologue.Lines.Select(l => l.text).Where(t => !t.StartsWith("<<", StringComparison.Ordinal)).ToList();
            Assert.That(prologueLines.Count, Is.InRange(3, 5), "序章三到五句");
            string all = string.Join("", prologueLines);
            foreach (string must in new[] { "你", "班", "同一扇門", "靠窗" }) StringAssert.Contains(must, all, "序章：" + must);
        }

        [Test]
        public void DialogueProject_HasEveryChapterNode()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library.dialogue);
            CollectionAssert.IsSubsetOf(StoryChapters.All.Select(c => c.Node).ToArray(), library.dialogue.NodeNames,
                "對話專案要編譯成功、有每一章的節點（新增對話函式之後要重新匯入：AgentScripts/ReimportYarn.cs）");
        }
    }
}
