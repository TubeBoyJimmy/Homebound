using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Content;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 約會的去處第二批（M5 第六批：餐廳 E17、電影院 E18）：讀真正的內容清單和台詞檔做的檢查，加上不需要場景的那幾層
    /// （約會地點表的兩筆、換段挑哪一段、台詞讀場景的事實、會等的 <c>&lt;&lt;event&gt;&gt;</c>）。
    /// <list type="bullet">
    /// <item>餐廳末班車之後打烊、電影院都開；背景人物多寡、提示、晚上的訊息照表。</item>
    /// <item>E17、E18 的每一條路都剛好加一次分（第八批起是 relate 2 0 3：好感改在離開時照約會的評分給；照 <see cref="DateSpotTests"/> 數 relate 的做法）；
    /// 每一條路都是「你點 → 她點 → 上菜 → 收走」、「平靜 → 明亮 → 緊張 → 平靜」。</item>
    /// <item>台詞裡沒有酒、沒有任何接觸、沒有「被看到」；電影院裡她說的話都是小聲的。</item>
    /// <item>邀約（E11）的去處選項：咖啡廳、公園、水族館、餐廳、電影院，咖啡廳在第一個。</item>
    /// </list>
    /// </summary>
    public class E17E18DateTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const string DialogueFolder = "Assets/Homebound/Dialogue";
        const string RestaurantYarn = "E17_RestaurantDate.yarn";
        const string CinemaYarn = "E18_CinemaDate.yarn";

        static ContentLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            return library;
        }

        static string YarnFile(string fileName)
        {
            string path = Path.Combine(DialogueFolder, fileName);
            Assert.IsTrue(File.Exists(path), "找不到台詞檔 " + path);
            return File.ReadAllText(path);
        }

        /// <summary>註解以外的每一行（去掉前後空白）。</summary>
        static IEnumerable<string> ScriptLines(string yarn)
        {
            return yarn.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("//"));
        }

        // ---- 約會地點表的兩筆 ----

        [Test]
        public void Restaurant_ClosedAfterTheLastTrain_Cinema_AlwaysOpen_BackgroundPeople_Hints_AndNightMessages()
        {
            Assert.AreEqual(5, DateSpots.All.Count, "咖啡廳、公園、水族館、餐廳、電影院");
            Assert.AreSame(DateSpots.Cafe, DateSpots.All[0], "咖啡廳一定在第一個");
            Assert.AreSame(DateSpots.Restaurant, DateSpots.Find(RestaurantSpec.LocationId));
            Assert.AreSame(DateSpots.Cinema, DateSpots.Find(CinemaSpec.LocationId));
            Assert.AreEqual(E17RestaurantDate.EventId, DateSpots.Restaurant.EventId);
            Assert.AreEqual(E18CinemaDate.EventId, DateSpots.Cinema.EventId);
            Assert.AreEqual(RestaurantSpec.HeroineDateSeatName, DateSpots.Restaurant.HeroineSeatName);
            Assert.AreEqual(RestaurantSpec.PlayerDateSeatName, DateSpots.Restaurant.PlayerSeatName);
            Assert.AreEqual(CinemaSpec.HeroineDateSeatName, DateSpots.Cinema.HeroineSeatName);
            Assert.AreEqual(CinemaSpec.PlayerDateSeatName, DateSpots.Cinema.PlayerSeatName);

            Assert.IsTrue(DateSpots.Restaurant.IsOpen(DeparturePeriod.OnTime), "餐廳：準時下班之後開著");
            Assert.IsTrue(DateSpots.Restaurant.IsOpen(DeparturePeriod.Overtime), "餐廳：加班之後開著");
            Assert.IsFalse(DateSpots.Restaurant.IsOpen(DeparturePeriod.LastTrain), "餐廳：末班車之後打烊了");
            foreach (DeparturePeriod period in new[] { DeparturePeriod.OnTime, DeparturePeriod.Overtime, DeparturePeriod.LastTrain })
                Assert.IsTrue(DateSpots.Cinema.IsOpen(period), $"電影院有午夜場：{period} 開著");

            Assert.AreEqual(PassengerDensity.Some, DateSpots.Restaurant.DensityFor(DeparturePeriod.OnTime), "餐廳：準時下班之後普通");
            Assert.AreEqual(PassengerDensity.Few, DateSpots.Restaurant.DensityFor(DeparturePeriod.Overtime), "餐廳：加班之後稀少");
            Assert.AreEqual(PassengerDensity.Some, DateSpots.Cinema.DensityFor(DeparturePeriod.OnTime), "電影院：準時下班之後普通");
            Assert.AreEqual(PassengerDensity.Some, DateSpots.Cinema.DensityFor(DeparturePeriod.Overtime), "電影院：加班之後普通");
            Assert.AreEqual(PassengerDensity.Few, DateSpots.Cinema.DensityFor(DeparturePeriod.LastTrain), "電影院：末班車之後（午夜場）稀少");

            ContentLibrary library = Library();
            StringAssert.Contains("關", DateSpots.WhyNotDestination(RestaurantSpec.LocationId, library.FindLocation(RestaurantSpec.LocationId), DeparturePeriod.LastTrain));
            Assert.IsNull(DateSpots.WhyNotDestination(RestaurantSpec.LocationId, library.FindLocation(RestaurantSpec.LocationId), DeparturePeriod.Overtime));
            Assert.IsNull(DateSpots.WhyNotDestination(CinemaSpec.LocationId, library.FindLocation(CinemaSpec.LocationId), DeparturePeriod.LastTrain));
            foreach (DateSpot spot in new[] { DateSpots.Restaurant, DateSpots.Cinema })
            {
                CollectionAssert.AreEqual(new[] { spot.EventId, E9Farewell.EventId }, CommuteLoop.EventsAfterCompanion(spot.LocationId),
                    $"{spot.LocationId}：約會 → 送她到路口");
                Assert.IsNotEmpty(spot.ArrivalHint);
                Assert.IsNotEmpty(spot.WaitHint);
                Assert.IsNotEmpty(spot.LeaveHint);
            }
            StringAssert.Contains("對面", DateSpots.Restaurant.ArrivalHint, "餐廳是面對面坐");
            StringAssert.Contains("旁邊", DateSpots.Cinema.ArrivalHint, "電影院是並肩坐");

            // 晚上的訊息：三句輪流；餐廳提到晚餐、電影院提到電影；沒有酒、不是咖啡廳的蛋糕
            foreach ((DateSpot spot, string topic) in new[] { (DateSpots.Restaurant, "晚餐"), (DateSpots.Cinema, "電影") })
            {
                string[] messages = Enumerable.Range(0, 3).Select(spot.NightMessage).ToArray();
                Assert.AreEqual(3, messages.Distinct().Count(), $"{spot.LocationId}：三句輪流");
                Assert.AreEqual(messages[0], spot.NightMessage(3), "第四天回到第一句");
                Assert.IsTrue(messages.Any(m => m.Contains(topic)), $"{spot.LocationId} 的訊息提到{topic}：{string.Join("／", messages)}");
                foreach (string m in messages)
                {
                    Assert.IsFalse(m.Contains("酒"), "訊息裡沒有酒（R8）：" + m);
                    Assert.IsFalse(m.Contains("蛋糕"), "蛋糕是咖啡廳的：" + m);
                }
            }
        }

        // ---- 台詞：每一條路都剛好加一次分，流程的指令順序對 ----

        [Test]
        public void RestaurantAndCinemaDates_EveryPathRelatesExactlyOnce_2_0_3()
        {
            foreach ((string file, string start, int minimumPaths) in new[] { (RestaurantYarn, E17RestaurantDate.Node, 100), (CinemaYarn, E18CinemaDate.Node, 1000) })
            {
                Dictionary<string, List<YarnPaths.Stmt>> nodes = YarnPaths.Parse(YarnFile(file));
                Assert.IsTrue(nodes.ContainsKey(start), $"{file} 沒有 {start}");
                List<List<string>> paths = YarnPaths.Relates(nodes, start);
                Assert.GreaterOrEqual(paths.Count, minimumPaths, $"{file}：找到的路太少（{paths.Count}），解析可能錯了");
                foreach (List<string> relates in paths)
                {
                    Assert.AreEqual(1, relates.Count, $"{file}：有一條路加了 {relates.Count} 次分（{string.Join("、", relates)}）");
                    Assert.AreEqual(DateSpotTests.DateRelate, relates[0], $"{file}：每次約會的加分和其他約會一樣是 {DateSpotTests.DateRelate}（第八批：好感改在離開時照評分給）");
                }
                Debug.Log($"[約會的去處] {file}：{paths.Count} 條路，每條都剛好 relate {DateSpotTests.DateRelate} 一次");
            }
        }

        /// <summary>
        /// 把台詞裡的 <c>&lt;&lt;event 名稱&gt;&gt;</c> 換成數得到的記號（借用數 relate 的工具：記號是 <c>relate 0 0 編號</c>，
        /// 編號照 events 的順序從 1 開始），列出每一條路上的事件動作和加分的順序。只在測試裡換，不動台詞檔。
        /// </summary>
        static List<List<string>> EventSequences(string yarn, string start, IReadOnlyList<string[]> events)
        {
            var lines = new List<string>();
            foreach (string raw in yarn.Replace("\r", "").Split('\n'))
            {
                string line = raw;
                Match m = Regex.Match(raw, @"^(\s*)<<\s*event\s+(\w+)\s*>>\s*$");
                if (m.Success)
                {
                    int code = -1;
                    for (int k = 0; k < events.Count && code < 0; k++)
                        if (events[k].Contains(m.Groups[2].Value)) code = k + 1;
                    Assert.Greater(code, 0, $"台詞裡有不認得的動作 {m.Groups[2].Value}");
                    line = $"{m.Groups[1].Value}<<relate 0 0 {code} \"event\">>";
                }
                lines.Add(line);
            }
            Dictionary<string, List<YarnPaths.Stmt>> nodes = YarnPaths.Parse(string.Join("\n", lines));
            return YarnPaths.Relates(nodes, start);
        }

        [Test]
        public void RestaurantDate_EveryPath_YouOrder_SheOrders_Serve_ThenClear()
        {
            var events = new List<string[]>
            {
                E17RestaurantDate.DishIds.Select(d => E17RestaurantDate.OrderPrefix + d).ToArray(),
                E17RestaurantDate.DishIds.Select(d => E17RestaurantDate.SheOrdersPrefix + d).ToArray(),
                new[] { E17RestaurantDate.ServeAction },
                new[] { E17RestaurantDate.ClearAction },
            };
            List<List<string>> paths = EventSequences(YarnFile(RestaurantYarn), E17RestaurantDate.Node, events);
            Assert.GreaterOrEqual(paths.Count, 100);
            foreach (List<string> sequence in paths)
            {
                List<string> actions = sequence.Where(s => s != DateSpotTests.DateRelate).ToList();
                CollectionAssert.AreEqual(new[] { "0 0 1", "0 0 2", "0 0 3", "0 0 4" }, actions,
                    "每一條路：你點一道 → 她點一道 → 兩份一起上 → 吃完收走（各一次）：" + string.Join("、", sequence));
            }

            string yarn = YarnFile(RestaurantYarn);
            foreach (string dish in E17RestaurantDate.DishIds)
            {
                StringAssert.Contains($"<<event {E17RestaurantDate.OrderPrefix}{dish}>>", yarn, $"你可以點 {dish}");
                StringAssert.Contains($"<<event {E17RestaurantDate.SheOrdersPrefix}{dish}>>", yarn, $"她會點 {dish}（前三次各點不同的）");
            }
            StringAssert.Contains("my_dish() == her_dish()", yarn, "兩個人點一樣的時候她會提一句");
            foreach (string flag in new[] { "rest_1", "rest_2", "rest_3" }) StringAssert.Contains($"<<flag \"{flag}\">>", yarn);
            StringAssert.Contains("安靜地吃了一會兒", yarn, "沒有吃東西的動作：用一行旁白帶過");
            CollectionAssert.AreEqual(new[] { RestaurantDish.Omurice, RestaurantDish.HamburgSteak, RestaurantDish.Pasta }, E17RestaurantDate.Dishes);
            for (int i = 0; i < E17RestaurantDate.DishIds.Length; i++)
            {
                Assert.IsTrue(E17RestaurantDate.TryParse(E17RestaurantDate.DishIds[i], out RestaurantDish dish));
                Assert.AreEqual(E17RestaurantDate.DishIds[i], E17RestaurantDate.IdOf(dish));
            }
            Assert.IsFalse(E17RestaurantDate.TryParse("【自動測試】炒飯", out _));
            Assert.AreEqual(string.Empty, E17RestaurantDate.IdOf(null), "還沒點是空字串");
        }

        [Test]
        public void CinemaDate_EveryPath_Calm_Bright_Tense_ThenCalm_AndHerLinesAreWhispered()
        {
            var events = new List<string[]>
            {
                new[] { E18CinemaDate.ScenePrefix + "calm" },
                new[] { E18CinemaDate.ScenePrefix + "bright" },
                new[] { E18CinemaDate.ScenePrefix + "tense" },
            };
            List<List<string>> paths = EventSequences(YarnFile(CinemaYarn), E18CinemaDate.Node, events);
            Assert.GreaterOrEqual(paths.Count, 1000);
            foreach (List<string> sequence in paths)
            {
                List<string> scenes = sequence.Where(s => s != DateSpotTests.DateRelate).ToList();
                CollectionAssert.AreEqual(new[] { "0 0 1", "0 0 2", "0 0 3", "0 0 1" }, scenes,
                    "每一條路：電影開始（平靜）→ 明亮 → 緊張 → 散場前回到平靜：" + string.Join("、", sequence));
                Assert.AreEqual(DateSpotTests.DateRelate, sequence.Last(), "聊完剛才的電影才加分（散場前的那一段之後）");
            }

            string yarn = YarnFile(CinemaYarn);
            List<string> herLines = ScriptLines(yarn).Where(l => l.StartsWith("她:")).ToList();
            Assert.GreaterOrEqual(herLines.Count, 30);
            foreach (string line in herLines)
                StringAssert.StartsWith("她: （小聲）", line, "電影院裡她說的話都是小聲的（句首「（小聲）」）");
            foreach (string flag in new[] { "cine_1", "cine_2", "cine_3" }) StringAssert.Contains($"<<flag \"{flag}\">>", yarn);
            StringAssert.Contains("screen_mood()", yarn, "開演前她照銀幕上現在的樣子說話");

            // 玩家在電影進行中的選項只有：小聲回一句、點點頭、專心看
            foreach (string option in ScriptLines(yarn).Where(l => l.StartsWith("->")))
                Assert.IsTrue(option.StartsWith("-> （小聲）") || option == "-> （點點頭）" || option == "-> （專心看）" || option == "-> （安靜地坐著）",
                    "電影院裡的選項只有小聲說話、點點頭、專心看、安靜地坐著：" + option);
        }

        // ---- 內容規則：沒有酒、沒有接觸、沒有旁觀者 ----

        static readonly string[] AlcoholWords = { "酒", "醉", "啤", "香檳", "威士忌", "sake", "beer", "wine" };
        static readonly string[] TouchWords = { "牽", "握", "摸", "抱", "餵", "抓", "靠過", "靠在", "靠著你", "碰" };
        static readonly string[] BystanderWords = { "被看到", "被看見", "被發現", "有人在看", "別人看", "旁邊的人", "其他人看" };

        [Test]
        public void RestaurantAndCinemaDates_NoAlcohol_NoTouching_NoBystanders_R8_R13_R15()
        {
            foreach (string file in new[] { RestaurantYarn, CinemaYarn })
            {
                int count = 0;
                foreach (string line in ScriptLines(YarnFile(file)))
                {
                    count++;
                    foreach (string word in AlcoholWords)
                        Assert.IsFalse(line.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0, $"{file}：台詞裡沒有酒（R8）：{line}");
                    foreach (string word in TouchWords)
                        Assert.IsFalse(line.Contains(word), $"{file}：沒有任何接觸、沒有「趁暗」的選項（R13）：{line}");
                    foreach (string word in BystanderWords)
                        Assert.IsFalse(line.Contains(word), $"{file}：其他客人、觀眾只是背景，沒有「被看到」（R15）：{line}");
                }
                Assert.Greater(count, 50, file);
            }
            // 電影是抽象的畫面：沒有片名的書名號、沒有演員、角色、劇情
            foreach (string line in ScriptLines(YarnFile(CinemaYarn)))
                foreach (string word in new[] { "《", "》", "演員", "主角", "劇情", "男主", "女主" })
                    Assert.IsFalse(line.Contains(word), $"電影是抽象的畫面，不寫成有劇情、角色、片名的電影：{line}");
        }

        // ---- 邀約（E11）的去處選項 ----

        /// <summary>
        /// 第八批第三波（flow）：選去處改成照去處表列出（說明書第 1 點：「E11_Going 現在寫死五個選項：改成照表列出」）。
        /// 原本這個測試檢查 E11_Going 裡寫死的五個選項；現在 E11_Going 用一行 detour 接到 Flow_Going（<c>&lt;&lt;pick_venue&gt;&gt;</c>，
        /// 照 <see cref="DateSpots.Table"/> 列出、can_go 的檢查在 C#），所以改成檢查：接過去的那一行、表的順序（咖啡廳在第一個）、
        /// 每個去處的那一句和原本的選項一字不差、她對每個去處都有回應。PlayMode 的選單順序照舊由 M5DatePlayTests、E17E18DatePlayTests 檢查。
        /// </summary>
        [Test]
        public void Invite_WhereOptions_CafeFirst_ThenPark_Aquarium_Restaurant_Cinema_EachWithCanGo_AndGoTo()
        {
            string yarn = YarnFile("E11_AfterWorkInvite.yarn");
            int going = yarn.IndexOf("title: E11_Going", StringComparison.Ordinal);
            Assert.GreaterOrEqual(going, 0);
            string node = yarn.Substring(going, yarn.IndexOf("===", going, StringComparison.Ordinal) - going);
            StringAssert.Contains("<<detour Flow_Going>>", node, "選去處接到照表列出的那一段");
            StringAssert.Contains("open_spots() > 1", node, "只有一個地方可以選時不問");
            string flow = File.ReadAllText(Path.Combine(DialogueFolder, "Flow/Flow.yarn"));
            StringAssert.Contains("<<pick_venue>>", flow);
            CollectionAssert.AreEqual(new[] { CommuteLoop.CafeId, ParkSpec.LocationId, AquariumSpec.LocationId, RestaurantSpec.LocationId, CinemaSpec.LocationId },
                DateSpots.All.Select(s => s.LocationId), "表的順序：咖啡廳在第一個（機器人玩家永遠選第一個）");
            CollectionAssert.AreEqual(new[]
                {
                    "站前那家咖啡廳。", "去公園走走吧。池子旁邊有長椅。", "去水族館吧。聽說晚上也有開。",
                    "一起去吃晚餐吧。街角那家小洋食屋。", "去看電影吧。車站附近那家小電影院，很晚也有一場。",
                },
                DateSpots.All.Select(s => s.InviteLine), "每個去處的那一句和原本的選項一樣");
            foreach (DateSpot spot in DateSpots.All)
                StringAssert.Contains($"going_to() == \"{spot.LocationId}\"", flow, $"她對 {spot.LocationId} 有回應");
        }

        // ---- 換段：挑下一個是這種氣氛的段落 ----

        [Test]
        public void NextSceneWith_IsTheNextSegmentOfThatMood_AfterTheCurrentOne_AndTheNamesRoundTrip()
        {
            int count = CinemaReel.Segments.Length;
            foreach (CinemaMood mood in (CinemaMood[])Enum.GetValues(typeof(CinemaMood)))
            {
                Assert.IsTrue(E18CinemaDate.TryParseMood(E18CinemaDate.MoodId(mood), out CinemaMood parsed));
                Assert.AreEqual(mood, parsed);
                for (int current = 0; current < count; current++)
                {
                    int next = E18CinemaDate.NextSceneWith(current, mood);
                    Assert.That(next, Is.InRange(0, count - 1));
                    Assert.AreEqual(mood, CinemaReel.Segments[next].Mood, $"從第 {current} 段找 {mood}");
                    Assert.AreNotEqual(current, next, "換到下一個這種氣氛的段落（每種氣氛都不只一段，所以不會是現在這一段）");
                    for (int k = (current + 1) % count; k != next; k = (k + 1) % count)
                        Assert.AreNotEqual(mood, CinemaReel.Segments[k].Mood, $"第 {current} 段之後第一個 {mood} 是第 {next} 段，不是第 {k} 段");
                }
            }
            CollectionAssert.AreEqual(new[] { "calm", "bright", "tense" }, new[] { CinemaMood.Calm, CinemaMood.Bright, CinemaMood.Tense }.Select(E18CinemaDate.MoodId));
            Assert.IsFalse(E18CinemaDate.TryParseMood("【自動測試】happy", out _));
            Assert.Greater(E18CinemaDate.MaxWaitSeconds, 2f * CinemaReel.FadeSeconds, "最多等兩次淡入淡出");
        }

        // ---- 台詞讀場景的事實 ----

        sealed class FirstOption : IDialogueChoices
        {
            public Task<int> ChooseAsync(IReadOnlyList<string> labels, CancellationToken token) => Task.FromResult(0);
        }

        static EventSession NewSession()
        {
            var state = new GameState(1, new[] { new EventDefinition { id = "【自動測試】date" } }, new ConsentRequestDefinition[0]);
            return state.BeginEvent(state.Events.Events[0], 3);
        }

        [Test]
        public void SceneFacts_ComeFromTheProvider_AreEmptyWhenUnwired_AndNeverThrow()
        {
            Assert.AreEqual("my_dish", DialogueBridge.MyDishFact);
            Assert.AreEqual("her_dish", DialogueBridge.HerDishFact);
            Assert.AreEqual("screen_mood", DialogueBridge.ScreenMoodFact);
            var facts = new Dictionary<string, string> { { "my_dish", "pasta" }, { "her_dish", "omurice" }, { "screen_mood", "tense" } };
            var bridge = new DialogueBridge(NewSession(), new FirstOption(), null, sceneFacts: name => facts.TryGetValue(name, out string v) ? v : null);
            Assert.AreEqual("pasta", bridge.SceneFact(DialogueBridge.MyDishFact));
            Assert.AreEqual("omurice", bridge.SceneFact(DialogueBridge.HerDishFact));
            Assert.AreEqual("tense", bridge.SceneFact(DialogueBridge.ScreenMoodFact));
            Assert.AreEqual(string.Empty, bridge.SceneFact("【自動測試】不認得的"), "不認得的名稱是空字串");
            Assert.AreEqual(string.Empty, new DialogueBridge(NewSession(), new FirstOption(), null).SceneFact(DialogueBridge.MyDishFact), "沒有接上就是空字串");
            var broken = new DialogueBridge(NewSession(), new FirstOption(), null, sceneFacts: _ => throw new InvalidOperationException("【自動測試】"));
            LogAssert.Expect(LogType.Warning, new Regex("screen_mood"));
            Assert.AreEqual(string.Empty, broken.SceneFact(DialogueBridge.ScreenMoodFact), "讀場景出錯時不能讓對話卡住");

            // 通勤流程接上的那一個：沒有進行中的 E17、不在電影院時都是空字串；不是它們的名稱回傳 null
            Assert.AreEqual(string.Empty, DateSpots.SceneFact(DialogueBridge.MyDishFact, null, null));
            Assert.AreEqual(string.Empty, DateSpots.SceneFact(DialogueBridge.HerDishFact, null, null));
            Assert.AreEqual(string.Empty, DateSpots.SceneFact(DialogueBridge.ScreenMoodFact, null, null), "不在電影院是空字串");
            Assert.IsNull(DateSpots.SceneFact("held_drink", null, null), "其他函式有自己的接法");
        }

        /// <summary>
        /// 會等的 <c>&lt;&lt;event&gt;&gt;</c>：一般的動作當下就做完（和原本一樣）；登記了 ContinueAfter 的動作，等那個工作做完才往下；
        /// 對話被停掉時不再等；打錯字的動作記警告、不等。
        /// </summary>
        [UnityTest]
        public IEnumerator EventAction_WaitsOnlyForWorkTheEventRegisters_AndStopsWaitingWhenTheDialogueStops()
        {
            var stop = new CancellationTokenSource();
            TaskCompletionSource<bool> work = null;
            DialogueBridge bridge = null;
            bridge = new DialogueBridge(NewSession(), new FirstOption(), null, name =>
            {
                if (name == "quick") return true;
                if (name != "slow") return false;
                bridge.ContinueAfter(work.Task);
                return true;
            }, stop.Token);

            Assert.IsTrue(bridge.EventActionAsync("quick").IsCompleted, "一般的動作：當下就做完");
            LogAssert.Expect(LogType.Warning, new Regex("typo"));
            Assert.IsTrue(bridge.EventActionAsync("typo").IsCompleted, "不認得的動作：記警告、不等");

            work = new TaskCompletionSource<bool>();
            Task slow = bridge.EventActionAsync("slow");
            Assert.IsFalse(slow.IsCompleted, "要花時間的動作：還沒做完");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsFalse(slow.IsCompleted);
            work.SetResult(true);
            float until = Time.realtimeSinceStartup + 5f;
            while (!slow.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(slow.IsCompleted, "做完了才往下");
            Assert.IsTrue(bridge.EventActionAsync("quick").IsCompleted, "只對登記的那一句有效");

            work = new TaskCompletionSource<bool>();
            Task stopped = bridge.EventActionAsync("slow");
            Assert.IsFalse(stopped.IsCompleted);
            stop.Cancel();
            // 停掉之後的收尾排在之後的某一幀（不在 Cancel 裡面直接往下跑）：用時間等
            until = Time.realtimeSinceStartup + 5f;
            while (!stopped.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(stopped.IsCompleted, "對話被停掉：不再等（工作還沒做完）");
            Assert.IsFalse(work.Task.IsCompleted);
            stop.Dispose();
        }

        // ---- 內容清單 ----

        [Test]
        public void RestaurantAndCinemaDates_AreRegistered_LikeTheAquariumDate()
        {
            ContentLibrary library = Library();
            List<EventDefinition> events = library.EventDefinitions();
            EventDefinition aquarium = events.Single(e => e.id == E16AquariumDate.EventId);
            foreach ((string id, string location, string node) in new[]
                     {
                         (E17RestaurantDate.EventId, RestaurantSpec.LocationId, E17RestaurantDate.Node),
                         (E18CinemaDate.EventId, CinemaSpec.LocationId, E18CinemaDate.Node),
                     })
            {
                EventDefinition e = events.SingleOrDefault(x => x.id == id);
                Assert.IsNotNull(e, $"內容清單裡沒有 {id}");
                Assert.IsTrue(EventRunner.HasScript(id), $"{id} 沒有事件腳本");
                CollectionAssert.AreEqual(new[] { location }, e.locationIds);
                Assert.AreEqual(aquarium.requiredPrivacy, e.requiredPrivacy, "Public（和 E16 一樣）");
                Assert.AreEqual(aquarium.requiresCharacterPresent, e.requiresCharacterPresent, "她要在場");
                Assert.AreEqual(aquarium.minimumStage, e.minimumStage);
                Assert.AreEqual(aquarium.maximumStage, e.maximumStage);
                Assert.AreEqual(aquarium.chance, e.chance);
                Assert.AreEqual(aquarium.oncePerSave, e.oncePerSave);
                Assert.AreEqual(aquarium.cooldownDays, e.cooldownDays);
                CollectionAssert.IsEmpty(e.periods, "什麼時候開由約會地點表決定，事件本身不限時段");
                Assert.IsFalse(CommuteLoop.IsAutoEvent(id), $"{id} 只由通勤流程在你坐下時開始");
                CollectionAssert.Contains(library.dialogue.NodeNames, node, $"對話專案裡沒有 {node}");
                LocationDefinition place = library.FindLocation(location);
                Assert.IsNotNull(place);
                Assert.AreEqual(LocationPrivacy.Public, place.privacy);
                Assert.IsTrue(place.hasPassengers);
            }
        }
    }
}
