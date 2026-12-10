using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Collection;
using Homebound.Runtime.Content;
using Homebound.Tests.EditMode.StoryLayer;

namespace Homebound.Tests.EditMode.Collection
{
    /// <summary>
    /// 【自動測試】收藏・第一段（collect1，設計 tools-collect/results/collection-design.md 第 10.3 節「第 1 段」＋說明書第 3 節的三個調整）：
    /// <list type="bullet">
    /// <item>資料讀得乾淨、id 不重複、節點都在；每一樣「她之後在哪裡提到它」寫得出來（有節點、或某個對話檔裡有 has_keepsake）。</item>
    /// <item>底線：收進收藏、婉拒、演哪一段，前後三個數值、告白要的回憶筆數、回憶的數量都不變；她送不送不看錢、包包、送過的禮物（R9）。</item>
    /// <item>她送你的也顯示「N／8」和空格，空格的提示不洩漏要做什麼（調整 1）。</item>
    /// <item>事件簿：整組沒碰過的不出現、只會有一次的標記、夜晚那一組的提示不劇透。</item>
    /// <item>「我們」頁的數值、當天總結的那一行：三個數字、說得出口的條件、不出現「會答應」「解鎖」「攻略」。</item>
    /// <item>舊存檔（沒有 collection、protagonist）讀得進來，存回去兩欄都在、其他欄位不變。</item>
    /// <item>新的對話檔、加進現有對話的那幾行：沒有 relate、learn、use、memory、spend；說話的人只有她和你；每個選單兩個沒有條件的選項。</item>
    /// </list>
    /// </summary>
    public class CollectionTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const string DialogueFolder = "Assets/Homebound/Dialogue/";
        const string KeepsakesYarn = DialogueFolder + "Collection/Keepsakes.yarn";
        static readonly string[] Forbidden = { "會答應", "就會答應", "解鎖", "攻略" };

        [TearDown]
        public void TearDown()
        {
            CollectionContent.Override = null;
            CollectionMoments.Force = null;
        }

        // ---- 讀資料 ----

        static CollectionCatalog RealCollection(out string message, Func<string, bool> nodeExists = null)
        {
            string folder = Path.Combine(Application.dataPath, "Homebound/Content/Collection/Resources/Collection");
            return CollectionContent.Load(name =>
            {
                string path = Path.Combine(folder, name + ".json");
                return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
            }, nodeExists, out message);
        }

        static ContentLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, "找不到內容清單");
            return library;
        }

        /// <summary>真的內容（事件、同意請求、她的事）組成的一份新遊戲；收藏用真的資料。</summary>
        static GameState NewState(int seed = 7)
        {
            ContentLibrary library = Library();
            StoryCatalog story = StoryRealContentBotTests.RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message, "真的內容要讀得乾淨");
            CollectionContent.Override = RealCollection(out string collectionMessage);
            Assert.AreEqual(string.Empty, collectionMessage, "收藏的資料要讀得乾淨");
            return new GameState(seed, library.EventDefinitions(), library.ConsentDefinitions(), library.RouteSettings(), story);
        }

        static IEnumerable<string> YarnFiles() => Directory.GetFiles(DialogueFolder, "*.yarn", SearchOption.AllDirectories);

        [Test]
        public void Data_ReadsClean_IdsUnique_EveryNodeIsInTheProject()
        {
            HashSet<string> nodes = new HashSet<string>(Library().dialogue.NodeNames);
            CollectionCatalog catalog = RealCollection(out string message, nodes.Contains);
            Assert.AreEqual(string.Empty, message);
            Assert.AreEqual(7, catalog.OfKind(KeepsakeKind.Duo).Count, "合照 7 樣（第二段才拿得到）");
            Assert.AreEqual(8, catalog.OfKind(KeepsakeKind.FromHer).Count, "她送你的 8 樣");
            Assert.AreEqual(6, catalog.OfKind(KeepsakeKind.Souvenir).Count, "紀念品 6 樣");
            Assert.AreEqual(1, catalog.OfKind(KeepsakeKind.Photo).Count);
            Assert.GreaterOrEqual(catalog.OfKind(KeepsakeKind.ToHer).Count, 5);
            Assert.AreEqual(11, catalog.EventBook.Count(e => e.group != CollectionCatalog.UncountedGroup), "事件簿 11 條（日子那一組另外列）");
            Assert.AreEqual(catalog.Keepsakes.Count, catalog.Keepsakes.Select(k => k.id).Distinct().Count());
            foreach (KeepsakeData k in catalog.Keepsakes)
            {
                if (k.talkNode.Length > 0) CollectionAssert.Contains(nodes, k.talkNode, $"{k.id} 的 talkNode");
                if (k.giftNode.Length > 0) CollectionAssert.Contains(nodes, k.giftNode, $"{k.id} 的 giftNode");
            }
            foreach (string node in new[] { "Keepsake_Moments", "HerGift_ThanksNote", "HerGift_Tea", "HerGift_JacketCocoa", "HerGift_NotebookSample" })
                CollectionAssert.Contains(nodes, node);
        }

        /// <summary>「她之後在哪裡提到它」寫成測試：每一樣都有她提起它的節點，或某個對話檔裡至少有一處 has_keepsake("id")。</summary>
        [Test]
        public void EveryKeepsake_SheMentionsItSomewhere()
        {
            CollectionCatalog catalog = RealCollection(out _);
            string all = string.Join("\n", YarnFiles().Select(File.ReadAllText));
            foreach (KeepsakeData k in catalog.Keepsakes)
            {
                bool mentioned = k.talkNode.Length > 0 || all.Contains($"has_keepsake(\"{k.id}\")");
                Assert.IsTrue(mentioned, $"{k.id}（{k.name}）：找不到她提起它的地方");
            }
        }

        // ---- 底線 ----

        [Test]
        public void KeepsakeDeclineAndMoments_DoNotTouchHerNumbersOrMemories()
        {
            GameState state = NewState();
            state.Story.AddMemory("badge_returned", 3);
            ForceStage(state, RelationshipStage.Chatting);
            RelationshipValues before = RelationshipValues.Of(state);
            int milestone = state.Story.MilestoneMemoryCount, memories = state.Story.Memories.Count, known = state.Story.KnownCount;
            CollectionMoments.Force = true;
            string node = CollectionMoments.Decide(state, CollectionContent.Override, 10, "k1", "E10_platform_meet", Mood.Neutral, false, false, _ => true);
            Assert.AreEqual("HerGift_ThanksNote", node, "撿過員工證、聊得來：她送你便條紙");
            Assert.IsTrue(state.Collection.Add("her_note_thanks", 10, ""));
            Assert.IsTrue(state.Collection.Decline("her_tea"));
            Assert.IsFalse(state.Collection.Add("her_tea", 11, ""), "婉拒過的不會再收進來");
            Assert.IsTrue(RelationshipValues.Of(state).Equals(before), "三個數值都不變");
            Assert.AreEqual(milestone, state.Story.MilestoneMemoryCount, "告白要的回憶筆數不變");
            Assert.AreEqual(memories, state.Story.Memories.Count, "回憶的數量不變");
            Assert.AreEqual(known, state.Story.KnownCount, "知道的事不變");
        }

        /// <summary>R9：她送不送只看相處過的事。錢、包包、送過的禮物不同的兩份狀態，每一天的結果都一樣。</summary>
        [Test]
        public void R9_PendingHerGift_IsTheSame_WhateverTheMoneyBagAndGifts()
        {
            GameState plain = NewState(11), rich = NewState(11);
            foreach (GameState s in new[] { plain, rich })
            {
                s.Story.AddMemory("badge_returned", 2);
                s.Story.AddMemory("she_visited", 30);
                ForceStage(s, RelationshipStage.Dating);
            }
            rich.Story.Earn(5, 90000, "【自動測試】很多錢");
            Assert.IsTrue(rich.Story.ReceiveItem("grumpy_cat_plush"));
            Assert.IsTrue(rich.Story.ReceiveItem("shark_plush"));
            rich.Story.GiveGift("shark_plush", 6);
            for (int day = 0; day < 60; day++)
                Assert.AreEqual(KeepsakeRules.PendingHerGift(HerGiftContext.From(plain, day)), KeepsakeRules.PendingHerGift(HerGiftContext.From(rich, day)), $"第 {day} 天");
        }

        [Test]
        public void PendingHerGift_FollowsWhatHappened_AndNeverComesBack()
        {
            GameState state = NewState();
            ForceStage(state, RelationshipStage.Acquaintance);
            state.Story.AddMemory("badge_returned", 2);
            Assert.AreEqual(string.Empty, KeepsakeRules.PendingHerGift(HerGiftContext.From(state, 5)), "還不到聊得來");
            ForceStage(state, RelationshipStage.Chatting);
            Assert.AreEqual(string.Empty, KeepsakeRules.PendingHerGift(HerGiftContext.From(state, 2)), "撿到員工證的那一天不送");
            Assert.AreEqual(KeepsakeRules.ThanksNote, KeepsakeRules.PendingHerGift(HerGiftContext.From(state, 5)));
            state.Collection.Decline(KeepsakeRules.ThanksNote);
            Assert.AreEqual(string.Empty, KeepsakeRules.PendingHerGift(HerGiftContext.From(state, 6)), "婉拒過的不會再來");
            state.Relationships.SetFlag(CharacterIds.Heroine, "ks_e6_jacket");
            state.Story.AddMemory("stuck_elevator", 20);
            Assert.AreEqual(string.Empty, KeepsakeRules.PendingHerGift(HerGiftContext.From(state, 20)), "外套洗好才還（之後的日子）");
            Assert.AreEqual(KeepsakeRules.JacketCocoa, KeepsakeRules.PendingHerGift(HerGiftContext.From(state, 21)));
            state.Collection.Add(KeepsakeRules.JacketCocoa, 21, "");
            state.Story.AddMemory("she_visited", 30);
            Assert.AreEqual(string.Empty, KeepsakeRules.PendingHerGift(HerGiftContext.From(state, 31)), "茶要曖昧以上");
            ForceStage(state, RelationshipStage.Dating);
            Assert.AreEqual(KeepsakeRules.Tea, KeepsakeRules.PendingHerGift(HerGiftContext.From(state, 31)));
        }

        [Test]
        public void PickTalk_SoonFirst_ThenAgeRepeatAndMaxTimes()
        {
            var candidates = new List<TalkCandidate> { new TalkCandidate("a", "A", 10, false), new TalkCandidate("soon", "S", 11, true) };
            var talks = new Dictionary<string, List<int>>();
            int Count(string id) => talks.TryGetValue(id, out var l) ? l.Count : 0;
            int Last(string id) => talks.TryGetValue(id, out var l) && l.Count > 0 ? l.Max() : -1;
            Assert.AreEqual(string.Empty, KeepsakeRules.PickTalk(candidates, Count, Last, 11, DeterministicRandom.For(1, 11, "t")), "拿到的那一天不提");
            Assert.AreEqual("soon", KeepsakeRules.PickTalk(candidates, Count, Last, 12, DeterministicRandom.For(1, 12, "t")), "買了之後第一次見面：一定提");
            talks["soon"] = new List<int> { 12 };
            int picked = 0;
            for (int day = 12; day < 200; day++)
            {
                string id = KeepsakeRules.PickTalk(candidates, Count, Last, day, DeterministicRandom.For(3, day, "t"));
                if (id.Length == 0) continue;
                Assert.GreaterOrEqual(day - Last(id) >= 0 && Last(id) >= 0 ? day - Last(id) : KeepsakeRules.TalkRepeatDays, KeepsakeRules.TalkRepeatDays, "七天內不重複");
                if (!talks.ContainsKey(id)) talks[id] = new List<int>();
                talks[id].Add(day);
                picked++;
            }
            Assert.LessOrEqual(Count("a"), KeepsakeRules.TalkMaxTimes, "整份存檔最多兩次");
            Assert.LessOrEqual(Count("soon"), KeepsakeRules.TalkMaxTimes);
            Assert.Greater(picked, 0);
        }

        [Test]
        public void Moments_OnePerDay_OncePerEvent_NotAfterTheOtherOpening_TiredOnlyGifts()
        {
            GameState state = NewState();
            CollectionCatalog catalog = CollectionContent.Override;
            CollectionMoments.Force = true;
            state.Story.AddMemory("badge_returned", 2);
            ForceStage(state, RelationshipStage.Chatting);
            Assert.AreEqual(string.Empty, CollectionMoments.Decide(state, catalog, 5, "e1", "E10_platform_meet", Mood.Neutral, true, false, _ => true),
                "同一次開場，一個人的回家路已經演了一段：這一次不演");
            Assert.IsFalse(state.Collection.IsSettled(KeepsakeRules.ThanksNote), "便條紙留到下一次聊天");
            Assert.AreEqual(string.Empty, CollectionMoments.Decide(state, catalog, 5, "e1", "E10_platform_meet", Mood.Neutral, false, false, _ => true), "同一個事件只問一次");
            Assert.AreEqual("HerGift_ThanksNote", CollectionMoments.Decide(state, catalog, 5, "e2", "E19_train_chat", Mood.Tired, false, false, _ => true),
                "下一次聊天（同一天的車上）：她累的日子也照樣送");
            Assert.AreEqual(string.Empty, CollectionMoments.Decide(state, catalog, 5, "e3", "E4_overtime_meet", Mood.Neutral, false, false, _ => true), "一天最多一段");
            CollectionMoments.Force = null;
            Assert.AreEqual(string.Empty, CollectionMoments.Decide(state, catalog, 9, "e4", "E10_platform_meet", Mood.Neutral, false, false, _ => true), "自動事件關著（測試只看流程）不演");
        }

        // ---- 調整 1：她送你的也顯示 N／8 和空格 ----

        [Test]
        public void FromHer_ShowsCountAndBlanks_HintsOnlySayWhereOrWhen()
        {
            GameState state = NewState();
            state.Collection.Add("her_shell", 40, "beach");
            string page = CollectionPage.Build(state, id => id);
            StringAssert.Contains("【她送你的】1／8", page);
            string section = Section(page, "【她送你的】");
            Assert.AreEqual(7, Regex.Matches(section, "？？？").Count, "還沒拿到的 7 樣都有一格：" + section);
            StringAssert.Contains("一個白色的貝殼", section);
            foreach (KeepsakeData k in CollectionContent.Override.OfKind(KeepsakeKind.FromHer))
            {
                Assert.IsNotEmpty(k.hint, k.id);
                Assert.LessOrEqual(k.hint.Length, 8, $"{k.id}：提示要很短（只寫去處或時機）：{k.hint}");
                foreach (string word in new[] { "送", "買", "錢", "禮", "給", "做", "記得", "答應" })
                    StringAssert.DoesNotContain(word, k.hint, $"{k.id}：提示不寫要做什麼：{k.hint}");
                foreach (string piece in Pieces(k.name))
                    StringAssert.DoesNotContain(piece, k.hint, $"{k.id}：提示不洩漏是什麼東西：{k.hint}");
            }
            state.Collection.Decline("her_leaf");
            section = Section(CollectionPage.Build(state, id => id), "【她送你的】");
            StringAssert.Contains("池邊的紅葉——你說不用了。她自己留著。", section, "婉拒的那一樣：她自己留著（不是空格）");
            Assert.AreEqual(6, Regex.Matches(section, "？？？").Count);
        }

        [Test]
        public void KeepsakesPage_StartsAlmostEmpty_NewMarks_OnlyLooks()
        {
            GameState state = NewState();
            string page = CollectionPage.Build(state, id => id);
            foreach (string head in new[] { "【合照】0／7", "【她送你的】0／8", "【紀念品】0／6", "【你送她的】0 樣", "【她的照片】還沒有", "【事件簿】0／11" })
                StringAssert.Contains(head, page);
            state.Collection.Add("cafe_nametag", 20, "cafe");
            page = CollectionPage.Build(state, id => id);
            StringAssert.Contains("「一日店長」的名牌" + CollectionPage.NewMark, page, "還沒看過的標「新」");
            state.Collection.MarkSeen(20);
            StringAssert.DoesNotContain(CollectionPage.NewMark, CollectionPage.Build(state, id => id), "看過之後不再標「新」");
            foreach (string word in new[] { "重看", "重來一次", "再玩一次" }) StringAssert.DoesNotContain(word, page, "事件簿只能看");
        }

        // ---- 事件簿 ----

        [Test]
        public void EventBook_GroupHiddenUntilSomethingHappened_OnceMarks_NightHintsDoNotSpoil()
        {
            GameState state = NewState();
            CollectionCatalog catalog = CollectionContent.Override;
            Assert.AreEqual(0, EventBook.Build(catalog, state).Count, "什麼都還沒發生：一組都不出現");
            state.Story.AddMemory("first_talk", 9);
            List<EventBookGroup> groups = EventBook.Build(catalog, state);
            Assert.AreEqual(1, groups.Count);
            Assert.AreEqual("chapter", groups[0].Group);
            Assert.IsTrue(groups[0].Rows.Any(r => !r.Happened && r.Entry.id == "badge_returned"), "同一組還沒發生的寫？？？");
            Assert.IsFalse(EventBook.Build(catalog, state).Any(g => g.Group == "night"), "夜晚那一組整組不出現（不先暴露兩個夜晚的事件）");
            state.Story.AddMemory("stuck_elevator", 30);
            EventBookGroup night = EventBook.Build(catalog, state).Single(g => g.Group == "night");
            Assert.IsTrue(night.Rows.Single(r => r.Entry.id == "stuck_elevator").OnlyOnce, "只會有一次");
            StringAssert.DoesNotContain("外套", night.Rows.Single(r => r.Entry.id == "stuck_elevator").Line, "沒借外套：照沒有旗標的說法");
            foreach (EventBookData e in catalog.EventBook.Where(e => e.group == "night"))
                foreach (string word in new[] { "電梯", "機廠", "末班" })
                    StringAssert.DoesNotContain(word, e.hint, $"{e.id}：夜晚的提示不劇透");
            Assert.AreEqual((2, 11), EventBook.Count(catalog, state));
        }

        // ---- 數值：「我們」頁的那一塊、當天總結 ----

        [Test]
        public void UsStatus_ThreeNumbers_SayableConditions_NoForbiddenWords_InEveryStage()
        {
            GameState state = NewState();
            foreach (RelationshipStage stage in Enum.GetValues(typeof(RelationshipStage)))
            {
                ForceStage(state, stage);
                string text = RelationshipSummary.StatusText(state, new RelationshipValues(0, 0, 0));
                StringAssert.StartsWith("【她和你】", text);
                foreach (string name in new[] { "熟悉度 ", "好感 ", "信任 " }) StringAssert.Contains(name, text, $"{stage}：三個數字");
                if (stage >= RelationshipStage.Chatting && stage <= RelationshipStage.Dating)
                    StringAssert.Contains("說得出口", text, $"{stage}：條件標成「說得出口的條件」");
                foreach (string word in Forbidden) StringAssert.DoesNotContain(word, text, $"{stage}：不出現「{word}」");
                string line = RelationshipSummary.Line(state, null);
                foreach (string word in Forbidden) StringAssert.DoesNotContain(word, line, $"{stage}：當天總結不出現「{word}」");
            }
            ForceStage(state, RelationshipStage.Dating);
            string confess = RelationshipSummary.RequirementLine(RelationshipSummary.Requirements(state));
            StringAssert.StartsWith("告白還差（到了也只是說得出口，她怎麼回答是她的決定）：", confess);
            foreach (string part in new[] { "她的事 0／", "心裡的事 0／", "回憶 0／", "難忘的日子 0／", "好感 0／60", "信任 0／40" }) StringAssert.Contains(part, confess);
        }

        [Test]
        public void SummaryLine_ShowsTodaysChange_SecondLineOnlyWhileThereAreConditions()
        {
            GameState state = NewState();
            ForceStage(state, RelationshipStage.Dating);
            var start = RelationshipValues.Of(state);
            state.Relationships.Apply(CharacterIds.Heroine, new RelationshipDelta(3, 5, 0), ChangeSource.Dialogue, "【自動測試】");
            string line = RelationshipSummary.Line(state, start);
            StringAssert.StartsWith("她：曖昧　熟悉度 3（+3）　好感 5（+5）　信任 0", line, "今天沒變的不寫括號");
            StringAssert.Contains("\n　　告白還差：", line);
            StringAssert.EndsWith("——到了也只是說得出口", line);
            ForceStage(state, RelationshipStage.Lovers);
            Assert.IsFalse(RelationshipSummary.Line(state, start).Contains("\n"), "戀人：只有一行");
            ForceStage(state, RelationshipStage.Acquaintance);
            Assert.IsFalse(RelationshipSummary.Line(state, start).Contains("\n"), "點頭之交：沒有條件，只有一行");
            Assert.AreEqual("這一次：熟悉度 +2　信任 −1", RelationshipSummary.ChangeNotice(new RelationshipValues(1, 1, 5), new RelationshipValues(3, 1, 4)));

            // 回憶的筆數到了、難忘的日子還沒有：難忘的日子自己一項（不要掛到前面的「她的事」底下；截圖時抓到的）
            ForceStage(state, RelationshipStage.Dating);
            foreach (MemoryInfo m in state.Story.Catalog.Memories.Where(m => m.Kind != MemoryKind.Unforgettable))
                state.Story.AddMemory(m.Id, 3);
            string grouped = RelationshipSummary.Line(state, null);
            StringAssert.Contains("、難忘的日子 2 天", grouped, grouped);
            StringAssert.DoesNotContain("（難忘的日子", grouped);
            StringAssert.Contains("回憶 ✓（難忘的日子 0／2）", RelationshipSummary.RequirementLine(RelationshipSummary.Requirements(state)));
        }

        // ---- 舊存檔 ----

        [Test]
        public void OldSave_WithoutTheTwoNewFields_LoadsEmpty_AndSavesBothBack_OtherFieldsUnchanged()
        {
            GameState original = NewState(5);
            original.Story.AddMemory("first_talk", 4);
            original.Relationships.Apply(CharacterIds.Heroine, new RelationshipDelta(7, 3, 2), ChangeSource.Dialogue, "【自動測試】");
            original.Clock.Set(12, 1100);
            string json = JsonUtility.ToJson(original.Capture());
            // 沒有新欄位的舊存檔：把兩欄拿掉
            string old = Regex.Replace(json, @",""collection"":\{.*?""seenDay"":-?\d+\}", string.Empty);
            old = Regex.Replace(old, @",""protagonist"":\{""age"":\d+\}", string.Empty);
            StringAssert.DoesNotContain("\"collection\"", old);
            StringAssert.DoesNotContain("\"protagonist\"", old);
            SaveData loaded = JsonUtility.FromJson<SaveData>(old);
            GameState state = GameState.Restore(loaded, Library().EventDefinitions(), Library().ConsentDefinitions(), Library().RouteSettings(),
                StoryRealContentBotTests.RealCatalog(out _));
            Assert.AreEqual(0, state.Collection.Records.Count, "讀進來是空的");
            Assert.AreEqual(ProtagonistSaveData.DefaultAge, state.Protagonist.Age);
            state.Collection.Add("cafe_nametag", 12, "cafe");
            string saved = JsonUtility.ToJson(state.Capture());
            StringAssert.Contains("\"collection\":{\"keepsakes\":[{\"id\":\"cafe_nametag\"", saved, "存回去：收藏那一欄在");
            StringAssert.Contains("\"protagonist\":{\"age\":30}", saved, "存回去：男主角那一欄在");
            string Others(string s) => Regex.Replace(Regex.Replace(s, @",""collection"":\{.*?""seenDay"":-?\d+\}", string.Empty), @",""protagonist"":\{""age"":\d+\}", string.Empty);
            Assert.AreEqual(Others(json), Others(saved), "其他欄位一個都沒變");
        }

        // ---- 對話 ----

        [Test]
        public void KeepsakeLines_NoNumbersNoKnowledge_HerAndYou_TwoFreeOptions_GiftMenusAcceptFirst()
        {
            string[] lines = File.ReadAllText(KeepsakesYarn).Replace("\r", string.Empty).Split('\n');
            int menus = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("//") || t.StartsWith("title:") || t == "---" || t == "===") continue;
                Assert.IsFalse(Regex.IsMatch(t, @"<<\s*(relate|learn|use|memory|spend|ask|offer)\b"), $"第 {i + 1} 行：收藏的對話不加數值、不多給知道的事：{t}");
                Assert.IsFalse(t.Contains("妳") || t.Contains("酒"), $"第 {i + 1} 行：{t}");
                Match speaker = Regex.Match(t, @"^([^\s<>（(\-][^:：]*?):\s");
                if (speaker.Success) CollectionAssert.Contains(new[] { "她", "你" }, speaker.Groups[1].Value, $"第 {i + 1} 行：說話的人只能是她或你");
                if (t.StartsWith("->") && (i == 0 || !lines[i - 1].Trim().StartsWith("->")) && !PreviousOptionAtSameIndent(lines, i))
                {
                    menus++;
                    List<(string text, string body)> options = Options(lines, i);
                    Assert.GreaterOrEqual(options.Count(o => !o.text.Contains("<<if")), 2, $"第 {i + 1} 行：兩個沒有條件的選項");
                    StringAssert.Contains("<<keepsake \"", options[0].body, $"第 {i + 1} 行：第一個是收下");
                    StringAssert.Contains("<<keepsake_decline \"", options[1].body, $"第 {i + 1} 行：第二個是婉拒");
                }
            }
            Assert.AreEqual(4, menus, "她在開場送你的四段，各一個選單");
        }

        /// <summary>加進現有對話的那幾行（has_keepsake／keepsake_settled 的那一段）：沒有 relate、learn、use、memory、spend；她送你的選單第一個是收下。</summary>
        [Test]
        public void AddedLines_InExistingDialogues_DoNotAddNumbersOrKnowledge()
        {
            int blocks = 0;
            foreach (string file in YarnFiles())
            {
                if (file.Replace('\\', '/').EndsWith("Collection/Keepsakes.yarn")) continue;
                string[] lines = File.ReadAllText(file).Replace("\r", string.Empty).Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string t = lines[i].Trim();
                    if (!Regex.IsMatch(t, @"^<<if .*(has_keepsake|keepsake_settled)\(")) continue;
                    blocks++;
                    int indent = Indent(lines[i]);
                    for (int j = i + 1; j < lines.Length; j++)
                    {
                        string u = lines[j].Trim();
                        if (u.Length == 0) continue;
                        if (Indent(lines[j]) <= indent && (u.StartsWith("<<endif") || u.StartsWith("<<else"))) break;
                        Assert.IsFalse(Regex.IsMatch(u, @"<<\s*(relate|learn|use|memory|spend)\b"), $"{Path.GetFileName(file)} 第 {j + 1} 行：收藏加的那幾行不加數值：{u}");
                    }
                }
            }
            Assert.GreaterOrEqual(blocks, 15, "加在現有對話裡的「她提到它」應該有十幾處");
        }

        /// <summary>
        /// 不會連著講兩次同一件事：她送你便條紙（說到撿員工證）的那一次開場，她提起以前的事就不再說「我掉了員工證」。
        /// covers 寫的回憶都在資料裡，而且那一筆回憶的節點最前面有 keepsake_covered 的那三行。
        /// </summary>
        [Test]
        public void SameOpening_DoesNotTellTheSameThingTwice()
        {
            GameState state = NewState();
            CollectionCatalog catalog = CollectionContent.Override;
            StoryCatalog story = state.Story.Catalog;
            int covered = 0;
            foreach (KeepsakeData k in catalog.Keepsakes.Where(k => k.covers.Length > 0))
            {
                covered++;
                MemoryInfo memory = story.Memory(k.covers);
                Assert.IsNotNull(memory, $"{k.id} 的 covers「{k.covers}」要是 memories.json 裡的回憶");
                List<string> body = NodeLines(DialogueFolder + "Story/Callbacks.yarn", memory.CallbackNode);
                Assert.AreEqual($"<<if keepsake_covered(\"{k.covers}\")>>", body[0], $"{memory.CallbackNode} 最前面要先看這一次開場說過了沒");
                Assert.AreEqual("<<return>>", body[1]);
            }
            Assert.AreEqual(3, covered, "便條紙、外套口袋裡的可可粉、老家的茶");

            CollectionMoments.Force = true;
            state.Story.AddMemory("badge_returned", 2);
            ForceStage(state, RelationshipStage.Chatting);
            Assert.AreEqual("HerGift_ThanksNote", CollectionMoments.Decide(state, catalog, 5, "open1", "E10_platform_meet", Mood.Neutral, false, false, _ => true));
            Assert.IsTrue(CollectionMoments.Covered(state, catalog, "open1", "badge_returned"), "這一次開場已經說到撿員工證");
            Assert.IsFalse(CollectionMoments.Covered(state, catalog, "open2", "badge_returned"), "別的那一次不受影響");
            Assert.IsFalse(CollectionMoments.Covered(state, catalog, "open1", "first_talk"));
        }

        /// <summary>
        /// 買給自己的布面筆記本（SV-05）：知道她第一年做的那本還在架上之後，禮品區的櫃位才有「（給自己）」那一行；買了扣 900 圓、收進收藏，
        /// 不是禮物（不進包包、沒有送禮的紀錄）、她的三個數值都不動；買過就不再出現。
        /// </summary>
        [Test]
        public void SelfPurchase_BlueNotebook_OnlyAfterSheToldYou_CostsMoney_NotAGift_NoNumbers()
        {
            GameState state = NewState();
            ForceStage(state, RelationshipStage.Dating);
            state.Story.Earn(1, 5000, "【自動測試】");
            Assert.IsNull(KeepsakeShop.ForCounter(state, "department_store", "gift_corner"), "還不知道那本筆記本：櫃位上沒有那一行");
            Assert.AreEqual(LearnOutcome.Learned, state.Story.Learn("first_product_shelf", 2, LearnWays.Date).Outcome);
            KeepsakeData k = KeepsakeShop.ForCounter(state, "department_store", "gift_corner");
            Assert.IsNotNull(k, "知道之後才有");
            Assert.AreEqual("blue_notebook", k.id);
            Assert.IsNull(KeepsakeShop.ForCounter(state, "department_store", "book_corner"), "只在禮品區");
            StringAssert.StartsWith("（給自己）", KeepsakeShop.Label(state, k));
            int money = state.Story.Money, inventory = state.Story.Inventory.Count, gifts = state.Story.Gifts.Count;
            RelationshipValues before = RelationshipValues.Of(state);
            Assert.IsNotNull(KeepsakeShop.Buy(state, k, 5, "department_store"));
            Assert.AreEqual(money - 900, state.Story.Money, "花 900 圓");
            Assert.IsTrue(state.Collection.Has("blue_notebook"));
            Assert.AreEqual(inventory, state.Story.Inventory.Count, "不進包包（不是要送她的）");
            Assert.AreEqual(gifts, state.Story.Gifts.Count, "沒有送禮的紀錄");
            Assert.IsTrue(RelationshipValues.Of(state).Equals(before), "她的數值不動");
            Assert.IsNull(KeepsakeShop.ForCounter(state, "department_store", "gift_corner"), "買過就不再出現");
        }

        /// <summary>拿到的掛勾都在設計寫的那個節點裡（設計第 5.1 節）；一日店長的名牌只在她真的喝了（至少一杯）的那一條路上。</summary>
        [Test]
        public void Hooks_AreInTheNodesTheDesignNames()
        {
            (string file, string node, string line)[] hooks =
            {
                ("Daily/Daily.yarn", "Daily_Doze", "<<flag \"eb_doze_woke\">>"),
                ("Nights/E6_StuckElevator.yarn", "E6_Sit", "<<flag \"ks_e6_jacket\">>"),
                ("E14_BarShift.yarn", "E14_End", "<<keepsake \"cafe_nametag\">>"),
                ("Story/Days.yarn", "Day_jelly_exhibit", "<<keepsake \"jelly_postcard\">>"),
                ("Story/Activities.yarn", "Act_restaurant_choose_dishes", "<<keepsake \"restaurant_card\">>"),
                ("Story/Activities.yarn", "Act_cinema_pick_film", "<<keepsake \"cinema_stub\">>"),
                ("Story/Activities.yarn", "Act_hill_trail_lookout", "<<keepsake \"hill_stamp\">>"),
                ("Story/Activities.yarn", "Act_park_stroll", "<<keepsake \"her_leaf\">>"),
                ("Story/Activities.yarn", "Act_beach_shells", "<<keepsake \"her_shell\">>"),
                ("Story/Activities.yarn", "Act_amusement_park_shooting_stall", "<<keepsake \"her_prize\">>"),
                ("E9_Farewell.yarn", "E9_DepotNight", "<<keepsake \"her_cocoa_can\">>"),
                ("Story/Topics.yarn", "Topic_ask_new_proposal", "<<flag \"ks_promised_sample\">>"),
                ("Early/EarlyFollowup.yarn", "Early_Offer", "<<keepsake \"gave_{early_given()}\">>"),
                ("Early/EarlyFollowup.yarn", "Early_Followup", "<<detour Keepsake_Moments>>"),
            };
            foreach ((string file, string node, string line) in hooks)
            {
                List<string> body = NodeLines(DialogueFolder + file, node);
                Assert.AreEqual(1, body.Count(l => l == line), $"{file} 的 {node}：要有一行 {line}");
            }
            List<string> end = NodeLines(DialogueFolder + "E14_BarShift.yarn", "E14_End");
            Assert.Greater(end.IndexOf("<<keepsake \"cafe_nametag\">>"), end.IndexOf("<<memory \"bar_shift\">>"), "名牌和一日店長的回憶在同一條路上（她喝了至少一杯）");
            List<string> offer = NodeLines(DialogueFolder + "Early/EarlyFollowup.yarn", "Early_Offer");
            Assert.AreEqual(offer.IndexOf("<<early_give>>") + 1, offer.IndexOf("<<keepsake \"gave_{early_given()}\">>"), "她收下（early_give）之後才收進「你送她的」");
            List<string> followup = NodeLines(DialogueFolder + "Early/EarlyFollowup.yarn", "Early_Followup");
            Assert.AreEqual("<<detour Keepsake_Moments>>", followup.Last(), "收藏的那一段排在一個人的回家路那一段後面");
        }

        // ---- 小工具 ----

        /// <summary>一個節點的內容（去掉空行、註解、前後空白）。</summary>
        static List<string> NodeLines(string path, string title)
        {
            string[] lines = File.ReadAllText(path).Replace("\r", string.Empty).Split('\n');
            int start = Array.FindIndex(lines, l => l.Trim() == "title: " + title);
            Assert.GreaterOrEqual(start, 0, $"{path} 找不到 {title}");
            int i = start;
            while (lines[i].Trim() != "---") i++;
            var body = new List<string>();
            for (i++; i < lines.Length && lines[i].Trim() != "==="; i++)
            {
                string t = lines[i].Trim();
                if (t.Length > 0 && !t.StartsWith("//")) body.Add(t);
            }
            return body;
        }

        static void ForceStage(GameState state, RelationshipStage stage)
        {
            RelationshipState her = state.Relationships.Get(CharacterIds.Heroine);
            her.stage = stage;
            state.Relationships.Restore(new List<RelationshipState> { her });
        }

        static string Section(string page, string head)
        {
            int start = page.IndexOf(head, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, head);
            int end = page.IndexOf("【", start + head.Length, StringComparison.Ordinal);
            return end < 0 ? page.Substring(start) : page.Substring(start, end - start);
        }

        /// <summary>名字裡兩個字以上的片段（拿來檢查提示沒有說出是什麼東西）。</summary>
        static IEnumerable<string> Pieces(string name)
        {
            string clean = Regex.Replace(name, @"[「」：。、！？]", string.Empty);
            for (int i = 0; i + 2 <= clean.Length; i++)
            {
                string piece = clean.Substring(i, 2);
                if (!piece.Contains("的")) yield return piece; // 「的」是虛字（「老家的茶」和「回家的路上」都有「家的」，不算洩漏）
            }
        }

        static int Indent(string raw) => raw.Replace("\t", "    ").Length - raw.Replace("\t", "    ").TrimStart(' ').Length;

        static bool PreviousOptionAtSameIndent(string[] lines, int i)
        {
            int indent = Indent(lines[i]);
            for (int k = i - 1; k >= 0; k--)
            {
                string t = lines[k].Trim();
                if (t.Length == 0 || t.StartsWith("//")) continue;
                int ind = Indent(lines[k]);
                if (ind < indent) return false;
                if (ind == indent) return t.StartsWith("->");
            }
            return false;
        }

        static List<(string text, string body)> Options(string[] lines, int first)
        {
            var list = new List<(string, string)>();
            int indent = Indent(lines[first]);
            int i = first;
            while (i < lines.Length)
            {
                string t = lines[i].Trim();
                if (!(t.StartsWith("->") && Indent(lines[i]) == indent)) break;
                var body = new StringBuilder();
                int j = i + 1;
                while (j < lines.Length && (lines[j].Trim().Length == 0 || Indent(lines[j]) > indent))
                {
                    body.AppendLine(lines[j].Trim());
                    j++;
                }
                list.Add((t, body.ToString()));
                i = j;
            }
            return list;
        }
    }
}
