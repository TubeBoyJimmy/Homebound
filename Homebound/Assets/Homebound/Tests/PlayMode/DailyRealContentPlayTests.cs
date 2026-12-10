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
using Homebound.Runtime.Commute;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 第八批 W4-A（日常）的驗收（BRIEF 第 4 節第 2 點）：用真的內容（<c>StoryContent.Override = null</c>）、照種子（不指定），
    /// 從第 3 週的星期一（朋友、還沒約會過）走一個星期（五個上班日）。玩家照一般人玩：搭她那一班、在月台和車上看她一下、每隔一天請她喝一罐、
    /// 車上找她聊一個話題、晚上回她的訊息；對話裡每個選單選第一個（「今天就聊到這裡」優先，不約她出去：這五天是普通的日子）。
    /// 每天月台和車上發生的事寫到 Homebound/Logs/daily-five-days.md；<b>五天裡至少四天要有一件前一天沒有的事</b>。
    /// </summary>
    public class DailyRealContentPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string TestTag = "【自動測試】";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _savePath;

        sealed class DayLog
        {
            public int Day;
            public string Train = string.Empty;
            public bool WithHer;
            public string Mood = string.Empty;
            public readonly List<string> Things = new List<string>();
            public readonly List<string> Lines = new List<string>();
            public string Night = string.Empty;
            public string Numbers = string.Empty;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, TestTag + "daily_real_" + System.Guid.NewGuid().ToString("N") + ".json");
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
            StoryContent.Override = StoryCatalog.Empty;
            StoryContent.TextSourceForTests = null;
        }

        /// <summary>第 3 週（朋友、還沒約會過）：預設的存檔這一週沒有雨、沒有誤點，是最普通的一週。</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator FiveWeekdays_Week3_Friends_AtLeastFourDaysHaveSomethingTheDayBeforeDidNot()
        {
            Assert.AreEqual(string.Empty, StoryContent.LastMessage, "開機時讀真的內容沒有問題（加了她在看的書）");
            Assert.IsTrue(State.Story.RequirementsActive);
            // 第 3 週星期一、朋友（交換過聯絡方式、還沒約會）：知道她幾件聊出來的事
            SetHer(RelationshipStage.Friends, 30, 8, 6);
            foreach (string fact in new[] { "works_product_planning", "moved_alone", "noticed_you_early", "dislikes_noisy_crowds", "likes_aquarium" })
                State.Story.Learn(fact, 0, LearnWays.Topic);
            yield return PlayWeek(14, "daily-five-days.md", "第 3 週星期一起，朋友、還沒約會過");
        }

        /// <summary>第 9 週（曖昧）：預設的存檔這一週有誤點、她今天很糟、她在車上睡著。</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator FiveWeekdays_Week9_Dating_AtLeastFourDaysHaveSomethingTheDayBeforeDidNot()
        {
            SetHer(RelationshipStage.Dating, 60, 30, 16);
            foreach (string fact in new[] { "works_product_planning", "moved_alone", "noticed_you_early", "dislikes_noisy_crowds", "likes_aquarium", "likes_hot_cocoa",
                         "hometown_tea", "neighborhood_cat", "favorite_sweater", "likes_bookstore_corner", "project_rejected", "likes_window_seat" })
                State.Story.Learn(fact, 0, LearnWays.Topic);
            yield return PlayWeek(56, "daily-five-days-week9.md", "第 9 週星期一起，曖昧");
        }

        IEnumerator PlayWeek(int monday, string fileName, string title)
        {
            State.Clock.Set(monday, CommuteLoop.NextDayStartMinute);
            Loop.Begin();
            Loop.AutoEventsEnabled = true;
            yield return null;
            var days = new List<DayLog>();
            for (int i = 0; i < 5; i++)
            {
                var log = new DayLog();
                days.Add(log);
                yield return PlayOneDay(log, drink: i % 2 == 1);
            }

            var report = new StringBuilder();
            report.AppendLine($"# 一個星期（真的內容、照種子；{title}）");
            report.AppendLine();
            report.AppendLine("| 天 | 班次 | 她 | 月台和車上發生的事 | 和前一天不一樣的 | 她晚上的訊息 | 數值 |");
            report.AppendLine("|---|---|---|---|---|---|---|");
            int newDays = 0;
            for (int i = 0; i < days.Count; i++)
            {
                DayLog d = days[i];
                List<string> fresh = i == 0 ? d.Things.ToList() : d.Things.Where(t => !days[i - 1].Things.Contains(t)).ToList();
                if (fresh.Count > 0) newDays++;
                report.AppendLine($"| 第 {d.Day + 1} 天（星期{"一二三四五六日"[(int)GameClock.WeekdayOf(d.Day)]}） | {d.Train} | {(d.WithHer ? "同一班；" + d.Mood : "沒遇到")} | " +
                    $"{(d.Things.Count == 0 ? "－" : string.Join("；", d.Things))} | {(fresh.Count == 0 ? "（沒有）" : string.Join("；", fresh))} | {(d.Night.Length == 0 ? "－" : d.Night)} | {d.Numbers} |");
            }
            report.AppendLine();
            foreach (DayLog d in days)
            {
                report.AppendLine($"## 第 {d.Day + 1} 天");
                foreach (string line in d.Lines) report.AppendLine("- " + line);
                report.AppendLine();
            }
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, report.ToString(), Encoding.UTF8);
            Debug.Log("[第八批 W4-A] 五天：" + path + "\n" + report);
            Assert.GreaterOrEqual(newDays, 4, "五天裡至少四天有一件前一天沒有的事：\n" + report);
        }

        IEnumerator PlayOneDay(DayLog log, bool drink)
        {
            // 選班次的畫面：她昨晚傳了訊息的話先回
            if (Root.Phone.WhyCannotReply() == null && Root.Phone.ReplyByMessage(out _))
            {
                log.Lines.Add("（選班次的時候，回了她昨晚的訊息）");
                yield return Play(log);
                log.Things.Add("回了她的訊息");
            }
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            int day = State.Clock.Day;
            log.Day = day;
            DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
            DepartureData pick = hers ?? Loop.Timetable.DeparturesIn(DeparturePeriod.OnTime)[0];
            log.Train = GameClock.Format(pick.departureMinute);
            Loop.StartDay(pick.id);
            yield return WaitForSwitch();
            log.WithHer = Loop.HeroineOnTrain;
            log.Mood = MoodName(Her.mood);
            CommuteLoop.DailyDay daily = Loop.Daily;
            if (daily.Habit != null) log.Lines.Add($"（今天她在做的小事：{daily.Habit.FactId}，在{(daily.Habit.Place == DailyPlace.Platform ? "月台" : "車上")}）");
            if (daily.Rainy) log.Things.Add("雨天");

            // 月台（她一出現就開始的那一段——月台巧遇、她今天很糟——先演完，再看她；被打斷了就再看一次）
            int looks = 0;
            bool drank = false;
            float deadline = Time.realtimeSinceStartup + 90f;
            while (Loop.Phase == CommutePhase.OriginPlatform && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (State.ActiveEvent != null || Root.Dialogue.IsRunning)
                {
                    log.Things.Add(EventName(State.ActiveEvent));
                    yield return Play(log);
                    continue;
                }
                if (!daily.Observed && looks < 4 && Loop.HabitView != null && Loop.HabitView.Habit.Place == DailyPlace.Platform)
                {
                    looks++;
                    yield return LookAtHer(2.6f, 2.6f);
                    continue;
                }
                if (drink && !drank && Loop.WhyNotOfferDrink() == null)
                {
                    drank = true;
                    Loop.TryOfferDrink(out _);
                    continue;
                }
                if (Loop.TrainArrived)
                {
                    yield return Press("上車");
                    break;
                }
                Loop.AdvanceMinutes(1);
                yield return null;
            }

            // 車上
            bool chatted = false;
            looks = 0;
            deadline = Time.realtimeSinceStartup + 90f;
            while (Loop.Phase == CommutePhase.Riding && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (State.ActiveEvent != null || Root.Dialogue.IsRunning)
                {
                    log.Things.Add(EventName(State.ActiveEvent));
                    yield return Play(log);
                    continue;
                }
                if (!daily.Observed && looks < 4 && Loop.HabitView != null && Loop.HabitView.Habit.Place == DailyPlace.Train && !Loop.HeroineDozing)
                {
                    looks++;
                    yield return LookAtHer(2.0f, 2.6f);
                    continue;
                }
                if (!chatted && TrainChat.WhyNotNow(Root.Events) == null)
                {
                    chatted = true;
                    Loop.TryStartTrainChat(out _);
                    continue;
                }
                if (Loop.AtStation && Loop.Station == Loop.Plan.HomeStation)
                {
                    yield return null;
                    if (State.ActiveEvent == null && !Root.Dialogue.IsRunning) yield return Press("下車");
                    continue;
                }
                Loop.AdvanceMinutes(1);
            }

            // 下車之後一直到總結
            deadline = Time.realtimeSinceStartup + 120f;
            while (Loop.Phase != CommutePhase.DaySummary && Time.realtimeSinceStartup < deadline)
            {
                if (State.ActiveEvent != null || Root.Dialogue.IsRunning)
                {
                    log.Things.Add(EventName(State.ActiveEvent));
                    yield return Play(log);
                    continue;
                }
                if (View.IsChoosing)
                {
                    yield return null;
                    Root.Router.Submit(Intent.Choose(View, 0));
                    yield return null;
                    continue;
                }
                CommutePhase before = Loop.Phase;
                Loop.SkipPhase();
                yield return WaitForSwitch();
                if (before == CommutePhase.Elevator)
                {
                    float until = Time.realtimeSinceStartup + 10f;
                    while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < until) yield return null;
                    yield return WaitForSwitch();
                }
                yield return null;
            }
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase, "一天走得完：\n" + string.Join("\n", log.Lines));
            foreach (string note in daily.Notes)
                if (!log.Things.Contains(note)) log.Things.Add(note);
            log.Things.RemoveAll(t => string.IsNullOrEmpty(t));
            var distinct = log.Things.Distinct().ToList();
            log.Things.Clear();
            log.Things.AddRange(distinct);
            PhoneMessage night = State.Phone.Messages.LastOrDefault(m => m.day == day && m.from == Heroine && State.Story.NightMessageDay == day);
            log.Night = night != null ? night.text : string.Empty;
            log.Numbers = $"熟 {Her.familiarity} 好 {Her.affection} 信 {Her.trust}；知道 {State.Story.KnownCount} 件";
            log.Lines.Add("（當天總結）" + Loop.Summary.Replace("\n", "／"));
            Loop.ContinueToNextDay();
            yield return null;
            yield return null;
        }

        static string EventName(EventSession e)
        {
            if (e == null) return string.Empty;
            switch (e.EventId)
            {
                case E10PlatformMeet.EventId: return "月台巧遇（聊幾句）";
                case E4OvertimeMeet.EventId: return "加班巧遇";
                case E1DroppedBadge.EventId: return "掉落的員工證";
                case E8ExchangeContacts.EventId: return "交換聯絡方式";
                case E11AfterWorkInvite.EventId: return "下班後的邀約";
                case E12CafeDate.EventId: return "咖啡廳（約會）";
                case E9Farewell.EventId: return "送她到路口";
                case TrainChat.EventId: return "車上找她聊天";
                case DailyEvents.DrinkId: return "請她喝一罐（自動販賣機）";
                case DailyEvents.DozeId: return "她在車上睡著了";
                case DailyEvents.BadDayId: return "她今天很糟";
                case DailyEvents.DelayId: return "誤點的閒聊";
                case DailyEvents.ReplyId: return "回了她的訊息";
                case DailyEvents.UmbrellaId: return "下雨：要不要一起撐";
                case DailyEvents.UmbrellaWalkId: return "共撐一把傘走到路口";
                default: return e.EventId;
            }
        }

        static string MoodName(Mood mood) => mood == Mood.Happy ? "心情好" : mood == Mood.Tired ? "累" : mood == Mood.Stressed ? "壓力大" : "普通";

        /// <summary>把現在的對話演完：台詞記下來；選單照偏好選（「今天就聊到這裡」「好啊」這一類），沒有就選第一個。</summary>
        IEnumerator Play(DayLog log)
        {
            string[] prefer = { "今天就聊到這裡。", "（走過去問她）要不要喝點什麼？我請你。", "熱可可，對吧？" };
            float deadline = Time.realtimeSinceStartup + 30f;
            int idle = 0;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                // 事件和對話都結束了：不要去選畫面上別的選單（例如選班次）
                if (State.ActiveEvent == null && !Root.Dialogue.IsRunning)
                {
                    if (++idle > 3) yield break;
                    continue;
                }
                if (View.IsChoosing)
                {
                    yield return null;
                    if (!View.IsChoosing) continue;
                    int pick = 0;
                    foreach (string p in prefer)
                    {
                        int k = View.Options.ToList().IndexOf(p);
                        if (k >= 0 && View.IsOptionEnabled(k))
                        {
                            pick = k;
                            break;
                        }
                    }
                    log.Lines.Add("　→ 選了：" + View.Options[pick]);
                    Root.Router.Submit(Intent.Choose(View, pick));
                    idle = 0;
                    continue;
                }
                if (View.IsShowingLine)
                {
                    string line = (View.Speaker.Length > 0 ? View.Speaker + "：" : string.Empty) + View.Text;
                    if (View.Continue()) log.Lines.Add(line);
                    idle = 0;
                }
            }
            Assert.Fail("對話卡住了：\n" + string.Join("\n", log.Lines.Skip(System.Math.Max(0, log.Lines.Count - 10))));
        }

        IEnumerator LookAtHer(float distance, float seconds)
        {
            CharacterActor her = CharacterActor.Find(Heroine);
            if (her == null) yield break;
            Vector3 head = CommuteLoop.HeadOf(her);
            Vector3 at = her.transform.position;
            IWalkableArea walkable = Root.Location != null ? Root.Location.Walkable : null;
            foreach (Vector3 dir in new[] { her.transform.right, -her.transform.forward, -her.transform.right, her.transform.forward })
            {
                Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
                Vector3 candidate = her.transform.position + flat * distance;
                if (walkable == null || walkable.Contains(candidate, 0.05f))
                {
                    at = candidate;
                    break;
                }
            }
            Vector3 look = head - at;
            look.y = 0f;
            float until = Time.time + seconds;
            while (Time.time < until && State.ActiveEvent == null)
            {
                Root.Rig.PlaceAt(at, Quaternion.LookRotation(look.normalized));
                if (Root.PlayerController != null) Root.PlayerController.FaceTowards(head);
                yield return null;
            }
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
    }
}
