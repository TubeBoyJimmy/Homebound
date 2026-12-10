using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
    /// 第八批「一天連得起來」：真的 Boot 場景、真的通勤流程，加上一套很小的假「她的事」（<see cref="Fixture"/>；對話節點在 Dialogue/Fixture_Story.yarn）。
    /// 選班次（上面寫收入、錢包）→ 月台選一個話題 → 知道一件事 → 車上約她 → 咖啡廳：做「幫她點」、用上那件事 → 離開時評分、留下回憶 →
    /// 道別時你心裡的那一句話（告白還不能開口）→ 手機的筆記本和相簿看得到 → 當天總結有收支。另外：車上聊天、資料壞掉時照樣開機。
    /// </summary>
    public class StoryDayPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string AskFirstDate = "車站前那家咖啡廳好像開到很晚。下車之後，要不要一起去坐一下？";
        const string GoodbyeDating = "路上小心。車上見。";
        const string Cocoa = "fixture_likes_cocoa";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _savePath;

        /// <summary>【自動測試】三件事、三個話題、一段隨便聊聊、咖啡廳（幫她點的「記得」選項）、咖啡廳的兩筆回憶。</summary>
        public static StoryCatalog Fixture()
        {
            const string tag = "【自動測試】";
            FactData Fact(string id, string category, string note) => new FactData
            {
                id = id, category = category, depth = 1, minStage = 1, note = tag + note, learn = new List<string> { "topic", "date" },
            };
            TopicData Topic(string id, string fact, string prompt) => new TopicData
            {
                id = id, prompt = tag + prompt, fact = fact, minStage = 1, where = new List<string> { "platform", "train", "date" },
                node = "Fixture_Topic_" + id,
            };
            var data = new StoryContentData
            {
                facts = new FactsFile { version = 1, facts = { Fact(Cocoa, "Like", "最喜歡熱可可"), Fact("fixture_works_planning", "Daily", "在公司做企劃"), Fact("fixture_likes_window", "Like", "喜歡靠窗") } },
                topics = new TopicsFile { version = 1, topics = { Topic("ask_drink", Cocoa, "你平常都喝什麼？"), Topic("ask_work", "fixture_works_planning", "你做什麼工作？"), Topic("ask_window", "fixture_likes_window", "你喜歡坐哪裡？") } },
                smallTalk = new SmallTalkFile { version = 1, lines = { new SmallTalkData { id = "weather", minStage = 1, where = { "platform", "train", "date" }, node = "Fixture_SmallTalk_weather" } } },
                venues = new VenuesFile
                {
                    version = 1,
                    venues =
                    {
                        new VenueData
                        {
                            id = "cafe", name = tag + "咖啡廳", cost = 1600, afterWork = true, saturday = true,
                            fit = { new FitData { fact = "fixture_likes_window", score = 1 } },
                            activities =
                            {
                                new ActivityData { id = "order_for_her", name = tag + "幫她點", cost = 0, reveals = "", node = "Fixture_Act_cafe_order_for_her" },
                                new ActivityData { id = "barista_for_her", name = tag + "你沖給她", cost = 0, reveals = "", node = "" },
                            },
                        },
                    },
                },
                memories = new MemoriesFile
                {
                    version = 1,
                    memories =
                    {
                        new MemoryData { id = "first_cafe", kind = "FirstVisit", venue = "cafe", title = tag + "第一次一起去咖啡廳", text = tag + "她雙手捧著杯子。", callbackNode = "Fixture_Callback_first_cafe" },
                        new MemoryData { id = "unforgettable_cafe", kind = "Unforgettable", venue = "cafe", title = tag + "難忘的咖啡廳", text = tag + "那天她一直在笑。", callbackNode = "" },
                    },
                },
            };
            return new StoryCatalog(data);
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】story_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = Fixture();
            yield return LoadBoot();
        }

        static IEnumerator LoadBoot()
        {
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
            StoryContent.Override = StoryCatalog.Empty;
            StoryContent.TextSourceForTests = null;
        }

        // ---- 一天連得起來 ----

        [UnityTest]
        public IEnumerator OneDay_Topic_Learn_CafeDate_Use_ScoreAndMemory_Phone_Summary()
        {
            Assert.IsNotNull(Root.Content.FindLocation(CommuteLoop.CafeId), "內容清單裡要有咖啡廳");
            Assert.IsTrue(State.Story.RequirementsActive, "用的是測試的假資料");
            var seen = new List<string>();
            SetHer(RelationshipStage.Friends, 15, 12);
            // 第八批 W4-H：第一次約會多了「知道她幾件事」的條件；這個測試看的是一天的流程，不是那個條件。
            State.Story.Rules.Requirement("first_date").facts = 0;
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            int day = State.Clock.Day;
            int moneyAtStart = State.Story.Money;

            // 選班次：選項上寫收入，提示寫錢包
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            yield return null;
            Assert.IsTrue(View.IsChoosing, "選班次的選單");
            StringAssert.Contains("錢包 " + CommuteLoop.Yen(moneyAtStart), Loop.LastMessage);
            string label = View.Options.First(o => o.Contains(GameClock.Format(hers.departureMinute) + " 發車"));
            StringAssert.Contains("可以花的錢 +" + CommuteLoop.Yen(State.Story.Rules.incomeOnTime), label, "選項上寫這一班能多多少可以花的錢");
            yield return null;
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, View.Options.ToList().IndexOf(label))).Accepted);
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase);
            State.Relationships.SetMood(Heroine, Mood.Neutral);

            // 月台：選一個話題 → 知道一件事
            StartEvent(E10PlatformMeet.EventId);
            yield return PlayDialogue(seen, "【自動測試】你平常都喝什麼？", "辛苦了，回家好好休息。");
            Assert.IsTrue(State.Story.Knows(Cocoa), "聊完話題知道了她的事。看過的台詞：" + string.Join("／", seen));
            Assert.AreEqual("topic", State.Story.KnownFacts.First(f => f.id == Cocoa).via, "從話題知道的");
            Assert.IsTrue(seen.Any(l => l.Contains("熱可可")), "跳到話題的節點、聊完回到月台的對話");

            // 車上約她 → 下車 → 咖啡廳
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            StartEvent(E11AfterWorkInvite.EventId);
            yield return PlayDialogue(seen, AskFirstDate);
            Assert.AreEqual(CommuteLoop.CafeId, State.Company.Current.DestinationId);
            Loop.AdvanceMinutes(24 * 60);
            yield return Press("下車");
            yield return Press("出站");
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase);
            Assert.IsNotNull(State.Story.CurrentDate, "到了就是一次約會");
            Assert.AreEqual(moneyAtStart - 1600, State.Story.Money, "付了咖啡廳的錢");

            // 坐下：幫她點（記得的選項：用上那件事）→ 約會時再聊一個話題 → 第一次的咖啡廳
            int affection = Her.affection;
            SeatSpot mine = Root.Location.GetComponentsInChildren<SeatSpot>().First(s => s.name == CommuteLoop.CafePlayerSeatName);
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(mine)).Accepted);
            yield return WaitForEvent(E12CafeDate.EventId);
            CollectionAssert.Contains(State.Story.CurrentDate.Activities, "order_for_her", "坐下就是「幫她點」");
            yield return ContinueUntilChoiceOrEnd(seen);
            CollectionAssert.Contains(View.Options, "【自動測試】熱可可，對吧？", "知道的事才有「記得」的選項");
            yield return Choose("【自動測試】熱可可，對吧？");
            yield return ContinueUntilChoiceOrEnd(seen);
            const string window = "【自動測試】你喜歡坐哪裡？";
            CollectionAssert.Contains(View.Options, window, "約會時也可以選話題");
            Assert.AreEqual("只是隨便聊聊。", View.Options.Last(), "「只是隨便聊聊」在最後");
            yield return PlayDialogue(seen, window, "我也是第一次來。", "是好的不一樣嗎？");
            Assert.AreEqual(1, State.Story.UsesOf(Cocoa), "用上了那件事");
            Assert.Greater(Her.affection, affection, "第一次用上：好感照深淺加");

            // 離開：約會結束、評分、回憶
            yield return Press("離開");
            DateScore score = State.Story.LastDate;
            Assert.IsNotNull(score, "離開時約會結束、評分");
            Assert.Greater(score.PointsOf("用上知道的事"), 0, score.Describe());
            CollectionAssert.Contains(score.NewMemories, "first_cafe");
            Assert.IsTrue(State.Story.HasMemory("first_cafe"));
            StringAssert.Contains(Loop.DateResultLine(score), Loop.LastMessage, "畫面上說了約會的結果");

            // 道別：告白還不能開口（她的事知道得不夠）→ 你心裡的一句話；道別
            yield return WaitForEvent(E9Farewell.EventId);
            Assert.AreEqual(RelationshipStage.Dating, Her.stage, "第一次約會的里程碑：曖昧");
            yield return PlayDialogue(seen, GoodbyeDating);
            // 「還缺：對她的了解」的那一句有三種寫法，照日子輪流（day_variant；對話第二輪改的）：三種都算，別的原因（回憶、好感、信任）的句子不算
            string[] needToKnowHer = { "還想再多了解她一點", "我知道的，還太少", "她心裡還有很多話，我還沒聽她說過" };
            Assert.IsTrue(seen.Any(l => needToKnowHer.Any(l.Contains)), "告白的選項不出現，改成你心裡的那一句話（缺的是對她的了解）：" + string.Join("／", seen));
            Assert.IsFalse(State.Consent.Log.Any(r => r.RequestId == "confess"), "告白沒有被問（不是被拒絕）");

            // 手機的筆記本和相簿
            Root.Phone.ShowPage(PhoneView.Page.Notebook);
            string notebook = Root.Phone.BuildNotebookText();
            StringAssert.Contains("【自動測試】最喜歡熱可可", notebook);
            StringAssert.Contains("（用上過）", notebook);
            Root.Phone.ShowPage(PhoneView.Page.Album);
            StringAssert.Contains("【自動測試】第一次一起去咖啡廳", Root.Phone.BuildAlbumText());
            StringAssert.Contains("錢包", Root.Phone.WalletLine());

            // 當天總結：收支
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "她回家了");
            yield return FinishToSummary();
            int income = State.Story.Rules.incomeOnTime;
            StringAssert.Contains("今天收入 +" + CommuteLoop.Yen(income), Loop.Summary);
            StringAssert.Contains("支出 −" + CommuteLoop.Yen(1600), Loop.Summary);
            StringAssert.Contains("錢包 " + CommuteLoop.Yen(moneyAtStart + income - 1600), Loop.Summary);
            StringAssert.Contains("約會：", Loop.Summary);
            StringAssert.Contains("相簿：", Loop.Summary);
            Assert.AreEqual(day, State.Story.Dates.Single().day);
        }

        [UnityTest]
        public IEnumerator TrainChat_OnceADay_OnlyWithStoryContent()
        {
            SetHer(RelationshipStage.Chatting, 8, 4);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            Assert.IsFalse(Loop.TryStartTrainChat(out string onPlatform), "月台上不是車上聊天");
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Assert.IsTrue(Loop.TryStartTrainChat(out string why), why);
            Assert.AreEqual(TrainChat.EventId, State.ActiveEvent.EventId);
            var seen = new List<string>();
            yield return ContinueUntilChoiceOrEnd(seen);
            string topic = View.Options.First(o => o.StartsWith("【自動測試】"));
            yield return PlayDialogue(seen, topic);
            Assert.AreEqual(1, State.Story.KnownCount, "車上聊一個話題");
            Assert.IsFalse(Loop.TryStartTrainChat(out string again));
            StringAssert.Contains("今天已經在車上聊過了", again);
            State.Story.UseCatalog(StoryCatalog.Empty);
            Assert.AreEqual("沒有車上聊得起來的內容", TrainChat.WhyNotNow(Root.Events), "沒有資料時，對著她按 E 照舊沒有動作");
        }

        [UnityTest]
        public IEnumerator BrokenStoryData_TheGameStillStarts_WithOneWarning()
        {
            StoryContent.Override = null;
            StoryContent.TextSourceForTests = name => name == "facts" ? "{ 【自動測試】壞掉的 JSON" : null;
            LogAssert.Expect(LogType.Warning, new Regex("她的事的資料有問題"));
            yield return LoadBoot();
            Assert.IsNotNull(Root.State, "遊戲照樣開");
            Assert.IsTrue(State.Story.Catalog.IsEmpty, "讀不懂的檔當成沒有內容");
            StringAssert.Contains("facts.json 讀不懂", StoryContent.LastMessage);
            Assert.IsFalse(State.Story.RequirementsActive);
        }

        // ---- 工具（照 M5RoutePlayTests 的做法）----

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

        DepartureData NextDaySheRides(DeparturePeriod period)
        {
            for (int day = State.Clock.Day; day < State.Clock.Day + 42; day++)
            {
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null || hers.period != period) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail("六週內找不到她搭這個時段的日子");
            return null;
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

        IEnumerator PlayDialogue(List<string> seen, params string[] choices)
        {
            foreach (string option in choices)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                yield return Choose(option);
            }
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsFalse(View.IsChoosing, $"還有選項沒選：{string.Join("／", View.Options)}");
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "事件結束了");
        }
    }
}
