using System;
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
    /// 約會的去處（M5 第五批）：讀真正的內容清單和台詞檔做的檢查，加上執行時的那一層（對話指令 go_to／can_go／open_spots，R17 的第二層）、
    /// 約會地點表（<see cref="DateSpots"/>）和「看著哪一種魚」的純函式（<see cref="FishGaze.Pick"/>）。
    /// <list type="bullet">
    /// <item>每個替代目的地都是登記過的 Public 地點、在約會地點表裡；主要目的地是 Private 的請求（come_over）沒有替代目的地（R17）。</item>
    /// <item>表裡每個地點都有登記的事件、事件腳本、台詞的開始節點；通勤流程到了那裡都是「約會 → 道別」。</item>
    /// <item>E15、E16 的每一條路都剛好加一次分（第八批起是 relate 2 0 3：好感改在離開時照約會的評分給，熟悉度和守約的信任照舊）。</item>
    /// </list>
    /// M5 第六批加了餐廳、電影院（表裡五個地點）：這兩個地點自己的檢查在 <see cref="E17E18DateTests"/>。
    /// </summary>
    public class DateSpotTests
    {
        /// <summary>
        /// 每個約會的事件每一條路都剛好一次的 relate（熟悉度 好感 信任）。第八批從 2 4 3 改成 2 0 3：好感改在離開約會的地點時照評分給
        /// （Core 的 StoryState.FinishDate），不然乾等的路還是走得通。規則核心的機器人玩家（Tests/EditMode/Story/RouteSim）用的是同一組數字。
        /// </summary>
        public const string DateRelate = "2 0 3";

        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const string DialogueFolder = "Assets/Homebound/Dialogue";
        const string Heroine = CharacterIds.Heroine;

        static ContentLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            return library;
        }

        static GameState NewState(ContentLibrary library)
        {
            return new GameState(1, library.EventDefinitions(), library.ConsentDefinitions(), library.RouteSettings());
        }

        static string YarnFile(string fileName)
        {
            string path = Path.Combine(DialogueFolder, fileName);
            Assert.IsTrue(File.Exists(path), "找不到台詞檔 " + path);
            return File.ReadAllText(path);
        }

        // ---- 內容：替代的目的地（R17 的第一層）----

        [Test]
        public void Alternatives_AreRegisteredPublicDateSpots_AndPrivateMainDestinationsHaveNone()
        {
            ContentLibrary library = Library();
            int checkedCount = 0;
            foreach (ConsentRequestDefinition r in library.ConsentDefinitions())
            {
                CollectionAssert.IsEmpty(r.Validate(), r.id);
                LocationDefinition main = string.IsNullOrEmpty(r.companionDestination) ? null : library.FindLocation(r.companionDestination);
                if (main != null && main.privacy == LocationPrivacy.Private)
                    CollectionAssert.IsEmpty(r.alternativeDestinations, $"{r.id}：主要目的地是 Private（{main.id}），不能有替代目的地（R17：她進 Private 地點只能是她親口答應去那裡）");
                foreach (string alternative in r.alternativeDestinations)
                {
                    LocationDefinition location = library.FindLocation(alternative);
                    Assert.IsNotNull(location, $"{r.id} 的替代目的地 {alternative} 沒有登記在內容清單裡");
                    Assert.AreEqual(LocationPrivacy.Public, location.privacy, $"{r.id} 的替代目的地 {alternative} 一定要是 Public（R17）");
                    Assert.IsNotNull(DateSpots.Find(alternative), $"{r.id} 的替代目的地 {alternative} 不在約會地點表裡（通勤流程不知道到了那裡要做什麼）");
                    checkedCount++;
                }
            }
            Assert.GreaterOrEqual(checkedCount, 2, "至少檢查到 go_out 的兩個替代目的地");
        }

        [Test]
        public void GoOut_OffersParkAndAquarium_FirstDateAndComeOver_HaveNoAlternatives()
        {
            List<ConsentRequestDefinition> requests = Library().ConsentDefinitions();
            ConsentRequestDefinition goOut = requests.Single(r => r.id == "go_out");
            Assert.AreEqual(CommuteLoop.CafeId, goOut.companionDestination, "go_out 的主要目的地維持咖啡廳");
            // M5 第六批：公園、水族館之後加了餐廳、電影院（順序和約會地點表、邀約的選項一樣）
            CollectionAssert.AreEqual(new[] { ParkSpec.LocationId, AquariumSpec.LocationId, RestaurantSpec.LocationId, CinemaSpec.LocationId },
                goOut.alternativeDestinations);
            ConsentRequestDefinition firstDate = requests.Single(r => r.id == "first_date");
            Assert.AreEqual(CommuteLoop.CafeId, firstDate.companionDestination);
            CollectionAssert.IsEmpty(firstDate.alternativeDestinations, "第一次約會固定是咖啡廳（台詞講的就是那家店）");
            ConsentRequestDefinition comeOver = requests.Single(r => r.id == "come_over");
            Assert.AreEqual(CommuteLoop.RoomId, comeOver.companionDestination);
            CollectionAssert.IsEmpty(comeOver.alternativeDestinations, "來你家（Private）維持單一目的地（R17）");
        }

        // ---- 約會地點表 ----

        /// <summary>M5 第六批：原本的三個地點（ThreeSpots）之後加了餐廳、電影院，改成五個地點（咖啡廳一定在第一個）。</summary>
        [Test]
        public void DateSpotTable_FiveSpots_CafeFirst_EachWithARegisteredEvent_AScript_AndAYarnStartNode()
        {
            ContentLibrary library = Library();
            CollectionAssert.AreEqual(new[] { CommuteLoop.CafeId, ParkSpec.LocationId, AquariumSpec.LocationId, RestaurantSpec.LocationId, CinemaSpec.LocationId },
                DateSpots.All.Select(s => s.LocationId), "五個地點，咖啡廳在第一個");
            CollectionAssert.AreEqual(new[] { E12CafeDate.EventId, E15ParkDate.EventId, E16AquariumDate.EventId, E17RestaurantDate.EventId, E18CinemaDate.EventId },
                DateSpots.All.Select(s => s.EventId));
            var startNodes = new Dictionary<string, string>
            {
                { E12CafeDate.EventId, E12CafeDate.Node }, { E15ParkDate.EventId, E15ParkDate.Node }, { E16AquariumDate.EventId, E16AquariumDate.Node },
                { E17RestaurantDate.EventId, E17RestaurantDate.Node }, { E18CinemaDate.EventId, E18CinemaDate.Node },
            };
            List<EventDefinition> events = library.EventDefinitions();
            Assert.IsNotNull(library.dialogue, "內容清單沒有對話專案");
            foreach (DateSpot spot in DateSpots.All)
            {
                LocationDefinition location = library.FindLocation(spot.LocationId);
                Assert.IsNotNull(location, $"{spot.LocationId} 沒有登記在內容清單裡");
                Assert.AreEqual(LocationPrivacy.Public, location.privacy, $"{spot.LocationId} 一定要是 Public");
                Assert.IsTrue(location.hasPassengers, $"{spot.LocationId} 有背景人物");
                Assert.AreEqual(DateSpots.HeroineSeatName, spot.HeroineSeatName, "每個地點的座位名稱是同一個合約");
                Assert.AreEqual(DateSpots.PlayerSeatName, spot.PlayerSeatName);

                EventDefinition e = events.SingleOrDefault(x => x.id == spot.EventId);
                Assert.IsNotNull(e, $"內容清單裡沒有事件 {spot.EventId}");
                Assert.IsTrue(EventRunner.HasScript(e.id), $"{e.id} 沒有事件腳本（EventRunner）");
                CollectionAssert.AreEqual(new[] { spot.LocationId }, e.locationIds, $"{e.id} 只在 {spot.LocationId} 發生");
                Assert.AreEqual(PrivacyRequirement.PublicOnly, e.requiredPrivacy, e.id);
                Assert.IsTrue(e.requiresCharacterPresent, $"{e.id}：她要在場");
                Assert.AreEqual(RelationshipStage.Dating, e.minimumStage, e.id);
                Assert.AreEqual(RelationshipStage.Lovers, e.maximumStage, e.id);
                Assert.IsFalse(e.oncePerSave, e.id);
                Assert.IsFalse(CommuteLoop.IsAutoEvent(e.id), $"{e.id} 只由通勤流程在你坐下時開始，不會在車上自動發生");
                string node = startNodes[e.id];
                CollectionAssert.Contains(library.dialogue.NodeNames, node, $"對話專案裡沒有 {node}（沒有編譯成功，或 .yarn 沒有被收進專案）");
            }
            CollectionAssert.IsEmpty(EventDirector.Validate(events));
        }

        [Test]
        public void EventsAfterCompanion_EveryDateSpot_IsTheDateThenTheFarewell()
        {
            foreach (DateSpot spot in DateSpots.All)
                CollectionAssert.AreEqual(new[] { spot.EventId, E9Farewell.EventId }, CommuteLoop.EventsAfterCompanion(spot.LocationId),
                    $"{spot.LocationId}：約會 → 送她到路口（告白、來你家都在那裡問）");
            CollectionAssert.AreEqual(new[] { E12CafeDate.EventId, E9Farewell.EventId }, CommuteLoop.EventsAfterCompanion(CommuteLoop.CafeId), "咖啡廳和原本一樣");
            CollectionAssert.AreEqual(new[] { E13Visit.EventId }, CommuteLoop.EventsAfterCompanion(CommuteLoop.RoomId), "你的住處和原本一樣");
            CollectionAssert.IsEmpty(CommuteLoop.EventsAfterCompanion("【自動測試】不認得的地點"));

            // 不管選哪裡，之後都會到道別的事件：告白的兩步路（再約一次 → 道別時問）每個地點都走得到
            ConsentRequestDefinition goOut = Library().ConsentDefinitions().Single(r => r.id == "go_out");
            foreach (string place in new[] { goOut.companionDestination }.Concat(goOut.alternativeDestinations))
                CollectionAssert.Contains(CommuteLoop.EventsAfterCompanion(place), E9Farewell.EventId, place);
        }

        [Test]
        public void OpeningHoursAndBackgroundPeople_FollowTheTable()
        {
            foreach (DeparturePeriod period in new[] { DeparturePeriod.OnTime, DeparturePeriod.Overtime, DeparturePeriod.LastTrain })
            {
                Assert.IsTrue(DateSpots.Cafe.IsOpen(period), $"咖啡廳：{period} 開著");
                Assert.IsTrue(DateSpots.Park.IsOpen(period), $"公園：{period} 開著");
                Assert.AreEqual(period == DeparturePeriod.OnTime, DateSpots.Aquarium.IsOpen(period), $"水族館只有準時下班的班次之後開著（{period}）");
                Assert.AreEqual(CommuteLoop.CafeDensityFor(period), DateSpots.Cafe.DensityFor(period), "咖啡廳的客人和原本一樣");
                Assert.AreEqual(PassengerDensity.Some, DateSpots.Aquarium.DensityFor(period), "水族館：普通");
            }
            Assert.AreEqual(PassengerDensity.Some, DateSpots.Park.DensityFor(DeparturePeriod.OnTime), "公園：準時下班之後普通");
            Assert.AreEqual(PassengerDensity.Few, DateSpots.Park.DensityFor(DeparturePeriod.Overtime), "公園：加班之後稀少");
            Assert.AreEqual(PassengerDensity.Few, DateSpots.Park.DensityFor(DeparturePeriod.LastTrain), "公園：末班車之後稀少");
            Assert.IsNull(DateSpots.Find(CommuteLoop.RoomId), "你的住處不是約會的去處");
            Assert.IsNull(DateSpots.Find(null));
        }

        [Test]
        public void WhyNotDestination_RefusesUnregistered_Private_OutsideTheTable_AndClosed()
        {
            ContentLibrary library = Library();
            Assert.IsNull(DateSpots.WhyNotDestination(ParkSpec.LocationId, library.FindLocation(ParkSpec.LocationId), DeparturePeriod.LastTrain));
            Assert.IsNull(DateSpots.WhyNotDestination(AquariumSpec.LocationId, library.FindLocation(AquariumSpec.LocationId), DeparturePeriod.OnTime));
            StringAssert.Contains("關", DateSpots.WhyNotDestination(AquariumSpec.LocationId, library.FindLocation(AquariumSpec.LocationId), DeparturePeriod.Overtime));
            StringAssert.Contains("沒有地點", DateSpots.WhyNotDestination("【自動測試】月球", null, DeparturePeriod.OnTime));
            StringAssert.Contains("Public", DateSpots.WhyNotDestination(CommuteLoop.RoomId, library.FindLocation(CommuteLoop.RoomId), DeparturePeriod.OnTime),
                "Private 的你的住處一定擋下來（R17）");
            StringAssert.Contains("約會地點表", DateSpots.WhyNotDestination(CommuteLoop.StreetId, library.FindLocation(CommuteLoop.StreetId), DeparturePeriod.OnTime),
                "Public 但不在表裡的地點也不行");
            StringAssert.Contains("沒有地點", DateSpots.WhyNotDestination(ParkSpec.LocationId, library.FindLocation(AquariumSpec.LocationId), DeparturePeriod.OnTime),
                "定義檔對不上 id 時當成沒有登記");
        }

        // ---- 執行時：對話指令那一層（R17 的第二層）----

        sealed class FirstOption : IDialogueChoices
        {
            public Task<int> ChooseAsync(IReadOnlyList<string> labels, CancellationToken token) => Task.FromResult(0);
        }

        /// <summary>真的內容清單、她答應了 go_out 的那個事件（第 3 天），和接在上面的對話橋接（時段由 period 決定）。</summary>
        static (GameState state, EventSession session) AcceptedGoOut(ContentLibrary library)
        {
            GameState state = NewState(library);
            TestUtil.AdvanceTo(state, Heroine, RelationshipStage.Dating);
            state.Relationships.SetMood(Heroine, Mood.Neutral);
            EventSession session = state.BeginEvent(state.Events.Events.First(e => e.id == E11AfterWorkInvite.EventId), 3);
            Assert.IsTrue(session.Ask("go_out").IsAccepted, "測試準備：曖昧、心情普通，她會答應 go_out");
            return (state, session);
        }

        static DialogueBridge Bridge(EventSession session, ContentLibrary library, Func<DeparturePeriod> period,
            Func<string> heldDrink = null, Func<string> watching = null, bool withCheck = true)
        {
            Func<string, DeparturePeriod, string> check = null;
            if (withCheck) check = (id, p) => DateSpots.WhyNotDestination(id, library.FindLocation(id), p);
            return new DialogueBridge(session, new FirstOption(), null, null, default, period, check, heldDrink, watching);
        }

        [Test]
        public void Bridge_OpenSpotsAndCanGo_FollowTheTimeOfTheTrain()
        {
            ContentLibrary library = Library();
            (GameState state, EventSession session) = AcceptedGoOut(library);
            DeparturePeriod period = DeparturePeriod.OnTime;
            DialogueBridge bridge = Bridge(session, library, () => period);
            // M5 第六批加了餐廳（末班車之後打烊）、電影院（都開）：準時 5 個、加班 4 個、末班車 3 個
            Assert.AreEqual(5, bridge.OpenSpots, "準時下班：咖啡廳、公園、水族館、餐廳、電影院");
            Assert.IsTrue(bridge.CanGo(CommuteLoop.CafeId));
            Assert.IsTrue(bridge.CanGo(ParkSpec.LocationId));
            Assert.IsTrue(bridge.CanGo(AquariumSpec.LocationId));
            Assert.IsTrue(bridge.CanGo(RestaurantSpec.LocationId));
            Assert.IsTrue(bridge.CanGo(CinemaSpec.LocationId));
            foreach (DeparturePeriod late in new[] { DeparturePeriod.Overtime, DeparturePeriod.LastTrain })
            {
                period = late;
                Assert.AreEqual(late == DeparturePeriod.Overtime ? 4 : 3, bridge.OpenSpots,
                    late == DeparturePeriod.Overtime ? "加班：水族館關了" : "末班車：水族館、餐廳都關了");
                Assert.IsFalse(bridge.CanGo(AquariumSpec.LocationId), late.ToString());
                Assert.IsTrue(bridge.CanGo(ParkSpec.LocationId), late.ToString());
                Assert.AreEqual(late == DeparturePeriod.Overtime, bridge.CanGo(RestaurantSpec.LocationId), $"餐廳：{late}");
                Assert.IsTrue(bridge.CanGo(CinemaSpec.LocationId), $"電影院有午夜場：{late}");
            }
            Assert.IsFalse(bridge.CanGo(CommuteLoop.RoomId), "你的住處不在 go_out 的清單裡");
            Assert.AreEqual(CommuteLoop.CafeId, bridge.GoingTo);
            Assert.AreEqual("cafe", state.Company.Current.DestinationId);
        }

        [Test]
        public void Bridge_GoTo_Switches_OrRefusesWithAWarning_KeepingTheDestination()
        {
            ContentLibrary library = Library();
            (GameState state, EventSession session) = AcceptedGoOut(library);
            DeparturePeriod period = DeparturePeriod.Overtime;
            DialogueBridge bridge = Bridge(session, library, () => period);

            bridge.GoTo(ParkSpec.LocationId);
            Assert.AreEqual(ParkSpec.LocationId, state.Company.Current.DestinationId, "公園：換過去了");
            Assert.AreEqual(ParkSpec.LocationId, bridge.GoingTo);

            LogAssert.Expect(LogType.Warning, new Regex("aquarium"));
            bridge.GoTo(AquariumSpec.LocationId);
            Assert.AreEqual(ParkSpec.LocationId, state.Company.Current.DestinationId, "加班之後水族館關了：不換");

            LogAssert.Expect(LogType.Warning, new Regex("his_room"));
            bridge.GoTo(CommuteLoop.RoomId);
            Assert.AreEqual(ParkSpec.LocationId, state.Company.Current.DestinationId, "清單以外：不換");

            period = DeparturePeriod.OnTime;
            bridge.GoTo(AquariumSpec.LocationId);
            Assert.AreEqual(AquariumSpec.LocationId, state.Company.Current.DestinationId, "準時下班：水族館開著");

            session.End();
            LogAssert.Expect(LogType.Warning, new Regex("cafe"));
            bridge.GoTo(CommuteLoop.CafeId);
            Assert.AreEqual(AquariumSpec.LocationId, state.Company.Current.DestinationId, "事件結束之後不能回頭改去處（R11）");
            Assert.AreEqual(0, bridge.OpenSpots);
        }

        /// <summary>
        /// 改壞會失敗：就算某個請求（寫錯的內容）把 Private 地點或沒有登記的地點列成替代目的地，Core 那一層會放行（它不知道公不公開），
        /// 執行時的對話指令一定擋下來、記警告，她進不去（R17）。沒有地點資料（檢查沒接上）時一律不換。
        /// </summary>
        [Test]
        public void Bridge_RefusesAPrivateOrUnregisteredAlternative_EvenIfARequestListsIt_R17()
        {
            ContentLibrary library = Library();
            var broken = new ConsentRequestDefinition
            {
                id = "【自動測試】寫錯的邀約",
                declineMoods = { Mood.Tired },
                companionDestination = CommuteLoop.CafeId,
                alternativeDestinations = { CommuteLoop.RoomId, "【自動測試】月球" },
            };
            var state = new GameState(1, new[] { new EventDefinition { id = "【自動測試】invite" } }, new[] { broken });
            state.Relationships.SetMood(Heroine, Mood.Neutral);
            EventSession session = state.BeginEvent(state.Events.Events[0], 3);
            Assert.IsTrue(session.Ask(broken.id).IsAccepted);
            Assert.IsTrue(session.CanChooseDestination(CommuteLoop.RoomId), "Core 那一層只看清單，會放行");

            DialogueBridge bridge = Bridge(session, library, () => DeparturePeriod.OnTime);
            StringAssert.Contains("Public", bridge.WhyNotGo(CommuteLoop.RoomId));
            Assert.IsFalse(bridge.CanGo(CommuteLoop.RoomId));
            Assert.IsFalse(bridge.CanGo("【自動測試】月球"));
            Assert.AreEqual(1, bridge.OpenSpots, "只有咖啡廳");
            LogAssert.Expect(LogType.Warning, new Regex("his_room"));
            bridge.GoTo(CommuteLoop.RoomId);
            Assert.AreEqual(CommuteLoop.CafeId, state.Company.Current.DestinationId);
            Assert.IsFalse(state.Company.Allows(Heroine, CommuteLoop.RoomId, 3), "她沒有因此進得了你的住處（R17）");

            DialogueBridge unwired = Bridge(session, library, () => DeparturePeriod.OnTime, withCheck: false);
            Assert.IsFalse(unwired.CanGo(CommuteLoop.CafeId), "沒有地點資料：確認不了是不是 Public，一律不換");
            Assert.AreEqual(0, unwired.OpenSpots);
            LogAssert.Expect(LogType.Warning, new Regex("Public"));
            unwired.GoTo(CommuteLoop.CafeId);
        }

        [Test]
        public void Bridge_NoPlan_NothingToChoose()
        {
            ContentLibrary library = Library();
            GameState state = NewState(library);
            EventSession session = state.BeginEvent(state.Events.Events.First(e => e.id == E11AfterWorkInvite.EventId), 3);
            DialogueBridge bridge = Bridge(session, library, () => DeparturePeriod.OnTime);
            Assert.AreEqual(0, bridge.OpenSpots);
            Assert.AreEqual(string.Empty, bridge.GoingTo);
            Assert.IsFalse(bridge.CanGo(ParkSpec.LocationId));
            LogAssert.Expect(LogType.Warning, new Regex("park"));
            bridge.GoTo(ParkSpec.LocationId);
            Assert.IsNull(state.Company.Current);
        }

        [Test]
        public void Bridge_HeldDrinkAndWatching_ComeFromTheProviders_AndNeverThrow()
        {
            ContentLibrary library = Library();
            var (_, session) = AcceptedGoOut(library);
            string drink = "green_tea", fish = "ray";
            DialogueBridge bridge = Bridge(session, library, () => DeparturePeriod.OnTime, () => drink, () => fish);
            Assert.AreEqual("green_tea", bridge.HeldDrink);
            Assert.AreEqual("ray", bridge.Watching);
            drink = null;
            Assert.AreEqual(string.Empty, bridge.HeldDrink, "null 當成空字串");
            Assert.AreEqual(string.Empty, Bridge(session, library, () => DeparturePeriod.OnTime).Watching, "沒有接上就是空字串");
            DialogueBridge broken = Bridge(session, library, () => DeparturePeriod.OnTime, () => throw new InvalidOperationException("【自動測試】"));
            LogAssert.Expect(LogType.Warning, new Regex("held_drink"));
            Assert.AreEqual(string.Empty, broken.HeldDrink, "讀場景出錯時不能讓對話卡住");
        }

        // ---- 台詞：每一條路都剛好加一次分 ----

        [Test]
        public void ParkAndAquariumDates_EveryPathRelatesExactlyOnce_2_0_3()
        {
            foreach ((string file, string start, int minimumPaths) in new[] { ("E15_ParkDate.yarn", E15ParkDate.Node, 50), ("E16_AquariumDate.yarn", E16AquariumDate.Node, 50) })
            {
                Dictionary<string, List<YarnPaths.Stmt>> nodes = YarnPaths.Parse(YarnFile(file));
                Assert.IsTrue(nodes.ContainsKey(start), $"{file} 沒有 {start}");
                List<List<string>> paths = YarnPaths.Relates(nodes, start);
                Assert.GreaterOrEqual(paths.Count, minimumPaths, $"{file}：找到的路太少（{paths.Count}），解析可能錯了");
                foreach (List<string> relates in paths)
                {
                    Assert.AreEqual(1, relates.Count, $"{file}：有一條路加了 {relates.Count} 次分（{string.Join("、", relates)}）");
                    Assert.AreEqual(DateRelate, relates[0], $"{file}：每次約會的加分和咖啡廳一樣是 {DateRelate}（第八批：好感改在離開時照評分給）");
                }
                Debug.Log($"[約會的去處] {file}：{paths.Count} 條路，每條都剛好 relate {DateRelate} 一次");
            }
        }

        /// <summary>改壞會失敗：檢查「每一條路剛好一次」的工具本身抓得到少加、多加。</summary>
        [Test]
        public void PathChecker_CatchesAMissingOrADoubleRelate()
        {
            const string yarn = "title: A\n---\n<<if mood() == \"Happy\">>\n    <<jump B>>\n<<endif>>\n-> 一\n    <<relate 2 4 3 \"x\">>\n-> 二\n" +
                                "    <<if true>>\n        <<relate 1 1 1 \"y\">>\n    <<endif>>\n<<relate 0 0 0 \"z\">>\n===\n" +
                                "title: B\n---\n她: 沒有加分。\n===\n";
            Dictionary<string, List<YarnPaths.Stmt>> nodes = YarnPaths.Parse(yarn);
            List<List<string>> paths = YarnPaths.Relates(nodes, "A");
            var counts = paths.Select(p => string.Join("|", p)).OrderBy(s => s).ToList();
            CollectionAssert.AreEquivalent(new[] { "", "2 4 3|0 0 0", "1 1 1|0 0 0", "0 0 0" }, counts);
        }

        [Test]
        public void ParkDate_ReactsToAllThreeDrinks_AndAquariumDate_ToAllFiveFish()
        {
            string park = YarnFile("E15_ParkDate.yarn");
            CollectionAssert.AreEqual(new[] { "coffee", "green_tea", "cocoa" }, ParkVendingMachine.DrinkIds);
            Assert.AreEqual(ParkSpec.VendingButtonNames.Length, ParkVendingMachine.DrinkIds.Length, "每個按鈕一種飲料");
            foreach (string drink in ParkVendingMachine.DrinkIds)
                StringAssert.Contains($"held_drink() == \"{drink}\"", park, $"她對 {drink} 有自己的反應");
            StringAssert.Contains($"<<event {E15ParkDate.GiveDrinkAction}>>", park, "可以把飲料遞給她");
            StringAssert.Contains("販賣機", park, "沒買的時候她會提一句那台販賣機");
            foreach (string flag in new[] { "park_1", "park_2", "park_3" }) StringAssert.Contains($"<<flag \"{flag}\">>", park);

            string aquarium = YarnFile("E16_AquariumDate.yarn");
            foreach ((string id, string _) in AquariumSpec.Species)
                StringAssert.Contains($"watching() == \"{id}\"", aquarium, $"她說得出 {id} 的事");
            StringAssert.Contains("<<else>>", aquarium, "沒有在看任何一種時說整個水槽");
            foreach (string flag in new[] { "aqua_1", "aqua_2", "aqua_3" }) StringAssert.Contains($"<<flag \"{flag}\">>", aquarium);

            // 台詞（註解以外）裡沒有酒（R8）
            foreach (string text in new[] { park, aquarium })
                foreach (string line in text.Split('\n').Where(l => !l.TrimStart().StartsWith("//")))
                    Assert.IsFalse(line.Contains("酒"), "約會的去處沒有酒（R8）：" + line);
        }

        // ---- 看著哪一種魚（純函式）----

        [Test]
        public void FishGaze_PicksTheNearestMarkerWithinTwelveDegrees_AndNothingWhenFacingAway()
        {
            Vector3 eye = new Vector3(0f, 1.15f, 0f);
            var markers = new List<(string, Vector3)>
            {
                ("shark", new Vector3(0f, 1.15f, 6f)),                                 // 正前方 6 公尺
                ("sardines", new Vector3(0f, 1.15f, 3f)),                              // 正前方 3 公尺（比較近）
                ("ray", new Vector3(6f * Mathf.Tan(20f * Mathf.Deg2Rad), 1.15f, 6f)),   // 偏 20 度
                ("jellyfish", new Vector3(-5f, 1.15f, 0f)),                            // 左手邊
            };
            Assert.AreEqual("sardines", FishGaze.Pick(eye, Vector3.forward, markers), "兩個都在視線裡：算比較近的");
            markers.RemoveAt(1);
            Assert.AreEqual("shark", FishGaze.Pick(eye, Vector3.forward, markers));
            Vector3 elevenDegrees = Quaternion.Euler(0f, 11f, 0f) * Vector3.forward;
            Assert.AreEqual("shark", FishGaze.Pick(eye, elevenDegrees, markers), "11 度以內還算看著");
            Vector3 thirteenDegrees = Quaternion.Euler(0f, -13f, 0f) * Vector3.forward;
            Assert.AreEqual(string.Empty, FishGaze.Pick(eye, thirteenDegrees, markers), "偏 13 度就不算（另一邊也沒有別的魚）");
            Vector3 towardRay = Quaternion.Euler(0f, 20f, 0f) * Vector3.forward;
            Assert.AreEqual("ray", FishGaze.Pick(eye, towardRay, markers));
            Assert.AreEqual("jellyfish", FishGaze.Pick(eye, Vector3.left * 3f, markers), "方向不用是單位向量");
            Assert.AreEqual(string.Empty, FishGaze.Pick(eye, Vector3.back, markers), "背對水槽：空字串");
            Assert.AreEqual(string.Empty, FishGaze.Pick(eye, Vector3.zero, markers));
            Assert.AreEqual(string.Empty, FishGaze.Pick(eye, Vector3.forward, new List<(string, Vector3)>()));
            Assert.AreEqual(string.Empty, FishGaze.Pick(eye, Vector3.forward, null));
            Assert.AreEqual(12f, FishGaze.MaxAngleDegrees);
        }
    }

    /// <summary>
    /// 測試用：列出一個 .yarn 檔從某個節點開始的每一條路上的 relate。只認得這個專案台詞用到的寫法：
    /// 節點（title: … --- … ===）、選項（-> 開頭，內容是往右縮排的那幾行）、if／elseif／else／endif、jump、relate。
    /// 每個 if 的分支、每個選項都當成走得到（選項後面的條件不看）：只會多算路，不會漏掉。
    /// </summary>
    static class YarnPaths
    {
        public abstract class Stmt { }
        sealed class Relate : Stmt { public string Values; }
        sealed class Jump : Stmt { public string Target; }
        sealed class Branches : Stmt { public readonly List<List<Stmt>> Options = new List<List<Stmt>>(); }

        struct Line
        {
            public int Indent;
            public string Text;
        }

        static readonly Regex RelateCommand = new Regex(@"^<<\s*relate\s+(-?\d+)\s+(-?\d+)\s+(-?\d+)");
        static readonly Regex JumpCommand = new Regex(@"^<<\s*jump\s+(\w+)\s*>>");

        public static Dictionary<string, List<Stmt>> Parse(string yarn)
        {
            var nodes = new Dictionary<string, List<Stmt>>();
            string[] all = yarn.Replace("\r", "").Split('\n');
            for (int i = 0; i < all.Length; i++)
            {
                if (!all[i].StartsWith("title:")) continue;
                string title = all[i].Substring("title:".Length).Trim();
                while (i < all.Length && all[i].Trim() != "---") i++;
                var body = new List<Line>();
                for (i++; i < all.Length && all[i].Trim() != "==="; i++)
                {
                    string raw = all[i].Replace("\t", "    ");
                    string text = raw.Trim();
                    if (text.Length == 0 || text.StartsWith("//")) continue;
                    body.Add(new Line { Indent = raw.Length - raw.TrimStart(' ').Length, Text = text });
                }
                int index = 0;
                nodes[title] = ParseSequence(body, ref index, -1, false);
                Assert.AreEqual(body.Count, index, $"節點 {title} 沒有解析完（if／endif 對不起來？）");
            }
            return nodes;
        }

        static List<Stmt> ParseSequence(List<Line> lines, ref int i, int parentIndent, bool insideIf)
        {
            var result = new List<Stmt>();
            while (i < lines.Count)
            {
                Line line = lines[i];
                if (line.Indent <= parentIndent) break;
                string t = line.Text;
                if (insideIf && (t.StartsWith("<<elseif") || t.StartsWith("<<else>>") || t.StartsWith("<<endif"))) break;
                if (t.StartsWith("<<if "))
                {
                    i++;
                    var branches = new Branches();
                    branches.Options.Add(ParseSequence(lines, ref i, parentIndent, true));
                    bool hasElse = false;
                    while (true)
                    {
                        Assert.Less(i, lines.Count, "if 沒有 endif");
                        string next = lines[i].Text;
                        i++;
                        if (next.StartsWith("<<endif")) break;
                        if (next.StartsWith("<<else>>")) hasElse = true;
                        branches.Options.Add(ParseSequence(lines, ref i, parentIndent, true));
                    }
                    if (!hasElse) branches.Options.Add(new List<Stmt>());
                    result.Add(branches);
                }
                else if (t.StartsWith("->"))
                {
                    var options = new Branches();
                    int indent = line.Indent;
                    while (i < lines.Count && lines[i].Indent == indent && lines[i].Text.StartsWith("->"))
                    {
                        i++;
                        options.Options.Add(ParseSequence(lines, ref i, indent, false));
                    }
                    result.Add(options);
                }
                else
                {
                    Match relate = RelateCommand.Match(t);
                    Match jump = JumpCommand.Match(t);
                    if (relate.Success) result.Add(new Relate { Values = $"{relate.Groups[1].Value} {relate.Groups[2].Value} {relate.Groups[3].Value}" });
                    else if (jump.Success) result.Add(new Jump { Target = jump.Groups[1].Value });
                    i++;
                }
            }
            return result;
        }

        sealed class Frame
        {
            public readonly List<Stmt> Seq;
            public readonly int Index;
            public readonly Frame Parent;

            public Frame(List<Stmt> seq, int index, Frame parent)
            {
                Seq = seq;
                Index = index;
                Parent = parent;
            }
        }

        /// <summary>從 start 開始的每一條路（走到對話結束為止）上的 relate（"熟悉度 好感 信任"）。</summary>
        public static List<List<string>> Relates(Dictionary<string, List<Stmt>> nodes, string start)
        {
            var results = new List<List<string>>();
            int steps = 0;
            Walk(nodes, new Frame(nodes[start], 0, null), new List<string>(), results, ref steps);
            return results;
        }

        static void Walk(Dictionary<string, List<Stmt>> nodes, Frame frame, List<string> relates, List<List<string>> results, ref int steps)
        {
            while (true)
            {
                Assert.Less(++steps, 200000, "路太多，或台詞裡有繞回去的 jump");
                if (frame == null)
                {
                    results.Add(relates);
                    return;
                }
                if (frame.Index >= frame.Seq.Count)
                {
                    frame = frame.Parent;
                    continue;
                }
                Stmt s = frame.Seq[frame.Index];
                var next = new Frame(frame.Seq, frame.Index + 1, frame.Parent);
                switch (s)
                {
                    case Relate r:
                        relates = new List<string>(relates) { r.Values };
                        frame = next;
                        break;
                    case Jump j:
                        Assert.IsTrue(nodes.ContainsKey(j.Target), $"jump 到不存在的節點 {j.Target}");
                        frame = new Frame(nodes[j.Target], 0, null);
                        break;
                    case Branches b:
                        foreach (List<Stmt> option in b.Options)
                            Walk(nodes, new Frame(option, 0, next), relates, results, ref steps);
                        return;
                    default:
                        frame = next;
                        break;
                }
            }
        }
    }
}
