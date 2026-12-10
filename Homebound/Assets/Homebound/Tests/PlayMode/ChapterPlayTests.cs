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
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Phone;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 【自動測試】第八批 thread（把現有的東西串成「章」）：Boot 場景、真的流程、真的內容（Resources 裡的「她的事」和 Chapters.yarn）。
    /// <list type="bullet">
    /// <item>從認得臉走到點頭之交：那一刻不播；那一天睡覺的時候播一次（畫面暗下來、章的標題、你心裡的話），旗標記下；隔天不重播；存檔再讀檔之後章和旗標都在。</item>
    /// <item>開新遊戲的第一天：選班次之前播序章，播完選單回來。</item>
    /// <item>這個功能之前的舊存檔、從標題「繼續遊戲」：之前的章不補播，只補現在這一章一次（不說「那天晚上」）。</item>
    /// <item>手機「我們」那一頁在三個階段的文字、當天總結多的那一段。</item>
    /// <item>告白那一章：播完才結束這一天，好結局的畫面在那之後（不疊在一起）。</item>
    /// <item>同一天跨過兩個階段：那一晚兩章照順序播，第二章不再說一次「那天晚上」。</item>
    /// <item>播不了的時候（VR、測試只看流程）：只記旗標，這一天照常結束。</item>
    /// </list>
    /// 自動事件一律關著（不靠骰子），要看過場的測試用 <see cref="CommuteLoop.ChapterScenesForced"/>。
    /// </summary>
    public class ChapterPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string TestTag = "【自動測試】";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, TestTag + "chapters_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = null;   // 真的內容：照遊戲平常的方式讀 Resources
            StoryContent.TextSourceForTests = null;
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

        // ---- 從認得臉走到點頭之交 ----

        [UnityTest, Timeout(300000)]
        public IEnumerator Greet_TheChapterPlaysOnceAtBedtime_FlagSaved_NoReplay_SurvivesSaveAndLoad()
        {
            Assert.IsTrue(State.Story.RequirementsActive, "用的是真的內容");
            // 星期一到星期四（隔天還是平日，不是星期六）
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime, fromDay: 1, notFriday: true);
            int day = State.Clock.Day;
            yield return StartDay(hers);

            // 月台巧遇：打招呼 → 點頭之交
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out string why), why);
            var seen = new List<string>();
            yield return PlayToEnd(seen, "（點頭）你好。");
            Assert.AreEqual(RelationshipStage.Acquaintance, Her.stage, "月台上打了招呼：點頭之交");

            // 那一刻不播：記下「這一章還沒播」和那一天
            Assert.IsFalse(Loop.ChapterSceneActive, "階段前進的那一刻不插進來（事件剛結束、還在月台上）");
            Assert.AreEqual(1, Loop.PendingChapters.Count);
            Assert.AreEqual((1, day, "platform"), (Loop.PendingChapters[0].Index, Loop.PendingChapters[0].Day, Loop.PendingChapters[0].Where));
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, StoryChapters.DayFlag(1, day)), "跨進這一章的那一天（走過的路用）");
            Assert.IsFalse(State.Relationships.HasFlag(Heroine, StoryChapters.SeenFlag(1)));
            string us = Root.Phone.BuildUsText();
            StringAssert.Contains("第一章〈你好〉", us, "手機的「我們」已經是第一章");
            StringAssert.Contains("第一次打招呼", us);

            // 一路回家：搭車、下車、出站、街上、電梯，過場都不會插進來
            bool sceneOnTheWay = false;
            yield return GoHome(() => sceneOnTheWay |= Loop.ChapterSceneActive);
            Assert.IsFalse(sceneOnTheWay, "回家的路上不播");
            Assert.AreEqual(CommutePhase.Room, Loop.Phase);

            // 睡覺：先播過場，播完才結束這一天
            yield return Press("睡覺");
            Assert.IsTrue(Loop.ChapterSceneActive, "對準床按 E：先播這一章的過場");
            Assert.AreEqual(ChapterSceneEvent.EventId, State.ActiveEvent?.EventId);
            Assert.AreEqual(CommutePhase.Room, Loop.Phase, "播完之前還沒結束這一天");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, StoryChapters.SeenFlag(1)), "開始播的那一刻就記下看過了（一章只播一次）");
            Assert.AreEqual(0, Loop.PendingChapters.Count);
            yield return WaitUntil(() => View.IsShowingLine, "暗下來之後出現第一句", 10f);
            Assert.AreEqual(1f, Loop.ChapterScene.Curtain, 0.01f, "畫面暗下來了");
            Assert.AreEqual("第一章", Loop.ChapterScene.Shown.Number);
            Assert.AreEqual(ChapterSceneEvent.FramingNight, Loop.ChapterFraming);
            Assert.AreEqual("platform", Loop.ChapterWhere);
            List<string> lines = new List<string>();
            yield return ContinueAll(lines);
            Assert.That(lines.Count, Is.InRange(2, 4), "兩到四句：" + string.Join("／", lines));
            Assert.IsTrue(lines.Any(l => l.Contains("月台上的那一聲")), "在月台上打的招呼（照跨進來的地方換說法）：" + string.Join("／", lines));

            // 亮回來 → 這一天結束（存檔、總結）
            yield return WaitUntil(() => Loop.Phase == CommutePhase.DaySummary, "過場播完接著結束這一天", 10f);
            Assert.IsFalse(Loop.ChapterSceneActive);
            Assert.IsNull(State.ActiveEvent);
            Assert.IsFalse(State.Events.History.Any(r => r.eventId == ChapterSceneEvent.EventId), "過場不算今天發生的事件");
            StringAssert.Contains("今天發生的事件：1 個", Loop.Summary, "只有月台巧遇");
            StringAssert.Contains("〈第一章　你好〉　下一步：", Loop.Summary, "當天總結多了章的那一段");
            StringAssert.Contains("今天收入 +", Loop.Summary, "原本的幾行照舊");
            Assert.IsTrue(Loop.LastSaveSucceeded);
            SaveData saved = SaveSlot.Read(out string readWhy);
            Assert.IsNotNull(saved, readWhy);
            List<string> savedFlags = saved.relationships.First(r => r.characterId == Heroine).flags;
            CollectionAssert.Contains(savedFlags, StoryChapters.SeenFlag(1), "看過的旗標存進存檔");
            CollectionAssert.Contains(savedFlags, StoryChapters.DayFlag(1, day));

            // 隔天：同一章不重播
            Loop.ContinueToNextDay();
            yield return null;
            DepartureData next = NextDaySheRides(DeparturePeriod.OnTime, fromDay: State.Clock.Day, notFriday: true);
            yield return StartDay(next);
            bool replayed = false;
            yield return GoHome(() => replayed |= Loop.ChapterSceneActive);
            yield return Press("睡覺");
            replayed |= Loop.ChapterSceneActive;
            yield return WaitUntil(() => Loop.Phase == CommutePhase.DaySummary, "沒有新的章：直接結束這一天", 5f);
            Assert.IsFalse(replayed, "再進同一階不重播");
            StringAssert.Contains("〈第一章　你好〉", Loop.Summary);

            // 讀檔：章和旗標都在，不重播
            SaveData again = SaveSlot.Read(out readWhy);
            Assert.IsNotNull(again, readWhy);
            GameRoot.PendingLoad = again;
            yield return LoadBoot();
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.ChapterScenesForced = true;
            yield return null;
            yield return null;
            Assert.AreEqual(RelationshipStage.Acquaintance, Her.stage);
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, StoryChapters.SeenFlag(1)), "讀檔之後旗標還在");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, StoryChapters.DayFlag(1, day)));
            Assert.IsFalse(Loop.ChapterSceneActive, "讀檔之後不重播");
            Assert.IsTrue(View.IsChoosing, "選班次的選單照常出現");
            us = Root.Phone.BuildUsText();
            StringAssert.Contains("第一章〈你好〉", us);
            StringAssert.Contains($"第 {day + 1} 天", us, "走過的路寫著打招呼的那一天");
        }

        // ---- 序章 ----

        [UnityTest, Timeout(120000)]
        public IEnumerator NewGame_ThePrologue_PlaysBeforeTheDepartureMenu_ThenTheMenuComesBack()
        {
            Assert.AreEqual(0, State.Clock.Day, "新遊戲的第一天");
            Assert.IsFalse(SaveSlot.Exists, "沒有存檔可以繼續");
            Loop.ChapterScenesForced = true;
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            yield return null;
            yield return null;
            Assert.IsTrue(Loop.ChapterSceneActive, "第一天、選班次之前：序章");
            Assert.AreEqual("序章", Loop.ChapterScene.Shown.Number);
            Assert.AreEqual(ChapterSceneEvent.FramingStart, Loop.ChapterScene.CurrentFraming);
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            Assert.IsFalse(View.IsChoosing, "選班次的選單先收起來");
            Assert.IsEmpty(Root.Phone.Banner(), "選班次畫面上的那一行也先收起來");
            yield return WaitUntil(() => View.IsShowingLine, "序章的第一句", 10f);
            var lines = new List<string>();
            yield return ContinueAll(lines);
            Assert.That(lines.Count, Is.InRange(3, 5), "三到五句：" + string.Join("／", lines));
            string all = string.Join("", lines);
            foreach (string must in new[] { "你", "公司站", "六點四十", "同一扇門", "靠窗" }) StringAssert.Contains(must, all, "序章交代的事：" + must);
            yield return WaitUntil(() => !Loop.ChapterSceneActive && View.IsChoosing, "播完之後選班次的選單回來", 10f);
            Assert.IsTrue(View.Options.Any(o => o.Contains("發車")), "是選班次的選單：" + string.Join("／", View.Options));
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, StoryChapters.SeenFlag(0)));
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            Assert.IsFalse(State.Events.History.Any(r => r.eventId == ChapterSceneEvent.EventId), "序章不算今天發生的事件");

            // 選了班次照常出發
            int index = View.Options.ToList().FindIndex(o => o.Contains("發車"));
            yield return null;
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, index)).Accepted);
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase);
        }

        // ---- 同一天跨過兩個階段 ----

        [UnityTest, Timeout(300000)]
        public IEnumerator TwoStepsInOneDay_BothChaptersPlayThatNight_InOrder_TheSecondDoesNotSayThatNightAgain()
        {
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime, fromDay: 1, notFriday: true);
            yield return StartDay(hers);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            // 打招呼、聊開都經過同意閘門（除錯面板開事件的同一種方式；兩個都在同一天）
            EventSession session = State.BeginEvent(new EventDefinition { id = TestTag + "two_steps", characterId = Heroine, requiresCharacterPresent = false }, Loop.Today);
            Assert.IsTrue(session.Ask("greet").IsAccepted);
            Assert.IsTrue(session.Ask("talk").IsAccepted);
            session.End();
            Assert.AreEqual(RelationshipStage.Chatting, Her.stage);
            CollectionAssert.AreEqual(new[] { 1, 2 }, Loop.PendingChapters.Select(p => p.Index).ToArray(), "兩章都排進今晚");

            yield return GoHome(null);
            yield return Press("睡覺");
            Assert.IsTrue(Loop.ChapterSceneActive);
            Assert.AreEqual(2, Loop.ChapterScene.Entries.Count, "一章接一章");
            Assert.AreEqual((ChapterSceneEvent.FramingNight, ChapterSceneEvent.FramingMore),
                (Loop.ChapterScene.Entries[0].Framing, Loop.ChapterScene.Entries[1].Framing));

            // 一句一句按繼續，記下每一句是哪一章的時候說的
            var lines = new List<(string chapter, string line)>();
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Loop.ChapterSceneActive && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (!View.IsShowingLine) continue;
                string number = Loop.ChapterScene != null && Loop.ChapterScene.Shown != null ? Loop.ChapterScene.Shown.Number : "?";
                string text = View.Text;
                if (View.Continue()) lines.Add((number, text));
            }
            Assert.IsFalse(Loop.ChapterSceneActive, "兩章播得完：" + string.Join("／", lines.Select(l => l.chapter + "：" + l.line)));
            List<string> first = lines.Where(l => l.chapter == "第一章").Select(l => l.line).ToList();
            List<string> second = lines.Where(l => l.chapter == "第二章").Select(l => l.line).ToList();
            Assert.That(first.Count, Is.InRange(2, 4), "第一章：" + string.Join("／", first));
            Assert.That(second.Count, Is.InRange(2, 5), "第二章：" + string.Join("／", second));
            Assert.Less(lines.FindIndex(l => l.chapter == "第一章"), lines.FindIndex(l => l.chapter == "第二章"), "照順序");
            Assert.IsTrue(first.Any(l => l.Contains("那天晚上")), "第一段說「那天晚上」：" + string.Join("／", first));
            Assert.IsFalse(second.Any(l => l.Contains("那天晚上")), "第二段不再說一次「那天晚上」：" + string.Join("／", second));
            yield return WaitUntil(() => Loop.Phase == CommutePhase.DaySummary, "兩章都播完才結束這一天", 10f);
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, StoryChapters.SeenFlag(1)) && State.Relationships.HasFlag(Heroine, StoryChapters.SeenFlag(2)));
            StringAssert.Contains("〈第二章　下次再聊〉", Loop.Summary, "總結寫的是現在這一章");
        }

        // ---- 讀這個功能之前的舊存檔 ----

        [UnityTest, Timeout(180000)]
        public IEnumerator OldSave_ContinueFromTheTitle_OnlyTheCurrentChapterIsReplayed_Once()
        {
            // 這個功能之前的存檔：已經是朋友，沒有任何章的旗標
            SetHer(RelationshipStage.Friends, 30, 12, 6);
            State.Clock.Set(23, CommuteLoop.NextDayStartMinute);
            SaveData old = State.Capture();
            Assert.IsFalse(old.relationships.First(r => r.characterId == Heroine).flags.Any(f => f.StartsWith("chapter_")), "舊的存檔沒有章的旗標");

            // 從標題選「繼續遊戲」：讀存檔、從存檔的那一天開始（GameLaunch.ContinueGame 做的那兩件事，不真的換場景）
            GameRoot.PendingLoad = old;
            GameLaunch.Request(new LaunchRequest { Mode = LaunchMode.Commute, NewGame = false });
            yield return LoadBoot();
            Assert.IsTrue(Root.LoadedFromSave);
            yield return WaitUntil(() => Loop.ChapterSceneActive, "選班次之前，補播現在這一章", 10f);
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            Assert.AreEqual(1, Loop.ChapterScene.Entries.Count, "只補現在這一章");
            Assert.AreEqual("第三章", Loop.ChapterScene.Shown.Number);
            Assert.AreEqual(ChapterSceneEvent.FramingReplay, Loop.ChapterScene.CurrentFraming);
            for (int i = 0; i <= 3; i++) Assert.IsTrue(State.Relationships.HasFlag(Heroine, StoryChapters.SeenFlag(i)), $"第 {i} 章記成看過（之前的章不補播）");
            Assert.IsFalse(State.Relationships.HasFlag(Heroine, StoryChapters.SeenFlag(4)));
            yield return WaitUntil(() => View.IsShowingLine, "補播的第一句", 10f);
            var lines = new List<string>();
            yield return ContinueAll(lines);
            Assert.IsTrue(lines.Any(l => l.Contains("交換了聯絡方式之後")), "補播的開頭：" + string.Join("／", lines));
            Assert.IsFalse(lines.Any(l => l.Contains("那天晚上")), "補播不說「那天晚上」：" + string.Join("／", lines));
            yield return WaitUntil(() => !Loop.ChapterSceneActive && View.IsChoosing, "播完之後選班次的選單回來", 10f);
            Assert.IsTrue(View.Options.Any(o => o.Contains("發車")), "是選班次的選單：" + string.Join("／", View.Options));
        }

        // ---- 手機「我們」、當天總結 ----

        [UnityTest, Timeout(120000)]
        public IEnumerator Phone_UsPage_AtThreeStages_TheChapter_TheRoad_TheNextStep_InWords()
        {
            Assert.AreEqual(PhoneView.Page.Us, Root.Phone.CurrentPage, "手機打開先看到「我們」");
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            yield return null;

            // 聊得來：知道的事還少
            SetHer(RelationshipStage.Chatting, 8, 4, 0);
            State.Relationships.SetFlag(Heroine, StoryChapters.DayFlag(1, 2));
            State.Story.AddMemory("first_talk", 6);
            string text = Root.Phone.BuildUsText();
            StringAssert.StartsWith("第二章〈下次再聊〉", text);
            StringAssert.Contains("她：聊得來", text);
            StringAssert.Contains("【走過的路】", text);
            StringAssert.Contains("第 3 天（第 1 週星期三）　第一次打招呼", text);
            StringAssert.Contains("第 7 天（第 1 週星期日）　第一次聊開", text);
            StringAssert.Contains("【下一步】", text);
            AssertNextStepInWords(text);
            StringAssert.Contains("【最近的回憶】", text);
            StringAssert.Contains("第一次聊開", text);

            // 朋友：第一次約會的提示
            SetHer(RelationshipStage.Friends, 30, 12, 6);
            text = Root.Phone.BuildUsText();
            StringAssert.StartsWith("第三章〈一則訊息〉", text);
            StringAssert.Contains("・交換了聯絡方式", text, "沒有紀錄的那一階：只寫那一句、不寫日子");
            AssertNextStepInWords(text);
            StringAssert.Contains("約", NextStepSection(text), "朋友的下一步是約她");

            // 曖昧：告白缺什麼（真的資料：知道的事還不夠）
            SetHer(RelationshipStage.Dating, 40, 30, 15);
            State.Story.BeginDate("cafe", 30);
            State.Story.FinishDate();
            text = Root.Phone.BuildUsText();
            StringAssert.StartsWith("第四章〈下車之後〉", text);
            StringAssert.Contains("第一次約會（咖啡廳）", text);
            AssertNextStepInWords(text);
            StringAssert.Contains(StoryChapters.NextStepLines(State, Loop.Today >= 0 ? Loop.Today : State.Clock.Day)[0], text);

            // 當天總結多的那一段和手機是同一句
            StringAssert.StartsWith("〈第四章　下車之後〉　下一步：", Loop.ChapterSummaryLine());
        }

        // ---- 告白那一章和好結局 ----

        [UnityTest, Timeout(300000)]
        public IEnumerator Confession_TheChapterPlaysBeforeTheGoodEnding_NotOnTopOfIt()
        {
            // 期限那一天（第 12 週星期五）：曖昧，條件拿掉（這一局看的是過場和結局的順序，不是條件）
            int deadline = State.Route.Settings.DeadlineDay;
            State.Clock.Set(deadline, CommuteLoop.NextDayStartMinute);
            SetHer(RelationshipStage.Dating, 60, 70, 50);
            MilestoneRequirement req = State.Story.Rules.Requirement("confess");
            req.facts = 0;
            req.deepFacts = 0;
            req.memories = 0;
            req.unforgettable = 0;
            yield return StartDay(Loop.Timetable.Departures[0]);
            State.Relationships.SetMood(Heroine, Mood.Happy);

            // 告白（照樣經過同意閘門：除錯面板用的同一種開法）
            EventSession session = State.BeginEvent(new EventDefinition { id = TestTag + "confess", characterId = Heroine, requiresCharacterPresent = false }, deadline);
            ConsentResolution answer = session.Ask("confess");
            session.End();
            Assert.IsTrue(answer.IsAccepted, "她答應了：" + answer.Outcome);
            Assert.AreEqual(RelationshipStage.Lovers, Her.stage);
            Assert.AreEqual(5, Loop.PendingChapters.Single().Index);

            yield return GoHome(null);
            yield return Press("睡覺");
            Assert.IsTrue(Loop.ChapterSceneActive);
            Assert.AreEqual(Ending.None, Loop.EndingOnScreen, "過場播的時候還沒有結局的畫面");
            yield return WaitUntil(() => View.IsShowingLine, "第五章的第一句", 10f);
            Assert.AreEqual("第五章", Loop.ChapterScene.Shown.Number);
            var lines = new List<string>();
            yield return ContinueAll(lines);
            yield return WaitUntil(() => Loop.Phase == CommutePhase.DaySummary, "播完才結束這一天", 10f);
            Assert.IsFalse(Loop.ChapterSceneActive, "結局的畫面出來的時候過場已經結束了");
            Assert.AreEqual(Ending.Good, Loop.EndingOnScreen, "期限那一天是戀人：好結局（在過場之後）");
            Loop.DismissEnding();
            StringAssert.Contains("〈第五章　回家的路〉　下一步：", Loop.Summary);
        }

        // ---- 播不了的時候 ----

        [UnityTest, Timeout(300000)]
        public IEnumerator ScenesOff_LikeVr_OnlyTheFlagIsRecorded_AndTheDayEndsAsBefore()
        {
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime, fromDay: 1);
            yield return StartDay(hers);
            Loop.ChapterScenesForced = false;
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out string why), why);
            yield return PlayToEnd(new List<string>(), "（點頭）你好。");
            Assert.AreEqual(RelationshipStage.Acquaintance, Her.stage);
            yield return GoHome(null);
            yield return Press("睡覺");
            Assert.IsFalse(Loop.ChapterSceneActive, "播不了：不播");
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase, "這一天照常結束");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, StoryChapters.SeenFlag(1)), "只記旗標（之後不補播）");
            StringAssert.Contains("〈第一章　你好〉", Loop.Summary);
        }

        // ---- 工具 ----

        static void AssertNextStepInWords(string text)
        {
            string next = NextStepSection(text);
            Assert.IsNotEmpty(next, "要有下一步：" + text);
            Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(next, "[0-9]"), "下一步全部用字，不用數字：" + next);
            foreach (string word in new[] { "好感", "信任", "熟悉度" }) Assert.IsFalse(next.Contains(word), $"下一步不出現「{word}」：{next}");
        }

        /// <summary>「【下一步】」那一段（到下一個【】為止）。</summary>
        static string NextStepSection(string text)
        {
            int start = text.IndexOf("【下一步】", System.StringComparison.Ordinal);
            if (start < 0) return string.Empty;
            int end = text.IndexOf("【", start + 1, System.StringComparison.Ordinal);
            return end < 0 ? text.Substring(start + 5) : text.Substring(start + 5, end - start - 5);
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

        /// <summary>從 fromDay 往後找她搭這個時段的平日（notFriday：不要星期五——隔天是星期六），把時鐘設到那一天。</summary>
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

        /// <summary>搭這一班：自動事件關著（不靠骰子），過場照樣播。</summary>
        IEnumerator StartDay(DepartureData departure)
        {
            if (Loop.Phase == CommutePhase.Off) Loop.Begin();
            Loop.AutoEventsEnabled = false;
            if (Loop.ChapterScenesForced == null) Loop.ChapterScenesForced = true;
            Loop.StartDay(departure.id);
            yield return WaitForSwitch();
        }

        /// <summary>上車、坐到住家站、下車、出站（有「回家／去百貨」的選單就選回家）、街上、電梯，到你的住處。每一步都看一次 check。</summary>
        IEnumerator GoHome(System.Action check)
        {
            check?.Invoke();
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            check?.Invoke();
            yield return Press("上車");
            check?.Invoke();
            Loop.AdvanceMinutes(24 * 60);
            check?.Invoke();
            yield return Press("下車");
            check?.Invoke();
            yield return Press("出站");
            if (View.IsChoosing && View.Options.Contains(FlowTexts.ExitGoHome))
            {
                yield return null;
                Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, View.Options.ToList().IndexOf(FlowTexts.ExitGoHome))).Accepted);
                yield return WaitForSwitch();
            }
            check?.Invoke();
            Assert.AreEqual(CommutePhase.Street, Loop.Phase);
            yield return Press("回家");
            check?.Invoke();
            Loop.SkipPhase(); // 按 5 樓
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Room && !Root.Locations.IsTransitioning, "到你的住處", 10f);
            check?.Invoke();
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

        IEnumerator WaitUntil(System.Func<bool> condition, string what, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        /// <summary>一句一句按「繼續」，直到這一段對話說完（過場沒有選項）。</summary>
        IEnumerator ContinueAll(List<string> seen)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                Assert.IsFalse(View.IsChoosing, "過場沒有選項：" + string.Join("／", View.Options));
                if (View.IsShowingLine)
                {
                    string line = View.Text;
                    Assert.IsEmpty(View.Speaker, "過場只有旁白和你心裡的話：" + line);
                    if (View.Continue()) seen.Add(line);
                    continue;
                }
                if (!Root.Dialogue.IsRunning) yield break;
            }
            Assert.Fail("過場的台詞卡住了：" + string.Join("／", seen));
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
            Assert.Fail("對話卡住了：" + string.Join("／", seen));
        }

        /// <summary>一路走到事件結束：出現選項時，prefer 裡有的就選，沒有就選第一個。</summary>
        IEnumerator PlayToEnd(List<string> seen, params string[] prefer)
        {
            for (int step = 0; step < 40; step++)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                if (!View.IsChoosing) break;
                List<string> options = View.Options.ToList();
                string pick = prefer.FirstOrDefault(p => options.Contains(p)) ?? options[0];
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
