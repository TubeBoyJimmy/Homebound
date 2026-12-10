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
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Phone;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 【自動測試】第八批第三波（flow）：把星期六、新去處、買和送、打工接進每天、每週的流程——真的 Boot 場景、真的通勤流程，
    /// 加上一套很小的假「她的事」（<see cref="Fixture"/>）和兩個用程式蓋的假去處（只有地板、start、heroine_start、出口、活動點；
    /// 一個是新的約會去處 flowtest_venue，一個是百貨 department_store 的三個櫃位）。對話的假節點在 Dialogue/Flow/Fixture_Flow.yarn 和 Fixture_Story.yarn。
    /// <list type="number">
    /// <item>⓪ 車上找她聊天、聊完主動約今天下車後去哪裡 → 她答應 → 選去處（照表列出，假去處也在）→ 到那裡；今天已經問過就不再出現。</item>
    /// <item>① 平日在車上約星期六 → 她答應 → 星期五結束後是星期六、選單有「和她出門」→ 先去百貨買一樣 → 到去處 → 做兩件事（第三件不能做）
    /// → 送禮物（收下）→ 離開、評分裡有禮物和做的事 → 道別 → 回家 → 總結。</item>
    /// <item>② 她拒絕約星期六（朋友：還太早）→ 好好接受 → 星期六的選單沒有「和她出門」。</item>
    /// <item>③ 下班後一個人去百貨買一樣東西 → 錢少了、包包多一樣（買不起的變灰）→ 存檔再讀回來還在。</item>
    /// <item>④ 星期六打工 → 收入照杯數。</item>
    /// <item>⑤ 約好了卻選「在家休息」→ 約取消、信任減一點、有她的訊息。</item>
    /// <item>⑥ 沒有「她的事」的資料時，星期五之後照舊是星期一。</item>
    /// <item>假去處：沒有約會座位也走得完（做完第一件事才可以離開）、錢不夠的事不能做。</item>
    /// </list>
    /// </summary>
    public class FlowPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string Tag = "【自動測試】";
        const string FakeVenue = "flowtest_venue";
        const string Store = ShopCounters.DepartmentStore;
        const string AskToday = "下車之後，要不要一起去哪裡坐坐？";
        const string AskSaturday = "這個星期六有空嗎？想約你出去走走。";
        /// <summary>朋友的時候，約星期六的那一句（第八批 W4-E：你開口的那一句照階段不一樣，朋友是順口一提）。</summary>
        const string AskSaturdayFriends = "對了，這個星期六……要不要出去走走？";
        const string EndChat = "今天就聊到這裡。";
        const string GoodbyeDating = "路上小心。車上見。";
        const string GiveIt = "（把準備的東西拿給她）";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _savePath;
        GameObject _templates;
        readonly List<LocationDefinition> _added = new List<LocationDefinition>();

        // ---- 假資料 ----

        /// <summary>【自動測試】四件事、三個話題、一段隨便聊聊、四個去處（咖啡廳、公園、假去處、百貨）、五樣東西、幾筆回憶。</summary>
        public static StoryCatalog Fixture()
        {
            FactData Fact(string id, string category, string note) => new FactData
            {
                id = id, category = category, depth = 1, minStage = 1, note = Tag + note, learn = new List<string> { "topic", "date" },
            };
            TopicData Topic(string id, string fact, string prompt) => new TopicData
            {
                id = id, prompt = Tag + prompt, fact = fact, minStage = 1, where = new List<string> { "platform", "train", "date" }, node = "Fixture_Topic_" + id,
            };
            ActivityData Act(string id, string name, int cost, string node, string fitFact = null) => new ActivityData
            {
                id = id, name = Tag + name, cost = cost, reveals = "", node = node,
                fit = fitFact == null ? new List<FitData>() : new List<FitData> { new FitData { fact = fitFact, score = 1 } },
            };
            ItemData Item(string id, string name, int price, string tag, int minStage = 1, string fitFact = null) => new ItemData
            {
                id = id, name = Tag + name, price = price, shop = Store, tags = new List<string> { tag }, minStage = minStage, wishFact = "",
                fit = fitFact == null ? new List<FitData>() : new List<FitData> { new FitData { fact = fitFact, score = 3 } },
            };
            MemoryData Memory(string id, string kind, string venue) => new MemoryData { id = id, kind = kind, venue = venue, title = Tag + id, text = Tag + "那一天。", callbackNode = "" };
            var data = new StoryContentData
            {
                facts = new FactsFile
                {
                    version = 1,
                    facts =
                    {
                        Fact("fixture_likes_cocoa", "Like", "最喜歡熱可可"), Fact("fixture_works_planning", "Daily", "在公司做企劃"),
                        Fact("fixture_likes_window", "Like", "喜歡靠窗"), Fact("fixture_flow_likes_far", "Like", "喜歡看遠的地方"),
                    },
                },
                topics = new TopicsFile
                {
                    version = 1,
                    topics = { Topic("ask_drink", "fixture_likes_cocoa", "你平常都喝什麼？"), Topic("ask_work", "fixture_works_planning", "你做什麼工作？"), Topic("ask_window", "fixture_likes_window", "你喜歡坐哪裡？") },
                },
                smallTalk = new SmallTalkFile { version = 1, lines = { new SmallTalkData { id = "weather", minStage = 1, where = { "platform", "train", "date" }, node = "Fixture_SmallTalk_weather" } } },
                venues = new VenuesFile
                {
                    version = 1,
                    venues =
                    {
                        new VenueData { id = "cafe", name = Tag + "咖啡廳", cost = 1600, afterWork = true, saturday = true, activities = { Act("order_for_her", "幫她點", 0, "Fixture_Act_cafe_order_for_her"), Act("barista_for_her", "你沖給她", 0, "") } },
                        new VenueData { id = "park", name = Tag + "公園", cost = 0, afterWork = true, saturday = true, activities = { Act("stroll", "散步", 0, ""), Act("bench", "長椅", 0, "") } },
                        new VenueData
                        {
                            id = FakeVenue, name = Tag + "假去處", cost = 800, afterWork = true, saturday = true,
                            activities = { Act("view", "看遠方", 0, "Fixture_Act_flowtest_view", "fixture_flow_likes_far"), Act("stall", "玩攤位", 500, "Fixture_Act_flowtest_stall"), Act("bench", "坐一下", 0, "Fixture_Act_flowtest_bench") },
                        },
                        new VenueData
                        {
                            id = Store, name = Tag + "百貨", cost = 0, afterWork = true, saturday = true,
                            activities = { Act("gift_corner", "逛禮品區", 0, "Fixture_Act_department_store_gift_corner"), Act("book_corner", "逛書店角", 0, ""), Act("sweets_counter", "看甜點櫃", 0, "") },
                        },
                    },
                },
                items = new ItemsFile
                {
                    version = 1,
                    items =
                    {
                        Item("fixture_mug", "馬克杯", 1200, "cute", fitFact: "fixture_flow_likes_far"),
                        Item("fixture_ring", "很貴的戒指", 99999, "accessory"),
                        Item("fixture_vase", "戀人才收的花瓶", 1000, "flower", minStage: 5),
                        Item("fixture_book", "散文集", 900, "book"),
                        Item("fixture_cake", "小蛋糕", 600, "sweet"),
                    },
                },
                memories = new MemoriesFile
                {
                    version = 1,
                    memories =
                    {
                        Memory("first_cafe", "FirstVisit", "cafe"), Memory("first_" + FakeVenue, "FirstVisit", FakeVenue),
                        Memory("unforgettable_" + FakeVenue, "Unforgettable", FakeVenue), Memory("first_" + Store, "FirstVisit", Store),
                    },
                },
            };
            return new StoryCatalog(data);
        }

        /// <summary>【自動測試】假去處的建造器：一塊地板、start、heroine_start（並肩 0.8 公尺）、一個背景人物的位置、三個活動點（相隔 3 公尺）。</summary>
        public sealed class FakeVenueBuilder : LocationBuilder
        {
            public override void Build(LocationRoot root)
            {
                GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = Tag + "地板";
                floor.transform.SetParent(root.transform, false);
                floor.transform.localPosition = new Vector3(0f, -0.05f, 4f);
                floor.transform.localScale = new Vector3(12f, 0.1f, 12f);
                root.SetWalkable(new RectWalkableArea().AddArea(-5.5f, 5.5f, -0.5f, 9.5f));
                root.AddSpawn(LocationRoot.DefaultSpawnId, Vector3.zero, 0f);
                root.AddSpawn("heroine_start", new Vector3(0.8f, 0f, 0f), 0f);
                root.AddPassengerSpot(PassengerPose.Stand, new Vector3(4.5f, 0f, 9f), 180f);
                string[] ids = root.Id == Store ? new[] { ShopCounters.GiftCorner, ShopCounters.BookCorner, ShopCounters.SweetsCounter } : new[] { "view", "stall", "bench" };
                for (int i = 0; i < ids.Length; i++)
                {
                    float x = -3f + 3f * i;
                    ActivitySpot.Create(root.transform, ids[i], Tag + ids[i], new Vector3(x - 0.4f, 0f, 5f), 0f, new Vector3(x + 0.4f, 0f, 5f), 0f,
                        new Vector3(x, 1.4f, 8f), new Vector3(x + 1.2f, 1.45f, 3.5f));
                }
            }
        }

        /// <summary>把一個假的地點登記進內容清單（測試結束時拿掉）。模板放在停用的物件底下，複製出來時才建（和真的 prefab 一樣）。</summary>
        LocationDefinition RegisterFakeLocation(string id)
        {
            if (_templates == null)
            {
                _templates = new GameObject(Tag + "假地點的模板");
                _templates.SetActive(false);
            }
            var template = new GameObject(Tag + "地點 " + id);
            template.transform.SetParent(_templates.transform, false);
            template.AddComponent<FakeVenueBuilder>();
            template.AddComponent<LocationRoot>();
            var definition = ScriptableObject.CreateInstance<LocationDefinition>();
            definition.id = id;
            definition.displayName = Tag + id;
            definition.privacy = LocationPrivacy.Public;
            definition.hasPassengers = true;
            definition.prefab = template;
            Root.Content.locations.Add(definition);
            _added.Add(definition);
            return definition;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, Tag + "flow_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = Fixture();
            yield return LoadBoot();
            RegisterFakeLocation(FakeVenue);
            RegisterFakeLocation(Store);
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
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            foreach (LocationDefinition d in _added)
            {
                if (root != null && root.Content != null) root.Content.locations.Remove(d);
                if (d != null) Object.Destroy(d);
            }
            _added.Clear();
            if (_templates != null) Object.Destroy(_templates);
            _templates = null;
            DateSpots.ResetRegistry();
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = StoryCatalog.Empty;
        }

        // ---- ⓪ 車上主動約她今天 ----

        [UnityTest]
        public IEnumerator TrainChat_AskHerOutToday_PickTheVenueFromTheTable_AndGoThere()
        {
            var seen = new List<string>();
            SetHer(RelationshipStage.Dating, 30, 30, 10);
            DepartureData hers = NextWeekdaySheRides(null);
            yield return StartHerDay(hers, Mood.Neutral);
            yield return Board();

            Assert.IsTrue(Loop.TryStartTrainChat(out string why), why);
            yield return PlayToEnd(seen, new[] { AskToday, "去" + Tag + "假去處吧。（兩個人 800 圓）", EndChat });
            Assert.IsTrue(seen.Any(l => l == "【選】" + AskToday), "聊完話題之後有「下車之後」的選項：" + string.Join("／", seen));
            CompanionPlan plan = State.Company.Current;
            Assert.IsNotNull(plan, "她答應了（go_out）：今天同行");
            Assert.AreEqual("go_out", plan.RequestId, "曖昧以上走 go_out（和 E11 一樣的請求）");
            Assert.AreEqual(FakeVenue, plan.DestinationId, "選去處的選單照表列出（新登記的假去處也在），選了就換過去");
            Assert.IsTrue(_menus.Any(m => m.Contains("站前那家咖啡廳。（兩個人 1,600 圓）") && m[0].StartsWith("站前那家咖啡廳")), "咖啡廳還是第一個；有資料時寫兩個人要花多少");

            yield return RideHomeAndAlight();
            yield return Press("出站");
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase);
            Assert.AreEqual(FakeVenue, Root.Location.Id);
            Assert.IsNotNull(State.Story.CurrentDate, "到了就是一次約會");
            Assert.AreEqual(3, Loop.ActivityMarkers.Count, "三個活動點都有標記");
            Assert.IsNotNull(CharacterActor.Find(Heroine), "她和你一起到");
        }

        /// <summary>
        /// 車上聊天的開場不能每天一樣（2026-12-10：做日常的幫手實測，現有對話裡靠 visited_count 輪流的開場在遊戲裡每天都是第一種）。
        /// 同樣的階段、心情，連續三個她搭車的日子找她聊：她開口的第一句要三種輪流。原因是 Yarn 內建的變數儲存用整數讀不到次數（見 HbVariableStorage）。
        /// </summary>
        [UnityTest]
        public IEnumerator TrainChat_HerFirstLine_ChangesFromDayToDay()
        {
            SetHer(RelationshipStage.Friends, 30, 20, 8);
            var openings = new List<string>();
            for (int i = 0; i < 3; i++)
            {
                var seen = new List<string>();
                DepartureData hers = NextWeekdaySheRides(null);
                yield return StartHerDay(hers, Mood.Neutral);
                yield return Board();
                Assert.IsTrue(Loop.TryStartTrainChat(out string why), $"第 {i + 1} 次：{why}");
                yield return PlayToEnd(seen, new[] { EndChat });
                string first = seen.FirstOrDefault(l => !l.StartsWith("（") && !l.StartsWith("【選】"));
                Assert.IsNotNull(first, "她有開口：" + string.Join("／", seen));
                openings.Add(first);
                yield return FinishDay();
                Loop.ContinueToNextDay();
                yield return WaitForSwitch();
            }
            Assert.AreEqual(3, openings.Distinct().Count(), "連續三天找她聊，她的第一句要輪流三種：" + string.Join("／", openings));

            // 次數跟著存檔走：存起來、讀回來還在（不然每次開遊戲又從第一種開始）
            SaveData saved = State.Capture();
            DialogueCounter counter = saved.dialogueCounters.FirstOrDefault(c => c.name == "TrainChat_Start");
            Assert.IsNotNull(counter, "存檔裡有車上聊天的次數：" + string.Join("、", saved.dialogueCounters.Select(c => c.name + "=" + c.count)));
            Assert.AreEqual(3, counter.count);
            SaveData roundTrip = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(saved));
            GameState restored = GameState.Restore(roundTrip, Root.Content.EventDefinitions(), Root.Content.ConsentDefinitions(), Root.Content.RouteSettings(), Fixture());
            Assert.AreEqual(3, restored.DialogueCounters.First(c => c.name == "TrainChat_Start").count, "讀檔之後次數還在");
            // 舊的存檔沒有這一欄：讀得進來，次數是空的
            roundTrip.dialogueCounters = null;
            Assert.AreEqual(0, GameState.Restore(roundTrip, Root.Content.EventDefinitions(), Root.Content.ConsentDefinitions(), Root.Content.RouteSettings(), Fixture()).DialogueCounters.Count);
        }

        [UnityTest]
        public IEnumerator TrainChat_AskedTodayInE11_TheOptionIsGone()
        {
            var seen = new List<string>();
            SetHer(RelationshipStage.Dating, 30, 30, 10);
            DepartureData hers = NextWeekdaySheRides(null);
            yield return StartHerDay(hers, Mood.Tired);
            yield return Board();
            StartEvent(E11AfterWorkInvite.EventId);
            yield return PlayToEnd(seen, new[] { "今天下車之後，要不要再一起去哪裡坐坐？", "好，那下次再說。今天早點休息。" });
            Assert.IsNull(State.Company.Current, "她累了，說下次");

            Assert.IsTrue(Loop.TryStartTrainChat(out string why), why);
            yield return ContinueUntilChoiceOrEnd(seen);
            yield return Choose(View.Options[0]); // 話題（或隨便聊聊）
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsTrue(View.IsChoosing, "聊完之後的選單");
            CollectionAssert.DoesNotContain(View.Options, AskToday, "今天已經問過同一個請求：不再出現（白目的那一步不給你走）");
            CollectionAssert.Contains(View.Options, AskSaturday, "星期六是另一個請求");
            CollectionAssert.Contains(View.Options, EndChat);
            yield return PlayToEnd(seen, new[] { EndChat });
        }

        // ---- ① 約星期六 → 星期六出門 ----

        [UnityTest]
        public IEnumerator Saturday_AskOnTheTrain_SheAgrees_ShopFirst_TwoThings_Gift_Farewell_Home_Summary()
        {
            var seen = new List<string>();
            SetHer(RelationshipStage.Dating, 40, 40, 15);
            State.Story.Earn(0, 20000, Tag);
            DepartureData hers = NextWeekdaySheRides(Weekday.Friday);
            int friday = State.Clock.Day;
            yield return StartHerDay(hers, Mood.Neutral);
            yield return Board();

            // 車上：約這個星期六 → 她答應 → 選去處（星期六開的；寫可以做的事和花費）
            Assert.IsTrue(Loop.TryStartTrainChat(out string why), why);
            yield return PlayToEnd(seen, new[] { AskSaturday, EndChat }, label => label.StartsWith(Tag + "假去處（"));
            Assert.IsTrue(State.Story.HasSaturdayPlan(friday + 1), "這個星期六約好了：" + string.Join("／", seen));
            Assert.AreEqual(FakeVenue, State.Story.SaturdayPlanVenue);
            Assert.IsTrue(_menus.Any(m => m.Any(o => o.StartsWith(Tag + "假去處（") && o.Contains("看遠方") && o.Contains("兩個人 800 圓"))), "星期六的去處寫可以做的事和花費");
            StringAssert.Contains("和她去" + Tag + "假去處", Root.Phone.SaturdayPlanLine(), "手機看得到星期六的約");
            Assert.IsNull(State.Company.Current, "約的是星期六：今天下車後她照舊回家");

            // 星期五結束：總結寫著星期六的約；隔天是星期六
            yield return FinishDay();
            StringAssert.Contains("星期六（第 " + (friday + 2) + " 天）：和她去", Loop.Summary);
            Loop.ContinueToNextDay();
            yield return WaitForSwitch();
            Assert.AreEqual(friday + 1, State.Clock.Day, "星期五之後是星期六（有她的事的資料時）");
            Assert.AreEqual(CommutePhase.Saturday, Loop.Phase);
            yield return WaitUntil(() => View.IsChoosing, "星期六的選單");
            StringAssert.StartsWith("和她出門：去" + Tag + "假去處", View.Options[0], "約好了：第一個是和她出門");
            CollectionAssert.Contains(View.Options, FlowTexts.ShopThenOutingLabel);
            CollectionAssert.Contains(View.Options, FlowTexts.RestLabel);

            // 先去百貨，再去找她：禮品區買一樣
            yield return Choose(FlowTexts.ShopThenOutingLabel);
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.Shopping, Loop.Phase);
            Assert.IsNull(CharacterActor.Find(Heroine), "一個人逛：她不在");
            Assert.AreEqual(FlowSpec.SaturdayShoppingMinute, State.Clock.MinuteOfDay, "星期六的時鐘跟著去的地方走：到百貨是上午十一點");
            int money = State.Story.Money;
            yield return PressMarker(ShopCounters.GiftCorner);
            yield return WaitUntil(() => View.IsChoosing, "禮品區的選單");
            Assert.AreEqual(Tag + "馬克杯　1,200 圓", View.Options[0], "買得起的在前面");
            int ring = View.Options.ToList().FindIndex(o => o.StartsWith(Tag + "很貴的戒指"));
            Assert.GreaterOrEqual(ring, 0, "買不起的也列出來");
            StringAssert.Contains("錢不夠，還差", View.Options[ring]);
            Assert.IsFalse(View.IsOptionEnabled(ring), "買不起的變灰（選不了）");
            Assert.IsFalse(View.Options.Any(o => o.Contains("花瓶")), "關係還不到的不列");
            yield return Choose(Tag + "馬克杯　1,200 圓");
            yield return null;
            Assert.AreEqual(money - 1200, State.Story.Money);
            CollectionAssert.AreEqual(new[] { "fixture_mug" }, State.Story.Inventory);
            yield return Press("離開");

            // 到了去處：旁白帶過路程 → 一般的約會（沒有約會的座位，活動點）
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase);
            Assert.AreEqual(FakeVenue, Root.Location.Id);
            Assert.IsTrue(State.Company.IsWith(Heroine, friday + 1), "星期六的約變成同行（那一天）");
            Assert.AreEqual(FlowSpec.SaturdayVenueMinute(FakeVenue), State.Clock.MinuteOfDay, "到了去處：時鐘是那個去處的時刻（沒有列的去處是下午兩點）");
            Assert.AreEqual(friday + 1, State.Clock.Day, "還是星期六");
            yield return WaitForEvent(FlowSaturdayArriveEvent.EventId);
            yield return PlayToEnd(seen);
            Assert.IsTrue(seen.Any(l => l.StartsWith("（星期六。")), "一句旁白帶過路程");
            DateSession date = State.Story.CurrentDate;
            Assert.IsNotNull(date);
            Assert.AreEqual(friday + 1, date.Day);

            // 第一件：看遠方（對話、話題、把準備的東西拿給她）
            yield return PressMarker("view");
            yield return WaitForEvent(FlowActivityEvent.EventId);
            Assert.AreEqual("view", Loop.CurrentActivityId, "拍照的幫手查得到現在在哪個活動點");
            yield return PlayToEnd(seen, new[] { Tag + "風好舒服。", GiveIt });
            CollectionAssert.Contains(date.Activities, "view");
            Assert.IsEmpty(State.Story.Inventory, "禮物交出去了");
            Assert.IsTrue(State.Story.Gifts.Any(g => g.item == "fixture_mug" && g.accepted), "她收下了");
            Assert.IsTrue(Loop.LastGift != null && Loop.LastGift.Outcome == GiftOutcome.Accepted);

            // 第二件：玩攤位（500 圓）
            money = State.Story.Money;
            yield return PressMarker("stall");
            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen);
            Assert.AreEqual(money - 500, State.Story.Money, "活動的錢照 venues.json");
            CollectionAssert.AreEqual(new[] { "view", "stall" }, date.Activities);

            // 第三件：今天差不多了
            yield return PressMarker("bench");
            yield return null;
            Assert.IsNull(State.ActiveEvent, "第三件不能做");
            StringAssert.Contains("今天差不多了", Loop.LastMessage);
            Assert.AreEqual(2, date.Activities.Count);

            // 離開：評分裡有禮物和做的事 → 送她到路口 → 回家 → 總結
            yield return Press("離開");
            DateScore score = State.Story.LastDate;
            Assert.IsNotNull(score);
            CollectionAssert.AreEqual(new[] { "view", "stall" }, score.Activities);
            Assert.AreEqual(State.Story.Rules.giftPointsGreat, score.PointsOf("禮物"), "合她的禮物算進約會的評分：" + score.Describe());
            Assert.GreaterOrEqual(State.Clock.MinuteOfDay, FlowSpec.SaturdayEveningMinute, "離開去處、送她到路口時天已經黑了");
            Assert.AreEqual(friday + 1, State.Clock.Day, "時鐘往後調不會跨到隔天");
            yield return WaitForEvent(E9Farewell.EventId);
            yield return PlayToEnd(seen, new[] { GoodbyeDating });
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "她回家了");
            yield return FinishDay();
            StringAssert.Contains("（星期六）結束", Loop.Summary);
            StringAssert.Contains("和她去了" + Tag + "假去處", Loop.Summary);
            StringAssert.Contains("禮物：" + Tag + "馬克杯（她收下了）", Loop.Summary);
            StringAssert.Contains("今天收入 +0 圓", Loop.Summary, "星期六沒有上班的收入");
            Assert.IsTrue(State.Phone.Messages.Any(m => m.day == friday + 1), "那天晚上她傳了訊息");
            Loop.ContinueToNextDay();
            yield return WaitForSwitch();
            Assert.AreEqual(friday + 3, State.Clock.Day, "星期六之後是星期一（星期日照舊跳過）");
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
        }

        // ---- ② 她說「還太早」 ----

        [UnityTest]
        public IEnumerator Saturday_SheSaysTooEarly_YouAcceptIt_NoOutingOnSaturday()
        {
            var seen = new List<string>();
            SetHer(RelationshipStage.Friends, 20, 20, 5);
            DepartureData hers = NextWeekdaySheRides(Weekday.Friday);
            int friday = State.Clock.Day;
            yield return StartHerDay(hers, Mood.Neutral);
            yield return Board();
            int trust = Her.trust;
            Assert.IsTrue(Loop.TryStartTrainChat(out string why), why);
            yield return PlayToEnd(seen, new[] { AskSaturdayFriends, "好，那下次再約。", EndChat });
            Assert.IsTrue(seen.Any(l => l.Contains("好像還有點早")), "朋友：她說還太早（R6）：" + string.Join("／", seen));
            Assert.Greater(Her.trust, trust, "好好接受了拒絕：信任增加（R10）");
            Assert.IsFalse(State.Story.HasSaturdayPlan(friday + 1));

            yield return FinishDay();
            Loop.ContinueToNextDay();
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.Saturday, Loop.Phase);
            yield return WaitUntil(() => View.IsChoosing, "星期六的選單");
            Assert.IsFalse(View.Options.Any(o => o.StartsWith("和她出門")), "沒有約：沒有「和她出門」");
            Assert.AreNotEqual(FlowTexts.RestLabel, View.Options[0], "第一個不是在家休息");
            Assert.AreEqual(FlowTexts.RestLabel, View.Options.Last());
            yield return Choose(FlowTexts.RestLabel);
            yield return WaitUntil(() => Loop.Phase == CommutePhase.DaySummary, "在家休息：直接結束這一天");
            StringAssert.Contains("在家休息", Loop.Summary);
            Assert.IsFalse(State.Phone.Messages.Any(m => m.day == friday + 1), "沒有約，就沒有放鴿子的訊息");
        }

        // ---- ③ 一個人逛百貨、存檔再讀回來 ----

        [UnityTest]
        public IEnumerator Store_AloneAfterWork_BuyOne_MoneyAndBag_SurviveSaveAndLoad()
        {
            SetHer(RelationshipStage.Friends, 20, 20, 5);
            State.Story.Earn(0, 1000, Tag);
            DepartureData hers = NextWeekdaySheRides(null);
            yield return StartHerDay(hers, Mood.Neutral);
            yield return Board();
            yield return RideHomeAndAlight();
            yield return Press("出站");
            yield return WaitUntil(() => View.IsChoosing, "出站：回家，或去百貨");
            CollectionAssert.AreEqual(new[] { FlowTexts.ExitGoHome, FlowTexts.ExitGoShopping }, View.Options, "第一個照舊是回家");
            yield return Choose(FlowTexts.ExitGoShopping);
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.Shopping, Loop.Phase);
            Assert.AreEqual(3, Loop.ActivityMarkers.Count, "三個櫃位");
            Assert.IsTrue(Loop.ActivityMarkers.All(m => m.IsShopCounter));

            int money = State.Story.Money;
            yield return PressMarker(ShopCounters.BookCorner);
            yield return WaitUntil(() => View.IsChoosing, "書店角的選單");
            Assert.AreEqual(Tag + "散文集　900 圓", View.Options[0]);
            Assert.AreEqual(FlowTexts.NotBuying, View.Options.Last(), "最後是不買了");
            yield return Choose(Tag + "散文集　900 圓");
            yield return null;
            Assert.AreEqual(money - 900, State.Story.Money, "錢少了");
            CollectionAssert.AreEqual(new[] { "fixture_book" }, State.Story.Inventory, "包包多一樣");
            Root.Phone.ShowPage(PhoneView.Page.Bag);
            StringAssert.Contains(Tag + "散文集", Root.Phone.BuildBagText(), "手機的包包那一頁看得到");

            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Street, Loop.Phase, "逛完回家");
            yield return FinishDay();
            StringAssert.Contains("買了：" + Tag + "散文集", Loop.Summary);
            Assert.IsTrue(Loop.LastSaveSucceeded);
            SaveData saved = SaveSlot.Read(out string error);
            Assert.IsNotNull(saved, error);
            GameState restored = GameState.Restore(saved, Root.Content.EventDefinitions(), Root.Content.ConsentDefinitions(), Root.Content.RouteSettings(), Fixture());
            CollectionAssert.AreEqual(new[] { "fixture_book" }, restored.Story.Inventory, "存檔再讀回來還在");
            Assert.AreEqual(State.Story.Money, restored.Story.Money);
        }

        // ---- ④ 打工 ----

        [UnityTest]
        public IEnumerator Saturday_Shift_PayFollowsTheCups()
        {
            SetHer(RelationshipStage.Friends, 20, 20, 5);
            yield return StartOnSaturday();
            yield return WaitUntil(() => View.IsChoosing, "星期六的選單");
            string shift = View.Options.First(o => o.StartsWith("去站前的咖啡廳打工"));
            int money = State.Story.Money;
            yield return Choose(shift);
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.Shift, Loop.Phase);
            Assert.AreEqual(FlowSpec.SaturdayShiftMinute, State.Clock.MinuteOfDay, "星期六打工：到店是上午十點半");
            yield return WaitUntil(() => Loop.ShiftRunning, "開店了");
            Assert.IsNull(CharacterActor.Find(Heroine), "打工的時候她不在");
            Assert.IsTrue(CafeBar.Current.IsOpen, "吧台開著");
            var great = new DrinkResult(DrinkKind.Espresso, DrinkGrade.Great, DrinkTaste.Balanced, DrinkNotes.None, 18f, 36f, 27f, 1f);
            var good = new DrinkResult(DrinkKind.PourOver, DrinkGrade.Good, DrinkTaste.Balanced, DrinkNotes.None, 15f, 250f, 180f, 1f);
            Loop.RecordShiftCup(great, true);
            Loop.RecordShiftCup(good, true);
            Loop.RecordShiftCup(great, false); // 沒有點單、自己喝掉的不算
            Assert.AreEqual(2, Loop.ShiftCups);
            Assert.AreEqual(1, Loop.ShiftGreatCups);
            PressButton bell = CafeBar.Current.Station.transform.Find(E14BarShift.BellName).GetComponent<PressButton>();
            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Shift, Loop.Phase, "還在打工時不能走：先按鈴");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, bell)).Accepted);
            yield return WaitForSwitch();
            Assert.IsFalse(Loop.ShiftRunning, "按鈴收工");
            StoryRules rules = State.Story.Rules;
            int pay = 2 * rules.shiftPayPerCup + 1 * rules.shiftPayGreatBonus;
            Assert.AreEqual(money + pay, State.Story.Money, "收入照杯數：一杯 900、很好的另外 300");
            yield return Press("離開");
            yield return FinishDay();
            StringAssert.Contains($"在咖啡廳打工：出了 2 杯（很好的 1 杯），賺了 {CommuteLoop.Yen(pay)}", Loop.Summary);
            StringAssert.Contains("今天收入 +" + CommuteLoop.Yen(pay), Loop.Summary);
        }

        // ---- ⑤ 放鴿子 ----

        [UnityTest]
        public IEnumerator Saturday_PlannedButStayHome_PlanCancelled_SheSendsAMessage()
        {
            SetHer(RelationshipStage.Dating, 40, 40, 15);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            DepartureData hers = NextWeekdaySheRides(Weekday.Friday);
            int friday = State.Clock.Day;
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            yield return null;
            StringAssert.StartsWith("約好了", Loop.DebugPlanSaturday(), "除錯面板 Ctrl+F11：照樣要她答應");
            Assert.IsTrue(State.Story.HasSaturdayPlan(friday + 1));
            int trust = Her.trust;
            yield return StartOnSaturday(friday + 1);
            yield return WaitUntil(() => View.IsChoosing, "星期六的選單");
            StringAssert.StartsWith("和她出門", View.Options[0]);
            yield return Choose(FlowTexts.RestLabel);
            yield return WaitUntil(() => View.IsChoosing && View.Options.Contains(FlowTexts.NoShowAnyway), "先問一次：真的不去嗎");
            Assert.AreEqual(FlowTexts.NoShowBack, View.Options[0], "第一個是「還是去找她」");
            yield return Choose(FlowTexts.NoShowAnyway);
            yield return WaitUntil(() => Loop.Phase == CommutePhase.DaySummary, "在家休息");
            Assert.IsFalse(State.Story.HasSaturdayPlan(friday + 1), "約取消了");
            Assert.AreEqual(trust - State.Story.Rules.saturdayNoShowTrust, Her.trust, "信任減一點（不是懲罰的玩法）");
            PhoneMessage message = State.Phone.Messages.Last();
            Assert.AreEqual(friday + 1, message.day);
            Assert.AreEqual(FlowTexts.NoShowMessage(friday + 1), message.text, "她晚上傳了一則訊息（不是責怪的口氣）");
            StringAssert.Contains("沒有去和她約好的", Loop.Summary);
        }

        // ---- ⑥ 沒有資料時照舊跳過 ----

        [UnityTest]
        public IEnumerator NoStoryData_FridayIsFollowedByMonday_AsBefore()
        {
            StoryContent.Override = StoryCatalog.Empty;
            yield return LoadBoot();
            Assert.IsFalse(State.Story.RequirementsActive);
            DepartureData hers = NextWeekdaySheRides(Weekday.Friday);
            int friday = State.Clock.Day;
            yield return StartHerDay(hers, Mood.Neutral);
            yield return Board();
            yield return RideHomeAndAlight();
            yield return Press("出站");
            Assert.IsFalse(View.IsChoosing, "沒有資料：出站不會多出選項");
            Assert.AreEqual(CommutePhase.Street, Loop.Phase);
            yield return FinishDay();
            Assert.AreEqual(friday + 3, State.Clock.Day, "星期五之後照舊是星期一");
            Loop.ContinueToNextDay();
            yield return null;
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
        }

        // ---- 假去處：沒有約會座位也走得完、錢不夠的事不能做 ----

        [UnityTest]
        public IEnumerator FakeVenue_NoSeats_MustDoOneThingBeforeLeaving_CannotAffordTheStall()
        {
            var seen = new List<string>();
            SetHer(RelationshipStage.Dating, 30, 30, 10);
            DepartureData hers = NextWeekdaySheRides(null);
            yield return StartHerDay(hers, Mood.Neutral);
            yield return Board();
            Assert.IsTrue(Loop.TryStartTrainChat(out string why), why);
            yield return PlayToEnd(seen, new[] { AskToday, "去" + Tag + "假去處吧。（兩個人 800 圓）", EndChat });
            yield return RideHomeAndAlight();
            yield return Press("出站");
            Assert.AreEqual(FakeVenue, Root.Location.Id);
            // 錢只剩 300：玩攤位（500）不能做
            State.Story.TrySpend(State.Clock.Day, State.Story.Money - 300, Tag);
            Assert.AreEqual(300, State.Story.Money);
            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase, "還沒一起做任何事：不能走");
            StringAssert.Contains("還沒一起做任何事", Loop.LastMessage);
            yield return PressMarker("stall");
            yield return null;
            Assert.IsNull(State.ActiveEvent);
            StringAssert.Contains("錢不夠", Loop.LastMessage);
            StringAssert.Contains("還差 200 圓", Loop.LastMessage);
            yield return PressMarker("bench");
            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen);
            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Farewell, Loop.Phase, "做完一件事就可以走：送她到路口");
        }

        // ---- 對話說到一半按了離開：被擋下來，約會不能先被結算（2026-12-10 交辦的人實機試玩抓到的）----
        // 原本離開的程式先結束約會、評分、清掉活動的狀態，才檢查現在換不換得了地點：被擋下來時約會已經提早結算，
        // 後面「記得」的選項不算分、活動做完的提示不出現、之後的圓圈都說「這裡要和她一起來才能做」、真的離開時沒有約會的結果。

        [UnityTest]
        public IEnumerator FakeVenue_LeavingInTheMiddleOfAnActivity_IsRefused_AndTheDateIsNotScoredEarly()
        {
            var seen = new List<string>();
            SetHer(RelationshipStage.Dating, 30, 30, 10);
            DepartureData hers = NextWeekdaySheRides(null);
            yield return StartHerDay(hers, Mood.Neutral);
            yield return Board();
            Assert.IsTrue(Loop.TryStartTrainChat(out string why), why);
            yield return PlayToEnd(seen, new[] { AskToday, "去" + Tag + "假去處吧。（兩個人 800 圓）", EndChat });
            yield return RideHomeAndAlight();
            yield return Press("出站");
            Assert.AreEqual(FakeVenue, Root.Location.Id);
            yield return PressMarker("bench");
            yield return WaitForEvent(FlowActivityEvent.EventId);
            Assert.IsNotNull(State.Story.CurrentDate, "約會進行中");
            Assert.IsNull(State.Story.LastDate, "還沒有任何一次約會評過分");

            // 那件事的對話還在進行：按離開
            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase, "對話進行中不能離開");
            StringAssert.Contains("現在不能離開", Loop.LastMessage);
            Assert.IsNotNull(State.Story.CurrentDate, "被擋下來的離開不能把約會結算掉");
            Assert.IsNull(State.Story.LastDate, "還沒有評分");
            Assert.IsNotNull(Loop.CurrentActivitySpot, "那件事還在進行");

            // 對話說完：照常收尾（提示還可以再做一件事），約會還在
            yield return PlayToEnd(seen);
            yield return WaitUntil(() => Loop.CurrentActivitySpot == null, "那件事做完了");
            Assert.AreEqual(FlowTexts.ActivityAfterFirst, Loop.LastMessage, "做完一件事的提示照常出現");
            Assert.IsNotNull(State.Story.CurrentDate);
            CollectionAssert.Contains(State.Story.CurrentDate.Activities, "bench");

            // 真的離開：這時才評分
            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Farewell, Loop.Phase, "做完一件事就可以走：送她到路口");
            Assert.IsNull(State.Story.CurrentDate);
            Assert.IsNotNull(State.Story.LastDate, "離開時約會結束、評分");
            CollectionAssert.Contains(State.Story.LastDate.Activities, "bench");
        }

        // ---- ⑦ 選班次的畫面上用手機約星期六（2026-12-10 自己試玩時發現：選班次的選單和訊息的選項疊在一起，選了訊息的選項也同時選了班次）----

        [UnityTest]
        public IEnumerator Phone_AskSaturdayOnTheDepartureScreen_TheMenuStepsAside_AndComesBack()
        {
            var seen = new List<string>();
            SetHer(RelationshipStage.Dating, 40, 40, 15);
            DepartureData hers = NextWeekdaySheRides(Weekday.Tuesday);
            int day = State.Clock.Day;
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            yield return WaitUntil(() => Loop.Phase == CommutePhase.ChooseDeparture && View.IsChoosing, "選班次的選單");
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            string firstDeparture = View.Options[0];
            int departures = View.Options.Count;
            Assert.IsNull(Root.Phone.WhyCannotAskSaturday(), "選班次的畫面上可以傳訊息");
            Assert.IsTrue(Root.Phone.AskSaturdayByMessage(out string why), why);
            yield return null;
            yield return null;

            // 訊息說完之前：畫面上不會同時有選班次的選項
            float deadline = Time.realtimeSinceStartup + 20f;
            while (State.ActiveEvent != null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (View.IsChoosing)
                {
                    Assert.IsFalse(View.Options.Contains(firstDeparture), "訊息的選項和選班次的選單沒有疊在一起：" + string.Join("／", View.Options));
                    string pick = View.Options.FirstOrDefault(o => o.StartsWith(Tag + "假去處（")) ?? View.Options.First();
                    seen.Add("【選】" + pick);
                    yield return Choose(pick);
                }
                else if (View.IsShowingLine)
                {
                    string line = View.Text;
                    if (View.Continue()) seen.Add(line);
                }
            }
            Assert.IsNull(State.ActiveEvent, "訊息說完了：" + string.Join("／", seen));
            Assert.IsTrue(State.Story.HasSaturdayPlan(StoryState.ComingSaturday(day)), "用手機約好了這個星期六：" + string.Join("／", seen));
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase, "還在選班次的畫面（沒有被訊息的選項順便選走一班車）");

            // 說完之後：選班次的選單回來了，提示裡多了星期六的約；照常可以出發
            yield return WaitUntil(() => View.IsChoosing && View.Options.Contains(firstDeparture), "選班次的選單回來了");
            Assert.AreEqual(departures, View.Options.Count);
            StringAssert.Contains("和她去" + Tag + "假去處", View.Hint, "選班次的提示寫著星期六的約");
            int index = View.Options.ToList().FindIndex(o => o.Contains(GameClock.Format(hers.departureMinute)));
            Assert.GreaterOrEqual(index, 0);
            yield return Choose(View.Options[index]);
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase, "選了班次就出發");
            Assert.AreEqual(hers.id, Loop.Plan.Departure.id);
        }

        // ---- 工具 ----

        readonly List<string[]> _menus = new List<string[]>();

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

        /// <summary>往後找一個她有搭車的平日（weekday 給了就只找那一天）；時鐘設到那一天。</summary>
        DepartureData NextWeekdaySheRides(Weekday? weekday)
        {
            for (int day = State.Clock.Day; day < State.Clock.Day + 70; day++)
            {
                Weekday w = GameClock.WeekdayOf(day);
                if (w == Weekday.Saturday || w == Weekday.Sunday || (weekday.HasValue && w != weekday.Value)) continue;
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail("十週內找不到她搭車的日子");
            return null;
        }

        IEnumerator StartHerDay(DepartureData hers, Mood mood)
        {
            if (Loop.Phase == CommutePhase.Off) Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            State.Relationships.SetMood(Heroine, mood);
        }

        /// <summary>直接從星期六開始（時鐘設到星期六，開始通勤流程 → 星期六的選單）。</summary>
        IEnumerator StartOnSaturday(int? saturday = null)
        {
            int day = saturday ?? StoryState.ComingSaturday(State.Clock.Day);
            if (Loop.Phase == CommutePhase.Off)
            {
                State.Clock.Set(day, FlowSpec.SaturdayStartMinute);
                Loop.Begin();
            }
            else Assert.IsTrue(Loop.DebugJumpToSaturday(), "除錯面板 Ctrl+F9：跳到這個星期六");
            Loop.AutoEventsEnabled = false;
            yield return WaitForSwitch();
            Assert.AreEqual(day, State.Clock.Day);
            Assert.AreEqual(CommutePhase.Saturday, Loop.Phase);
        }

        IEnumerator Board()
        {
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.IsTrue(Loop.TrainArrived, "電車進站了");
            yield return Press("上車");
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase);
        }

        IEnumerator RideHomeAndAlight()
        {
            Loop.AdvanceMinutes(24 * 60);
            Assert.IsTrue(Loop.AtStation && Loop.Station == Loop.Plan.HomeStation, "到住家站");
            yield return Press("下車");
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase);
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

        /// <summary>對準活動點的標記按 E（經過意圖路由器），等淡出淡入。</summary>
        IEnumerator PressMarker(string activityId)
        {
            yield return WaitUntil(() => Loop.CurrentActivitySpot == null && !Root.Locations.IsTransitioning && State.ActiveEvent == null, "上一件事收尾了");
            yield return null;
            ActivityMarker marker = Loop.ActivityMarkers.FirstOrDefault(m => m != null && m.ActivityId == activityId);
            Assert.IsNotNull(marker, $"找不到活動點「{activityId}」的標記（{string.Join("、", Loop.ActivityMarkers.Select(m => m.ActivityId))}）");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, marker)).Accepted);
            yield return WaitForSwitch();
        }

        IEnumerator WaitForEvent(string eventId)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while ((State.ActiveEvent == null || State.ActiveEvent.EventId != eventId) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(State.ActiveEvent, $"事件 {eventId} 應該要開始（{Loop.LastMessage}）");
            Assert.AreEqual(eventId, State.ActiveEvent.EventId);
        }

        IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        /// <summary>把這一天走到當天總結（出站、星期六的選單出現選項時選第一個＝回家）。</summary>
        IEnumerator FinishDay()
        {
            for (int step = 0; step < 40 && Loop.Phase != CommutePhase.DaySummary; step++)
            {
                if (View.IsChoosing)
                {
                    yield return Choose(View.Options[0]);
                    yield return WaitForSwitch();
                    continue;
                }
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
            _menus.Add(View.Options.ToArray());
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, index)).Accepted, $"選「{option}」");
        }

        /// <summary>
        /// 一路走到事件結束：出現選項時，prefer 裡有的就選（照 prefer 的順序），再來是 match 接受的，都沒有就選第一個可以選的。
        /// </summary>
        IEnumerator PlayToEnd(List<string> seen, string[] prefer = null, System.Func<string, bool> match = null)
        {
            for (int step = 0; step < 40; step++)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                if (!View.IsChoosing) break;
                List<string> options = View.Options.ToList();
                string pick = (prefer ?? new string[0]).FirstOrDefault(p => options.Contains(p))
                    ?? (match != null ? options.FirstOrDefault(match) : null)
                    ?? options.Where((o, i) => View.IsOptionEnabled(i)).First();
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
