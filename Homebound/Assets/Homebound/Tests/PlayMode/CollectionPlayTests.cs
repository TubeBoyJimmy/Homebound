using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Collection;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 【自動測試】收藏・第一段（collect1）：Boot 場景、真的流程、真的內容（Resources 裡的「她的事」、收藏的資料、Keepsakes.yarn）。
    /// <list type="bullet">
    /// <item>撿過她的員工證、聊得來：之後的月台，開場她拿出便條紙——收下（收藏頁多一樣、存檔再讀檔還在、同一天不會再演）、婉拒（她自己留著、不會再來）。</item>
    /// <item>開場不擠兩段（調整 3）：同一次開場「一個人的回家路」問了你帶的東西，她送你的那一段留到下一次聊天；你給她的東西收進「你送她的」。</item>
    /// <item>數值變動的提示三種（調整 2）：Off 不出、EventEnd 事件結束才出、Immediate 當下就出。</item>
    /// <item>「我們」頁最上面的數值那一塊、當天總結那一行。</item>
    /// </list>
    /// 自動事件一律關著（不靠骰子），收藏的那一段用 <see cref="CollectionMoments.Force"/> 打開。
    /// </summary>
    public class CollectionPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string TestTag = "【自動測試】";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, TestTag + "collection_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = null;   // 真的內容
            StoryContent.TextSourceForTests = null;
            CollectionContent.Override = null;
            CollectionContent.TextSourceForTests = null;
            CollectionMoments.Force = true;
            yield return LoadBoot();
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = StoryCatalog.Empty;
            StoryContent.TextSourceForTests = null;
            CollectionContent.Override = null;
            CollectionMoments.Force = null;
            CollectionSpec.StatNotice = CollectionSpec.DefaultStatNotice;
            GameRoot.PendingLoad = null;
            GameLaunch.ClearActive();
        }

        static IEnumerator LoadBoot()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        // ---- 她送你的：便條紙 ----

        [UnityTest, Timeout(300000)]
        public IEnumerator ThanksNote_AtThePlatform_Accept_PhoneShowsIt_OnceOnly_SurvivesSaveAndLoad()
        {
            Assert.IsTrue(CollectionContent.ActiveFor(State), "用的是真的內容");
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime, fromDay: 8, notFriday: true);
            int day = State.Clock.Day;
            SetHer(RelationshipStage.Chatting, 20, 8, 5);
            State.Story.AddMemory("badge_returned", day - 3);
            yield return StartDay(hers);
            State.Relationships.SetMood(Heroine, Mood.Neutral);

            var seen = new List<string>();
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out string why), why);
            yield return PlayToEnd(seen, "（收下）謝謝。……這是電車？");
            string all = string.Join("／", seen);
            StringAssert.Contains("員工證的事，一直想好好謝謝你", all, "開場她拿出便條紙：" + all);
            StringAssert.Contains("【選】（收下）謝謝。……這是電車？", all);
            Assert.IsTrue(State.Collection.Has("her_note_thanks"), "收進收藏");
            Assert.AreEqual(day, State.Collection.Record("her_note_thanks").day);
            Assert.AreEqual(string.Empty, KeepsakeRules.PendingHerGift(HerGiftContext.From(State, day + 1)), "有了結果就不會再來");
            Assert.IsTrue(State.Collection.MomentUsedOn(day), "今天這一段用掉了（一天最多一段）");

            yield return WaitUntil(() => CollectionTracker.LastNotice.Contains("便條紙"), "事件結束之後，提示「收藏多了一樣」", 15f);
            string page = Root.Phone.BuildKeepsakesText();
            StringAssert.Contains("【她送你的】1／8", page);
            StringAssert.Contains("一張便條紙：「謝謝。」" + CollectionPage.NewMark, page);
            File.WriteAllText(ResultPath("page-after-thanks-note.txt"), page, new UTF8Encoding(false));

            // 存檔再讀檔：還在
            SaveData saved = State.Capture();
            GameRoot.PendingLoad = saved;
            yield return LoadBoot();
            Assert.IsTrue(State.Collection.Has("her_note_thanks"), "讀檔之後還在");
            StringAssert.Contains("一張便條紙", Root.Phone.BuildKeepsakesText());
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ThanksNote_Decline_SheKeepsIt_AndItNeverComesBack()
        {
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime, fromDay: 8, notFriday: true);
            int day = State.Clock.Day;
            SetHer(RelationshipStage.Chatting, 20, 8, 5);
            State.Story.AddMemory("badge_returned", day - 3);
            RelationshipValues before = RelationshipValues.Of(State);
            yield return StartDay(hers);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            var seen = new List<string>();
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out string why), why);
            yield return PlayToEnd(seen, "那麼小的事，不用謝啦。");
            string all = string.Join("／", seen);
            StringAssert.Contains("當作提醒：有人幫過我。", all, "婉拒：她把便條紙收回去，說一句不讓你尷尬的話：" + all);
            Assert.IsTrue(State.Collection.IsDeclined("her_note_thanks"));
            Assert.IsFalse(State.Collection.Has("her_note_thanks"));
            Assert.AreEqual(string.Empty, KeepsakeRules.PendingHerGift(HerGiftContext.From(State, day + 5)), "不會再來");
            StringAssert.Contains("一張便條紙：「謝謝。」——你說不用了。她自己留著。", Root.Phone.BuildKeepsakesText());
            Assert.GreaterOrEqual(RelationshipValues.Of(State).Affection, before.Affection, "婉拒不扣任何數值");
        }

        // ---- 舊存檔：沒有 collection、protagonist 兩欄 ----

        [UnityTest, Timeout(300000)]
        public IEnumerator OldSave_WithoutTheTwoFields_LoadsEmpty_PlayOneDay_TheDayEndSaveHasBoth()
        {
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime, fromDay: 8, notFriday: true);
            int day = State.Clock.Day;
            SetHer(RelationshipStage.Chatting, 20, 8, 5);
            State.Story.AddMemory("badge_returned", day - 3);
            // 舊存檔（這兩欄加進來之前的格式）：把現在的狀態存成 JSON，拿掉兩欄
            string json = JsonUtility.ToJson(State.Capture());
            string old = System.Text.RegularExpressions.Regex.Replace(json, @",""collection"":\{.*?""seenDay"":-?\d+\}", string.Empty);
            old = System.Text.RegularExpressions.Regex.Replace(old, @",""protagonist"":\{""age"":\d+\}", string.Empty);
            Assert.IsFalse(old.Contains("\"collection\"") || old.Contains("\"protagonist\""), "做出來的是沒有那兩欄的舊存檔");
            GameRoot.PendingLoad = JsonUtility.FromJson<SaveData>(old);
            yield return LoadBoot();
            Assert.AreEqual(0, State.Collection.Records.Count, "讀進來是空的");
            Assert.AreEqual(ProtagonistSaveData.DefaultAge, State.Protagonist.Age);
            Assert.IsTrue(State.Story.HasMemory("badge_returned"), "其他欄位照舊讀進來");

            // 玩一天：月台聊天（她拿出便條紙、收下）→ 回家睡覺 → 當天總結（存檔：測試的暫存路徑）
            yield return StartDay(hers);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            var seen = new List<string>();
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out string why), why);
            yield return PlayToEnd(seen, "（收下）謝謝。……這是電車？");
            Assert.IsTrue(State.Collection.Has("her_note_thanks"));
            // 上車、到站、出站（選回家）、街上、電梯（電梯會花幾秒）、房間、睡覺：每一步之間等一下
            float deadline = Time.realtimeSinceStartup + 120f;
            while (Loop.Phase != CommutePhase.DaySummary && Time.realtimeSinceStartup < deadline)
            {
                yield return WaitForSwitch();
                if (View.IsChoosing)
                {
                    yield return null;
                    Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, 0)).Accepted); // 回家
                    continue;
                }
                if (State.ActiveEvent != null || Root.Dialogue.IsRunning)
                {
                    yield return PlayToEnd(seen);
                    continue;
                }
                Loop.SkipPhase();
                float until = Time.realtimeSinceStartup + 0.6f;
                while (Time.realtimeSinceStartup < until) yield return null;
            }
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase, "這一天結束了");
            Assert.IsTrue(File.Exists(_savePath), "一天結束時存了檔（測試的暫存路徑）");
            string saved = File.ReadAllText(_savePath);
            SaveData back = JsonUtility.FromJson<SaveData>(saved);
            StringAssert.Contains("\"collection\"", saved, "存回去：收藏那一欄在");
            StringAssert.Contains("\"protagonist\"", saved, "存回去：男主角那一欄在");
            Assert.IsTrue(back.collection.keepsakes.Any(k => k.id == "her_note_thanks"), "今天拿到的便條紙也在");
            Assert.AreEqual(ProtagonistSaveData.DefaultAge, back.protagonist.age);
            Assert.IsTrue(back.story.memories.Any(m => m.id == "badge_returned"), "其他欄位照舊");
        }

        // ---- 調整 3：開場不擠兩段 ----

        [UnityTest, Timeout(300000)]
        public IEnumerator OpeningIsNotCrowded_WhenYouOfferedYourSnack_HerGiftWaitsForTheNextChat()
        {
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime, fromDay: 8, notFriday: true);
            int day = State.Clock.Day;
            SetHer(RelationshipStage.Chatting, 20, 8, 5);
            State.Story.AddMemory("badge_returned", day - 3);
            State.Relationships.SetFlag(Heroine, EarlyLife.ItemFlagPrefix + "warmer_pack:" + (day - 1));
            Loop.EarlyForce = new CommuteLoop.EarlyForcing { Segment = string.Empty };
            yield return StartDay(hers);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            var seen = new List<string>();
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out string why), why);
            yield return PlayToEnd(seen, "（拿出來，問她要不要）");
            string all = string.Join("／", seen);
            StringAssert.Contains("暖暖包", all, "開場：問她要不要你帶的暖暖包：" + all);
            StringAssert.DoesNotContain("員工證的事", all, "同一次開場不再演她送你的那一段");
            Assert.IsTrue(State.Collection.Has("gave_warmer_pack"), "她收下了：收進「你送她的」");
            Assert.IsFalse(State.Collection.IsSettled("her_note_thanks"), "便條紙留到下一次聊天");
            StringAssert.Contains("站內買的暖暖包", Root.Phone.BuildKeepsakesText());

            // 下一次聊天（之後的平日、月台）：她拿出便條紙
            Loop.EarlyForce = null;
            DepartureData next = NextDaySheRides(DeparturePeriod.OnTime, fromDay: day + 1, notFriday: true);
            yield return StartDay(next);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            seen.Clear();
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out why), why);
            yield return PlayToEnd(seen, "（收下）謝謝。……這是電車？");
            StringAssert.Contains("員工證的事，一直想好好謝謝你", string.Join("／", seen));
            Assert.IsTrue(State.Collection.Has("her_note_thanks"));
        }

        // ---- 調整 2：數值變動的提示 ----

        [UnityTest, Timeout(300000)]
        public IEnumerator StatNotice_Off_EventEnd_Immediate()
        {
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime, fromDay: 8, notFriday: true);
            SetHer(RelationshipStage.Chatting, 20, 8, 5);
            CollectionMoments.Force = false; // 這一個只看提示
            yield return StartDay(hers);
            yield return null;

            // Off：不出
            CollectionSpec.StatNotice = StatNoticeMode.Off;
            int count = CollectionTracker.NoticeCount;
            State.Relationships.Apply(Heroine, new RelationshipDelta(familiarity: 3), ChangeSource.Dialogue, TestTag);
            yield return Frames(3);
            Assert.AreEqual(count, CollectionTracker.NoticeCount, "Off：數值變了也不出提示");

            // EventEnd：說話的時候不出，結束了才出
            CollectionSpec.StatNotice = StatNoticeMode.EventEnd;
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out string why), why);
            yield return WaitUntil(() => Root.Dialogue.IsRunning, "對話開始了", 5f);
            count = CollectionTracker.NoticeCount;
            State.Relationships.Apply(Heroine, new RelationshipDelta(trust: 1), ChangeSource.Dialogue, TestTag);
            yield return Frames(3);
            Assert.AreEqual(count, CollectionTracker.NoticeCount, "EventEnd：她說話的當下不跳");

            // Immediate：當下就出
            CollectionSpec.StatNotice = StatNoticeMode.Immediate;
            yield return Frames(3);
            Assert.AreEqual(count + 1, CollectionTracker.NoticeCount, "Immediate：變動的當下就出");
            StringAssert.Contains("信任 +1", CollectionTracker.LastNotice);
            Assert.IsTrue(State.ActiveEvent != null || Root.Dialogue.IsRunning, "還在說話");

            CollectionSpec.StatNotice = StatNoticeMode.EventEnd;
            count = CollectionTracker.NoticeCount;
            State.Relationships.Apply(Heroine, new RelationshipDelta(affection: 2), ChangeSource.Dialogue, TestTag);
            yield return Frames(3);
            Assert.AreEqual(count, CollectionTracker.NoticeCount, "EventEnd：還在說話");
            var seen = new List<string>();
            yield return PlayToEnd(seen);
            // 事件結束之後才出；畫面上剛好有別的提示時排在它後面（一次一行，不切掉別人的提示）
            yield return WaitUntil(() => CollectionTracker.NoticeCount > count, "EventEnd：事件結束之後出", 15f);
            Assert.AreEqual(count + 1, CollectionTracker.NoticeCount, "EventEnd：只出一次");
            StringAssert.StartsWith("這一次：", CollectionTracker.LastNotice);
            StringAssert.Contains("好感 +", CollectionTracker.LastNotice);
            Assert.IsFalse(CollectionTracker.LastNotice.Contains("\n"), "一行（提示那一格只有一行高）");
            Assert.AreEqual(CollectionTracker.LastNotice, View.Hint, "用現有的提示（畫面中間偏上的那一行）");
        }

        // ---- 「我們」頁、當天總結 ----

        [UnityTest, Timeout(300000)]
        public IEnumerator UsPage_StatusBlock_InThreeStages_AndTheSummaryLine()
        {
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime, fromDay: 20, notFriday: true);
            yield return StartDay(hers);
            yield return null;
            var dump = new StringBuilder();
            foreach ((RelationshipStage stage, int f, int a, int t) in new[] { (RelationshipStage.Chatting, 24, 9, 6), (RelationshipStage.Dating, 76, 51, 32), (RelationshipStage.Lovers, 92, 70, 48) })
            {
                SetHer(stage, f, a, t);
                yield return null;
                string us = Root.Phone.BuildUsText();
                StringAssert.Contains("【她和你】", us);
                StringAssert.Contains($"熟悉度 {f}", us);
                StringAssert.Contains($"好感 {a}", us);
                StringAssert.Contains($"信任 {t}", us);
                Assert.Less(us.IndexOf("【她和你】", System.StringComparison.Ordinal), us.IndexOf("【現在】", System.StringComparison.Ordinal), "數值那一塊在【現在】的上面");
                foreach (string word in new[] { "會答應", "就會答應", "解鎖", "攻略" }) StringAssert.DoesNotContain(word, us);
                if (stage != RelationshipStage.Lovers) StringAssert.Contains("說得出口", us);
                string next = us.Substring(us.IndexOf("【下一步】", System.StringComparison.Ordinal));
                int end = next.IndexOf("【", 1, System.StringComparison.Ordinal);
                if (end > 0) next = next.Substring(0, end);
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(next, "[0-9]"), "【下一步】照舊沒有數字：" + next);
                dump.AppendLine($"==== {stage}").AppendLine(us).AppendLine();
            }
            SetHer(RelationshipStage.Dating, 76, 51, 32);
            RelationshipValues? start = CollectionTracker.DayStart(State, Loop.Today);
            Assert.IsNotNull(start, "今天開始時的數值記下來了");
            string line = RelationshipSummary.Line(State, start);
            StringAssert.StartsWith("她：曖昧　熟悉度 76", line);
            dump.AppendLine("==== 當天總結那一行").AppendLine(line);
            File.WriteAllText(ResultPath("us-page-three-stages.txt"), dump.ToString(), new UTF8Encoding(false));
        }

        // ---- 讀本（平常不跑：照玩家的操作走一段，把畫面上的字記下來）----

        [UnityTest, Explicit("讀本：照玩家的操作走一段，逐字稿寫到 tools-collect1/results/readthrough-transcript.md"), Timeout(900000)]
        public IEnumerator Readthrough_ThanksNote_KeepAndMention_ThenTheDeclinePath()
        {
            var md = new StringBuilder("# 讀本的逐字稿（CollectionPlayTests.Readthrough；Boot 場景、真的流程、真的內容）\n\n");
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime, fromDay: 8, notFriday: true);
            int day = State.Clock.Day;
            SetHer(RelationshipStage.Chatting, 22, 9, 6);
            State.Story.AddMemory("badge_returned", day - 4);
            State.Story.Learn("works_product_planning", day - 6, LearnWays.Topic);
            md.AppendLine($"（測試直接設定：第 {day - 3} 天撿過她的員工證、早就知道她在文具公司做企劃；現在是聊得來。）\n");
            yield return StartDay(hers);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            var seen = new List<string>();
            CollectionTracker.Recent.Clear();
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out string why), why);
            yield return PlayToEnd(seen, "（收下）謝謝。……這是電車？");
            md.AppendLine($"## 第 {day + 1} 天　月台\n");
            foreach (string s in seen) md.AppendLine("- " + s);
            // 提示一次一行：收藏多了一樣、這一次的數值（畫面上有別的提示時排在它後面）
            float wait = Time.realtimeSinceStartup + 20f;
            while (CollectionTracker.Recent.Count < 2 && Time.realtimeSinceStartup < wait) yield return null;
            md.AppendLine($"\n畫面上的提示（一次一行，照順序）：{string.Join("／", CollectionTracker.Recent)}\n");
            md.AppendLine("### 手機・收藏\n```\n" + Root.Phone.BuildKeepsakesText() + "\n```\n");
            md.AppendLine("### 手機・我們（最上面那一塊）\n```\n" + Root.Phone.BuildUsStatusText() + "\n```\n");

            // 之後的平日：每天在月台遇到她，直到她提起那張便條紙（35% 的機會、拿到兩天以後）
            bool mentioned = false;
            int from = day + 1;
            for (int round = 0; round < 12 && !mentioned; round++)
            {
                DepartureData next = NextDaySheRides(DeparturePeriod.OnTime, fromDay: from, notFriday: true);
                int d = State.Clock.Day;
                from = d + 1;
                yield return StartDay(next);
                State.Relationships.SetMood(Heroine, Mood.Neutral);
                seen.Clear();
                Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out why), why);
                yield return PlayToEnd(seen);
                mentioned = seen.Any(s => s.Contains("那張便條紙"));
                md.AppendLine($"## 第 {d + 1} 天　月台{(mentioned ? "（她提起了便條紙）" : "（這一天沒有提）")}\n");
                foreach (string s in seen) md.AppendLine("- " + s);
                md.AppendLine();
            }

            // 婉拒的那一條路：重新開一局
            yield return LoadBoot();
            hers = NextDaySheRides(DeparturePeriod.OnTime, fromDay: 8, notFriday: true);
            day = State.Clock.Day;
            SetHer(RelationshipStage.Chatting, 22, 9, 6);
            State.Story.AddMemory("badge_returned", day - 4);
            yield return StartDay(hers);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            seen.Clear();
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out why), why);
            yield return PlayToEnd(seen, "那麼小的事，不用謝啦。");
            md.AppendLine($"## 婉拒的那一條路：第 {day + 1} 天　月台\n");
            foreach (string s in seen) md.AppendLine("- " + s);
            md.AppendLine("\n### 手機・收藏（她送你的那一組）\n```\n" + Root.Phone.BuildKeepsakesText() + "\n```\n");
            File.WriteAllText(ResultPath("readthrough-transcript.md"), md.ToString(), new UTF8Encoding(false));
            Assert.IsTrue(mentioned, "十二個平日之內，她提起了便條紙");
        }

        // ---- 小工具（照 ChapterPlayTests）----

        static string ResultPath(string name)
        {
            string folder = "E:/Dev/hb/tools-collect1/results";
            return Directory.Exists(folder) ? Path.Combine(folder, name) : Path.Combine(Application.temporaryCachePath, TestTag + name);
        }

        void SetHer(RelationshipStage stage, int familiarity, int affection, int trust)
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

        DepartureData NextDaySheRides(DeparturePeriod period, int fromDay, bool notFriday = false)
        {
            for (int day = fromDay; day < fromDay + 42; day++)
            {
                Weekday weekday = GameClock.WeekdayOf(day);
                if (weekday == Weekday.Saturday || weekday == Weekday.Sunday || (notFriday && weekday == Weekday.Friday)) continue;
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null || hers.period != period) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail("六週內找不到她搭這個時段的日子");
            return null;
        }

        IEnumerator StartDay(DepartureData departure)
        {
            if (Loop.Phase == CommutePhase.Off) Loop.Begin();
            Loop.AutoEventsEnabled = false;
            if (Loop.ChapterScenesForced == null) Loop.ChapterScenesForced = false;
            Loop.StartDay(departure.id);
            yield return WaitForSwitch();
        }

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        IEnumerator WaitUntil(System.Func<bool> condition, string what, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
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
                    if (View.Continue()) seen.Add((View.Speaker.Length > 0 ? View.Speaker + ": " : string.Empty) + line);
                }
            }
            Assert.Fail("對話卡住了：" + string.Join("／", seen));
        }

        /// <summary>一路走到事件結束：出現選項時，prefer 裡有的就選，沒有就選第一個能選的。</summary>
        IEnumerator PlayToEnd(List<string> seen, params string[] prefer)
        {
            for (int step = 0; step < 40; step++)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                if (!View.IsChoosing) break;
                List<string> options = View.Options.ToList();
                string pick = prefer.FirstOrDefault(p => options.Contains(p)) ?? options.Where((o, i) => View.IsOptionEnabled(i)).First();
                seen.Add("【選】" + pick);
                yield return null;
                Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, options.IndexOf(pick))).Accepted);
            }
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "事件結束了");
        }
    }
}
