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
    /// 用真的骰子，一天一天把路線從頭玩到結局（M5 第四批）。很花時間，所以要指定才跑：
    /// <c>unity command test run --mode playmode --async-tests true --include-explicit true --filter RouteBot</c>。
    /// 「玩家」是一個有禮貌的機器人：
    /// <list type="bullet">
    /// <item>選班次：她的訊息說了哪一班就搭那一班、說了時段就搭那個時段的慣用班次；沒有訊息就搭 18:40。</item>
    /// <item>對話：每次都選第一個選項（對話腳本裡第一個選項都是「開口問」或「好好接受」）；她提出的邀請一律答應。</item>
    /// <item>事件照機率自動發生；E1 的員工證會撿起來還她。</item>
    /// </list>
    /// 結果寫到 <c>Homebound/Logs/route-bot-種子.txt</c>（每天一行：搭哪班、有沒有遇到她、發生的事件、階段和數值）。
    /// <para>
    /// 第八批：這個測試用真的「她的事」的資料（Content/Story；全域設定預設給的是空的，這裡改回讀 Resources）。話題的選單第一個是系統擺的話題，
    /// 所以它會聊；但它只去咖啡廳、不找她聊、不送禮物——有資料時應該走不到戀人（停在曖昧，缺的是回憶；規則核心的機器人玩家 RouteSim 的 PoliteBot 是同一個人）。
    /// 沒有資料時（例如還沒合併內容的副本）照第七批的規則：好結局。
    /// </para>
    /// </summary>
    public class M5RouteBotTests
    {
        const string Heroine = CharacterIds.Heroine;
        const int MaxDays = 70;

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】routebot_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = null; // 用真的她的事的資料（有的話）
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
        }

        /// <summary>
        /// 預設的存檔種子：有禮貌的玩家從第 1 天玩到結局，中間沒有任何錯誤。有她的事的資料時走不到戀人（第八批：乾等到不了）；
        /// 沒有資料時照第七批的規則是好結局。
        /// </summary>
        [UnityTest, Explicit, Timeout(3600000)]
        public IEnumerator RouteBot_DefaultSave_PolitePlayer_PlaysToAnEnding()
        {
            var report = new StringBuilder();
            report.AppendLine($"種子 {State.Seed}｜有禮貌的機器人｜期限第 {State.Route.Settings.deadlineWeek} 週星期五（第 {State.Route.Settings.DeadlineDay + 1} 天）");
            var reached = new int[6];
            for (int i = 1; i < reached.Length; i++) reached[i] = -1;
            Loop.Begin();
            Loop.AutoEventsEnabled = true;
            Ending ending = Ending.None;
            int played = 0;
            while (ending == Ending.None && played < MaxDays)
            {
                // 第八批第三波：有她的事的資料時，星期六是可以玩的一天。有禮貌的機器人照樣每個選單選第一個
                // （沒有約：去咖啡廳打工，不會煮，馬上按鈴收工），這一天不算通勤日
                if (Loop.Phase == CommutePhase.Saturday)
                {
                    int saturday = State.Clock.Day;
                    var weekend = new List<string>();
                    yield return PlayTheDay(weekend);
                    report.AppendLine($"第 {saturday + 1} 天 星期六｜{(weekend.Count == 0 ? "-" : string.Join(" ", weekend))}｜錢 {State.Story.Money}");
                    Loop.ContinueToNextDay();
                    yield return WaitForSwitch();
                    continue;
                }
                Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
                int day = State.Clock.Day;
                string pick = ChooseTrain(day);
                Loop.StartDay(pick);
                yield return WaitForSwitch();
                var events = new List<string>();
                yield return PlayTheDay(events);
                played++;
                ending = Loop.EndingOnScreen;
                RelationshipState r = State.Relationships.Get(Heroine);
                for (int stage = 1; stage <= (int)r.stage; stage++)
                    if (reached[stage] < 0) reached[stage] = played;
                report.AppendLine($"第 {day + 1} 天 星期{"一二三四五六日"[(int)GameClock.WeekdayOf(day)]} {pick} " +
                    $"{(Loop.HeroineOnTrain ? "同車" : "沒遇到")}｜{(events.Count == 0 ? "-" : string.Join(" ", events))}｜" +
                    $"{CommuteLoop.StageName(r.stage)} 熟 {r.familiarity} 好 {r.affection} 信 {r.trust} 戒 {r.wariness}" +
                    $"｜事 {State.Story.KnownCount} 回憶 {State.Story.MemoryCount} 錢 {State.Story.Money}" +
                    (ending != Ending.None ? $"｜結局：{ending}" : ""));
                Loop.ContinueToNextDay();
            }
            string[] names = { "", "點頭之交", "聊得來", "朋友", "曖昧", "戀人" };
            for (int stage = 1; stage < reached.Length; stage++)
                report.AppendLine($"{names[stage]}：{(reached[stage] < 0 ? "沒走到" : $"第 {reached[stage]} 個通勤日")}");
            report.AppendLine($"結局：{ending}（玩了 {played} 個通勤日）");
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", $"route-bot-{State.Seed}.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, report.ToString(), Encoding.UTF8);
            Debug.Log("[路線機器人] 報告：" + path + "\n" + report);
            if (State.Story.RequirementsActive)
            {
                Assert.AreEqual(Ending.Normal, ending, $"有她的事的資料：只會乾等走不到戀人（告白還缺 {State.Story.MissingFor("confess")}）。" + report);
            }
            else Assert.AreEqual(Ending.Good, ending, "沒有她的事的資料：照第七批的規則。" + report);
        }

        /// <summary>照她的訊息選班次；沒有訊息就搭準時的慣用班次（18:40）。</summary>
        string ChooseTrain(int day)
        {
            Timetable timetable = Loop.Timetable;
            DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
            string text = Root.Phone.TodaysMessage();
            string fallback = timetable.DeparturesIn(DeparturePeriod.OnTime)[0].id;
            if (text.Length == 0 || hers == null) return fallback;
            // 機器人「讀訊息」：訊息裡有哪一班的時刻就搭那一班；只有時段就搭那個時段最早的一班（就是慣用班次）
            foreach (DepartureData d in timetable.Departures)
                if (text.Contains(GameClock.Format(d.departureMinute))) return d.id;
            HintKind kind = PhoneLog.HintFor(State.Seed, day, State.Relationships.StageOf(Heroine), true, State.Route.Settings);
            return kind == HintKind.Period ? timetable.DeparturesIn(hers.period)[0].id : fallback;
        }

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        /// <summary>把這一天玩完（停在當天總結）。發生的事件 id 加進 events。</summary>
        IEnumerator PlayTheDay(List<string> events)
        {
            string lastEvent = null;
            float deadline = Time.realtimeSinceStartup + 240f;
            while (Loop.Phase != CommutePhase.DaySummary)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, $"這一天卡住了：{Loop.Phase}，事件 {State.ActiveEvent?.InstanceId}，{Loop.LastMessage}");
                EventSession active = State.ActiveEvent;
                if (active != null && active.InstanceId != lastEvent)
                {
                    lastEvent = active.InstanceId;
                    events.Add(active.EventId.Split('_')[0]);
                }
                if (Root.Locations.IsTransitioning)
                {
                    yield return null;
                    continue;
                }
                if (View.IsChoosing)
                {
                    yield return null; // 選項出現的那一幀不能選
                    if (View.IsChoosing) Root.Router.Submit(Intent.Choose(View, 0));
                    yield return null;
                    continue;
                }
                if (View.IsShowingLine)
                {
                    View.Continue();
                    yield return null;
                    continue;
                }
                if (active != null || Root.Dialogue.IsRunning)
                {
                    // E14 一日店長：機器人不煮咖啡，她說完開場就按鈴收工（提早收工不加分也不扣分，路線的數字不變）
                    if (Root.Events.ActiveScript is E14BarShift shift && shift.WaitingForDrink)
                    {
                        Transform bell = CafeBar.Current.Station.transform.Find(E14BarShift.BellName);
                        Root.Router.Submit(Intent.Press(HandSide.Right, bell.GetComponent<PressButton>()));
                    }
                    // E1：員工證掉在地上，撿起來還她
                    if (Root.Events.ActiveScript is E1DroppedBadge e1 && e1.Badge != null && Root.Router.HeldIn(HandSide.Right) == null)
                    {
                        CharacterActor heroine = CharacterActor.Find(Heroine);
                        if (heroine != null)
                        {
                            Root.Router.Submit(Intent.Grab(HandSide.Right, e1.Badge));
                            Root.Router.Submit(Intent.Offer(HandSide.Right, heroine.GetComponent<CharacterPresence>()));
                        }
                    }
                    yield return null;
                    continue;
                }
                switch (Loop.Phase)
                {
                    case CommutePhase.OriginPlatform:
                        if (!Loop.TrainArrived) Loop.AdvanceMinutes(1);
                        else Loop.SkipPhase();
                        break;
                    case CommutePhase.Riding:
                        if (Loop.AtStation && Loop.Station == Loop.Plan.HomeStation) Loop.SkipPhase();
                        else Loop.AdvanceMinutes(1);
                        break;
                    case CommutePhase.Farewell:
                        break; // 道別的事件自己會開始、結束之後自己會往下走
                    case CommutePhase.Room:
                        if (CharacterActor.Find(Heroine) == null) Loop.SkipPhase(); // 她在的話等事件開始、她回家
                        break;
                    default:
                        Loop.SkipPhase();
                        break;
                }
                yield return null;
            }
        }
    }
}
