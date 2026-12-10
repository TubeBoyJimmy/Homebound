using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Phone;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 第八批「一天連得起來」的真的內容版：<see cref="StoryDayPlayTests"/> 用假資料驗規則；這裡不給假資料，
    /// 讓遊戲照平常讀 Resources 裡真的「她的事」和 Dialogue/Story 的對話，驗這一串真的接上了：
    /// 月台的選單擺的是真的話題 → 選了就知道那件事 → 咖啡廳「幫她點」出現「記得」的選項、用上 → 離開時評分、留下真的回憶 →
    /// 手機的筆記本和相簿顯示真的文字。
    /// <para>
    /// 不寫死話題和「記得」那個選項的台詞（之後會改寫）：話題照 id 從資料找，「記得」的選項從 .yarn 找
    /// （節點裡下一行是 &lt;&lt;use "那件事"&gt;&gt; 的選項）。事件本身的兩句台詞（約她、道別）和 <see cref="StoryDayPlayTests"/> 一樣，改了要一起改。
    /// </para>
    /// </summary>
    public class StoryRealContentPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string AskFirstDate = "車站前那家咖啡廳好像開到很晚。下車之後，要不要一起去坐一下？";
        const string GoodbyeDating = "路上小心。車上見。";
        const string TestTag = "【自動測試】";
        /// <summary>貫穿整條線的那件事（id 是資料的合約，不是台詞）。</summary>
        const string Cocoa = "likes_hot_cocoa";
        const string Venue = "cafe";
        const string Activity = "order_for_her";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, TestTag + "story_real_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = null;   // 不給假資料：照遊戲平常的方式讀 Resources
            StoryContent.TextSourceForTests = null;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = StoryCatalog.Empty;   // 還給其他測試：全域設定給的是空的那一套
            StoryContent.TextSourceForTests = null;
        }

        [UnityTest]
        public IEnumerator RealContent_Topic_Learn_CafeDate_Remember_ScoreAndMemory_Phone()
        {
            // 真的內容讀進來了，而且沒有問題
            StoryCatalog catalog = State.Story.Catalog;
            Assert.AreEqual(string.Empty, StoryContent.LastMessage, "開機時讀真的內容沒有問題");
            Assert.IsTrue(State.Story.RequirementsActive, "有「她的事」這一層");
            Assert.GreaterOrEqual(catalog.Facts.Count, 40);
            FactInfo fact = catalog.Fact(Cocoa);
            Assert.IsNotNull(fact, $"資料裡要有 {Cocoa}");
            TopicInfo topic = catalog.Topics.FirstOrDefault(t => t.FactId == Cocoa && t.Where.Contains(StoryCatalog.Platform));
            Assert.IsNotNull(topic, $"要有一個月台聊得到 {Cocoa} 的話題");
            ActivityInfo order = catalog.Venue(Venue)?.Activity(Activity);
            Assert.IsNotNull(order, "咖啡廳要有「幫她點」");
            string remember = OptionThatUses(order.Node, Cocoa);
            Assert.IsNotNull(remember, $"節點 {order.Node} 裡要有用上 {Cocoa} 的「記得」選項");
            MemoryInfo firstCafe = catalog.Memory("first_" + Venue);
            Assert.IsNotNull(firstCafe, "要有第一次去咖啡廳的回憶");
            foreach (string text in new[] { fact.Note, topic.Prompt, remember, firstCafe.Title, firstCafe.Text })
                StringAssert.DoesNotContain(TestTag, text, "用的是真的內容，不是測試的假資料");

            var seen = new List<string>();
            SetHer(RelationshipStage.Friends, 15, 12);
            // 第八批 W4-H：第一次約會多了「知道她 26 件事」才能開口的條件（StoryRules.milestones）。這個測試看的是一天的流程
            // （真的話題 → 約會 → 記得 → 評分 → 相簿），不是那個條件：這一局先把它拿掉（條件本身在 BalanceRouteTests 驗）
            State.Story.Rules.Requirement("first_date").facts = 0;
            DepartureData hers = NextDayTheTopicComesUp(DeparturePeriod.OnTime, topic.Id);
            int day = State.Clock.Day;
            int moneyAtStart = State.Story.Money;
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase);
            State.Relationships.SetMood(Heroine, Mood.Neutral);

            // ① 月台：選單擺的是真的話題 → 選了就知道那件事
            StartEvent(E10PlatformMeet.EventId);
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsTrue(View.IsChoosing, "月台聊幾句的地方要擺出話題的選單");
            List<string> offered = View.Options.ToList();
            CollectionAssert.Contains(offered, topic.Prompt, "這一天月台會擺出這個話題");
            for (int i = 0; i < offered.Count - 1; i++)
                Assert.IsTrue(catalog.Topics.Any(t => t.Prompt == offered[i]), $"選單上的「{offered[i]}」要是資料裡真的話題");
            Assert.IsFalse(offered.Any(o => o.Contains(TestTag)), "選單上沒有測試的假話題：" + string.Join("／", offered));
            int linesBefore = seen.Count;
            yield return Choose(topic.Prompt);
            yield return PlayToEnd(seen);
            Assert.IsTrue(State.Story.Knows(Cocoa), "聊完話題知道了她的事。看過的台詞：" + string.Join("／", seen));
            Assert.AreEqual("topic", State.Story.KnownFacts.First(f => f.id == Cocoa).via, "從話題知道的");
            Assert.Greater(seen.Count - linesBefore, 3, "話題有自己的一段對話（不是只有一句）");

            // 車上約她 → 下車 → 咖啡廳
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            StartEvent(E11AfterWorkInvite.EventId);
            yield return PlayToEnd(seen, AskFirstDate);
            Assert.AreEqual(CommuteLoop.CafeId, State.Company.Current.DestinationId, "她答應了。看過的台詞：" + string.Join("／", seen.Skip(System.Math.Max(0, seen.Count - 6))));
            Loop.AdvanceMinutes(24 * 60);
            yield return Press("下車");
            yield return Press("出站");
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase);
            Assert.IsNotNull(State.Story.CurrentDate, "到了就是一次約會");
            Assert.AreEqual(moneyAtStart - catalog.Venue(Venue).Cost, State.Story.Money, "付了咖啡廳的錢（照真的資料）");

            // ② 坐下：「幫她點」的節點是真的那一個，出現「記得」的選項 → 用上那件事
            int affection = Her.affection;
            SeatSpot mine = Root.Location.GetComponentsInChildren<SeatSpot>().First(s => s.name == CommuteLoop.CafePlayerSeatName);
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(mine)).Accepted);
            yield return WaitForEvent(E12CafeDate.EventId);
            CollectionAssert.Contains(State.Story.CurrentDate.Activities, Activity, "坐下就是「幫她點」");
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsTrue(View.IsChoosing, "「幫她點」要有選項。看過的台詞：" + string.Join("／", seen.Skip(System.Math.Max(0, seen.Count - 6))));
            CollectionAssert.Contains(View.Options.ToList(), remember, "知道那件事，才有「記得」的選項：" + string.Join("／", View.Options));
            yield return Choose(remember);
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.AreEqual(1, State.Story.UsesOf(Cocoa), "用上了那件事");
            Assert.Greater(Her.affection, affection, "第一次用上：好感照深淺加");
            yield return PlayToEnd(seen);

            // ③ 離開：評分、真的回憶
            yield return Press("離開");
            DateScore score = State.Story.LastDate;
            Assert.IsNotNull(score, "離開時約會結束、評分");
            Assert.Greater(score.PointsOf("用上知道的事"), 0, score.Describe());
            Assert.IsTrue(State.Story.HasMemory(firstCafe.Id), "留下第一次去咖啡廳的回憶");
            CollectionAssert.Contains(score.NewMemories, firstCafe.Id, "約會的結果要說到這一筆新的回憶：" + score.Describe());
            foreach (string id in score.NewMemories)
                Assert.IsNotNull(catalog.Memory(id), $"新的回憶 {id} 在資料裡要有標題和內容");
            StringAssert.Contains(Loop.DateResultLine(score), Loop.LastMessage, "畫面上說了約會的結果");

            // 道別：告白還不能開口（不是被拒絕）
            yield return WaitForEvent(E9Farewell.EventId);
            Assert.AreEqual(RelationshipStage.Dating, Her.stage, "第一次約會的里程碑：曖昧");
            yield return PlayToEnd(seen, GoodbyeDating);
            Assert.IsFalse(State.Consent.Log.Any(r => r.RequestId == "confess"), "告白沒有被問");

            // ④ 手機：筆記本和相簿是真的文字
            Root.Phone.ShowPage(PhoneView.Page.Notebook);
            string notebook = Root.Phone.BuildNotebookText();
            StringAssert.Contains(fact.Note, notebook, "筆記本寫著那件事");
            StringAssert.Contains("（用上過）", notebook);
            Root.Phone.ShowPage(PhoneView.Page.Album);
            string album = Root.Phone.BuildAlbumText();
            StringAssert.Contains(firstCafe.Title, album, "相簿有那筆回憶");
            StringAssert.DoesNotContain(TestTag, notebook + album);

            // 當天走得完，總結有約會和相簿
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "她回家了");
            yield return FinishToSummary();
            StringAssert.Contains("約會：", Loop.Summary);
            StringAssert.Contains("相簿：", Loop.Summary);
            Assert.AreEqual(day, State.Story.Dates.Single().day);
        }

        // ---- 工具 ----

        /// <summary>
        /// 從 Dialogue/Story 的 .yarn 找：節點 node 裡，選了之後會 &lt;&lt;use "factId"&gt;&gt; 的那個選項的文字（找不到是 null）。
        /// </summary>
        static string OptionThatUses(string node, string factId)
        {
            string folder = Path.Combine(Application.dataPath, "Homebound/Dialogue/Story");
            foreach (string file in Directory.GetFiles(folder, "*.yarn"))
            {
                bool inNode = false;
                string lastOption = null;
                foreach (string raw in File.ReadAllLines(file))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("title:"))
                    {
                        inNode = line.Substring("title:".Length).Trim() == node;
                        lastOption = null;
                        continue;
                    }
                    if (!inNode) continue;
                    if (line == "===")
                    {
                        inNode = false;
                        continue;
                    }
                    if (line.StartsWith("->"))
                    {
                        string text = line.Substring(2);
                        int condition = text.IndexOf("<<");
                        if (condition >= 0) text = text.Substring(0, condition);
                        lastOption = text.Trim();
                    }
                    else if (lastOption != null && line.StartsWith("<<use") && line.Contains("\"" + factId + "\""))
                    {
                        return lastOption;
                    }
                    else if (line.Length > 0 && !line.StartsWith("<<"))
                    {
                        lastOption = null;   // 選項底下已經開始說話了：後面的 use 不算這個選項一選就用上
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// 往後找一個她搭這個時段、而且月台那一輪會擺出這個話題的日子（擺哪三個是照種子和日期固定的；不改任何狀態，只是挑日子）。
        /// </summary>
        DepartureData NextDayTheTopicComesUp(DeparturePeriod period, string topicId)
        {
            for (int day = State.Clock.Day; day < State.Clock.Day + 56; day++)
            {
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null || hers.period != period) continue;
                TopicEncounter probe = State.Story.OpenEncounter(StoryCatalog.Platform, string.Empty, day);
                if (!State.Story.RoundOffer(probe).Any(t => t.Id == topicId)) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail($"八週內找不到她搭這個時段、月台又會擺出話題 {topicId} 的日子");
            return null;
        }

        void SetHer(RelationshipStage stage, int familiarity, int affection, int trust = 0)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = familiarity;
            her.affection = affection;
            her.trust = trust;
            State.Relationships.Restore(states);
        }

        void StartEvent(string eventId)
        {
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(eventId, out string why), why);
        }

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        IEnumerator Press(string label)
        {
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == label);
            Assert.IsNotNull(exit, $"找不到出入口「{label}」（{Loop.Phase}）");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, exit)).Accepted);
            yield return WaitForSwitch();
        }

        IEnumerator WaitForEvent(string eventId)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (State.ActiveEvent == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(State.ActiveEvent, $"事件 {eventId} 應該要開始（{Loop.LastMessage}）");
            Assert.AreEqual(eventId, State.ActiveEvent.EventId);
        }

        IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        IEnumerator FinishToSummary()
        {
            for (int step = 0; step < 30 && Loop.Phase != CommutePhase.DaySummary; step++)
            {
                CommutePhase before = Loop.Phase;
                Loop.SkipPhase();
                yield return WaitForSwitch();
                if (before == CommutePhase.Elevator)
                {
                    float deadline = Time.realtimeSinceStartup + 10f;
                    while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < deadline) yield return null;
                    yield return WaitForSwitch();
                }
            }
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase, "一天走得完");
        }

        IEnumerator ContinueUntilChoiceOrEnd(List<string> seen)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (View.IsChoosing || State.ActiveEvent == null) yield break;
                if (!Root.Dialogue.IsRunning && !View.IsActive) yield break;
                if (View.IsShowingLine)
                {
                    string line = View.Text;
                    if (View.Continue()) seen.Add(line);
                }
            }
            Assert.Fail("對話卡住了：沒有出現選項，也沒有結束。看過的台詞：" + string.Join("／", seen));
        }

        IEnumerator Choose(string option)
        {
            Assert.IsTrue(View.IsChoosing, $"應該要出現選項「{option}」");
            yield return null; // 選項出現的那一幀不能選
            int index = View.Options.ToList().IndexOf(option);
            Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」：{string.Join("／", View.Options)}");
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, index)).Accepted);
        }

        /// <summary>
        /// 一路走到事件結束：出現選項時，prefer 裡有的就選（照 prefer 的順序），沒有就選第一個。
        /// </summary>
        IEnumerator PlayToEnd(List<string> seen, params string[] prefer)
        {
            for (int step = 0; step < 40; step++)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                if (!View.IsChoosing) break;
                List<string> options = View.Options.ToList();
                string pick = prefer.FirstOrDefault(p => options.Contains(p)) ?? options[0];
                seen.Add("【選】" + pick);
                yield return Choose(pick);
            }
            Assert.IsFalse(View.IsChoosing, $"選了四十次還有選項：{string.Join("／", View.Options)}");
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "事件結束了");
        }
    }
}
