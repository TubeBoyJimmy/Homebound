using System.Collections.Generic;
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
using static Homebound.Tests.EditMode.StoryLayer.StoryTestUtil;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 【自動測試】第八批第三波（flow）的規則和不需要場景的那幾層：星期六的約變成同行、放鴿子、夾娃娃機的獎品、約星期六的同意請求、
    /// 照資料來的去處表、百貨的櫃位、對話的 learn／use／memory 在沒有資料時安靜。
    /// </summary>
    public class FlowRulesTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";

        static ConsentRequestDefinition SaturdayRequest() => new ConsentRequestDefinition
        {
            id = StoryState.SaturdayRequestId, askMinimumStage = RelationshipStage.Friends, minimumStage = RelationshipStage.Dating,
            declineMoods = { Mood.Tired, Mood.Stressed },
        };

        static GameState StateWithSaturday(RelationshipStage stage, Mood mood = Mood.Neutral)
        {
            List<ConsentRequestDefinition> requests = Requests();
            requests.Add(SaturdayRequest());
            var state = new GameState(7, new[] { Talk }, requests, null, StoryFakeData.Catalog(string.Empty));
            TestUtil.AdvanceTo(state, Heroine, stage);
            state.Relationships.SetMood(Heroine, mood);
            return state;
        }

        /// <summary>第 3 天（星期四）她答應了這個星期六（第 5 天）去海邊。</summary>
        static ConsentResolution AgreeSaturday(GameState state, string venue = "beach", int today = 3)
        {
            EventSession session = state.BeginEvent(Talk, today);
            ConsentResolution r = session.Ask(StoryState.SaturdayRequestId);
            session.End();
            Assert.IsTrue(r.IsAccepted, "測試準備：曖昧、心情普通，她答應這個星期六");
            Assert.IsTrue(state.Story.PlanSaturday(r, StoryState.ComingSaturday(today), venue, today));
            return r;
        }

        // ---- 星期六 ----

        [Test]
        public void ComingSaturday_IsTheFirstSaturdayAfterToday()
        {
            Assert.AreEqual(5, StoryState.ComingSaturday(0), "星期一 → 這個星期六");
            Assert.AreEqual(5, StoryState.ComingSaturday(4), "星期五 → 隔天");
            Assert.AreEqual(12, StoryState.ComingSaturday(5), "星期六 → 下一個星期六");
            Assert.AreEqual(12, StoryState.ComingSaturday(6), "星期日 → 下一個星期六");
        }

        [Test]
        public void SaturdayOuting_OnlyFromAnAcceptedPlan_OnThatDay_ToThatVenue_AndTheVenueCannotBeChanged()
        {
            GameState state = StateWithSaturday(RelationshipStage.Dating);
            Assert.IsNull(state.Story.BeginSaturdayOuting(state.Company, 5), "沒有約：沒有同行");

            AgreeSaturday(state);
            Assert.IsNull(state.Story.BeginSaturdayOuting(state.Company, 4), "不是那一天");
            Assert.IsNull(state.Company.Current);
            CompanionPlan plan = state.Story.BeginSaturdayOuting(state.Company, 5);
            Assert.IsNotNull(plan, "約好的那個星期六：約變成同行");
            Assert.AreSame(plan, state.Company.Current);
            Assert.AreEqual("beach", plan.DestinationId);
            Assert.AreEqual(5, plan.Day, "只在那一天有效（R11）");
            CollectionAssert.AreEqual(new[] { "beach" }, plan.AllowedDestinations, "沒有替代的目的地");
            Assert.IsTrue(state.Company.Allows(Heroine, "beach", 5));
            Assert.IsFalse(state.Company.IsWith(Heroine, 6), "隔天就不算");
            Assert.IsFalse(state.Story.HasSaturdayPlan(5), "約用掉了");

            // 任何事件都不能把星期六的同行換到別的地方（只有她在那個事件裡剛答應的計畫能換，R11）
            EventSession session = state.BeginEvent(Talk, 5);
            Assert.IsFalse(session.ChooseDestination("park"));
            session.End();
            Assert.AreEqual("beach", state.Company.Current.DestinationId);
        }

        [Test]
        public void SaturdayOuting_RefusesAVenueThatIsNotInTheData()
        {
            GameState state = StateWithSaturday(RelationshipStage.Dating);
            AgreeSaturday(state, CommuteLoopRoomId);
            Assert.IsNull(state.Story.BeginSaturdayOuting(state.Company, 5), "資料裡沒有的去處（例如你的住處）不會變成同行（R17）");
            Assert.IsNull(state.Company.Current);
        }

        const string CommuteLoopRoomId = "his_room";

        [Test]
        public void SaturdayRequest_TooEarlyAtFriends_NotNowWhenTired_AcceptedWhenDating()
        {
            GameState friends = StateWithSaturday(RelationshipStage.Friends);
            EventSession a = friends.BeginEvent(Talk, 3);
            Assert.IsTrue(a.CanAsk(StoryState.SaturdayRequestId), "朋友以上就能開口");
            Assert.AreEqual(ConsentOutcome.NotYet, a.Ask(StoryState.SaturdayRequestId).Outcome, "朋友：星期六一整天，還太早（先下班後約）");
            Assert.IsFalse(a.CanAsk(StoryState.SaturdayRequestId), "同一個事件裡不能再問（R7）");
            a.End();

            GameState tired = StateWithSaturday(RelationshipStage.Dating, Mood.Tired);
            EventSession b = tired.BeginEvent(Talk, 3);
            Assert.AreEqual(ConsentOutcome.NotNow, b.Ask(StoryState.SaturdayRequestId).Outcome, "她累的時候可以說下次（R6）");
            b.End();

            GameState dating = StateWithSaturday(RelationshipStage.Dating);
            dating.Story.Earn(0, 50000, "【自動測試】");
            int trust = Her(dating).trust, wariness = Her(dating).wariness;
            EventSession c = dating.BeginEvent(Talk, 3);
            Assert.IsTrue(c.Ask(StoryState.SaturdayRequestId).IsAccepted);
            c.End();
            Assert.AreEqual(trust, Her(dating).trust, "答應不改數值");
            Assert.AreEqual(wariness, Her(dating).wariness);
            Assert.IsNull(dating.Company.Current, "約星期六不是今天的同行（今天下車後她照舊回家）");
        }

        [Test]
        public void SaturdayRequest_GiftsAndMoneyDoNotChangeHerAnswer()
        {
            // 同一個請求，有沒有送過禮物、有多少錢，她的回答一樣（R4、R9）
            GameState a = StateWithSaturday(RelationshipStage.Friends);
            GameState b = StateWithSaturday(RelationshipStage.Friends);
            b.Story.Earn(0, 90000, "【自動測試】");
            Assert.IsTrue(b.Story.Buy("cocoa_tin", 0));
            Know(b, 0, "likes_hot_cocoa");
            Assert.AreEqual(GiftOutcome.Accepted, b.Story.GiveGift("cocoa_tin", 1).Outcome);
            Assert.Greater(Her(b).giftAffection, 0);
            EventSession sa = a.BeginEvent(Talk, 3), sb = b.BeginEvent(Talk, 3);
            Assert.AreEqual(sa.Ask(StoryState.SaturdayRequestId).Outcome, sb.Ask(StoryState.SaturdayRequestId).Outcome);
            sa.End();
            sb.End();
        }

        [Test]
        public void MissSaturday_CancelsThePlan_TrustDropsALittle_OnlyOnThatDay()
        {
            GameState state = StateWithSaturday(RelationshipStage.Dating);
            TestUtil.SetValues(state, Heroine, 20, 20, 10);
            AgreeSaturday(state);
            int trust = Her(state).trust;
            Assert.IsFalse(state.Story.MissSaturday(4), "不是那一天：什麼都不做");
            Assert.AreEqual(trust, Her(state).trust);
            Assert.IsTrue(state.Story.MissSaturday(5));
            Assert.AreEqual(trust - state.Story.Rules.saturdayNoShowTrust, Her(state).trust, "放鴿子：信任減一點（不是懲罰的玩法）");
            Assert.IsFalse(state.Story.HasSaturdayPlan(5), "約取消了");
            Assert.AreEqual(0, Her(state).wariness, "不加戒心（不是不尊重界線）");
            Assert.IsFalse(state.Story.MissSaturday(5), "取消過了：不會扣第二次");
        }

        [Test]
        public void Rules_NewNumbers_AreValidated()
        {
            var rules = new StoryRules();
            Assert.AreEqual(2, rules.maxActivitiesPerDate, "一次約會最多做兩件事");
            Assert.AreEqual(2, rules.saturdayNoShowTrust);
            CollectionAssert.IsEmpty(rules.Validate());
            rules.maxActivitiesPerDate = 0;
            rules.saturdayNoShowTrust = -1;
            rules.shiftPayPerCup = -5;
            Assert.AreEqual(3, rules.Validate().Count);
        }

        [Test]
        public void ReceiveItem_PutsAPrizeInTheBag_WithoutSpending()
        {
            GameState state = StateWithSaturday(RelationshipStage.Dating);
            int money = state.Story.Money;
            Assert.IsTrue(state.Story.ReceiveItem("cocoa_tin"));
            Assert.AreEqual(money, state.Story.Money, "不用付錢（投幣的錢在對話裡另外付）");
            CollectionAssert.Contains(state.Story.Inventory, "cocoa_tin");
            Assert.IsFalse(state.Story.ReceiveItem("【自動測試】沒有這樣東西"));
            SaveData saved = state.Capture();
            CollectionAssert.Contains(saved.story.inventory, "cocoa_tin", "包包會存檔（存檔的格式不變）");
        }

        // ---- 約星期六的同意請求（內容清單裡的定義檔）----

        [Test]
        public void SaturdayDateAsset_AskFromFriends_AnswerFromDating_CanSayNotNow_NoCompanion()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            ConsentRequestDefinition r = library.ConsentDefinitions().SingleOrDefault(x => x.id == StoryState.SaturdayRequestId);
            Assert.IsNotNull(r, "內容清單裡要有 saturday_date");
            CollectionAssert.IsEmpty(r.Validate());
            Assert.AreEqual(RelationshipStage.Friends, r.askMinimumStage, "朋友以上就能開口（說明書第 2b、3 點）");
            Assert.AreEqual(RelationshipStage.Dating, r.minimumStage, "朋友的時候她會說「還太早」");
            CollectionAssert.AreEquivalent(new[] { Mood.Tired, Mood.Stressed }, r.declineMoods, "累、壓力大的時候說下次（R6）");
            Assert.IsFalse(r.isMilestone);
            Assert.AreEqual(string.Empty, r.companionDestination, "不是今天的同行：答應的是那個星期六");
            CollectionAssert.IsEmpty(r.alternativeDestinations);
        }

        // ---- 照資料來的去處表 ----

        static LocationDefinition Location(string id, LocationPrivacy privacy = LocationPrivacy.Public, bool passengers = true)
        {
            var d = ScriptableObject.CreateInstance<LocationDefinition>();
            d.id = id;
            d.displayName = "【自動測試】" + id;
            d.privacy = privacy;
            d.hasPassengers = passengers;
            return d;
        }

        [Test]
        public void DateTable_ComesFromTheData_RegisteredPublicVenuesOnly_CafeFirst_NoDataMeansTheOldFive()
        {
            var created = new List<LocationDefinition>();
            try
            {
                StoryCatalog catalog = StoryFakeData.Catalog(string.Empty);
                var locations = new List<LocationDefinition>();
                foreach (string id in new[] { "park", "cafe", "aquarium", "beach", "arcade", CommuteLoopRoomId })
                    locations.Add(Location(id, id == CommuteLoopRoomId ? LocationPrivacy.Private : LocationPrivacy.Public));
                locations.Add(Location("hill_trail", LocationPrivacy.Public, passengers: false));
                created.AddRange(locations);

                DateSpots.Register(catalog, locations);
                CollectionAssert.AreEqual(new[] { "cafe", "park", "aquarium", "arcade", "beach" }, DateSpots.Table.Select(s => s.LocationId),
                    "venues.json 的順序、咖啡廳在第一個；沒有登記的（餐廳、電影院、百貨、遊樂園）、沒有背景人物的（山上）不在表裡");
                Assert.AreSame(DateSpots.Park, DateSpots.Find("park"), "現有的去處照舊用原本那一筆");
                DateSpot beach = DateSpots.Find("beach");
                Assert.IsNotNull(beach, "新的去處：登記了就可以約");
                Assert.IsFalse(beach.HasSitDownEvent, "新的去處沒有坐下的事件（約會由活動點組成）");
                Assert.AreEqual(string.Empty, beach.HeroineSeatName, "她站在 heroine_start");
                Assert.IsFalse(beach.IsOpen(DeparturePeriod.OnTime), "只有星期六開：平日下班後去不了");
                Assert.IsTrue(DateSpots.Find("arcade").IsOpen(DeparturePeriod.LastTrain), "下班後開的：平日三個時段都開");
                CollectionAssert.AreEqual(new[] { E9Farewell.EventId }, CommuteLoop.EventsAfterCompanion("beach"), "新的去處：離開之後一樣送她到路口");

                Assert.IsNull(DateSpots.WhyNotSaturday("beach", locations.First(l => l.id == "beach"), catalog), "海邊星期六可以約");
                StringAssert.Contains("Public", DateSpots.WhyNotSaturday(CommuteLoopRoomId, locations.First(l => l.id == CommuteLoopRoomId), catalog), "R17");
                StringAssert.Contains("不在約會地點表", DateSpots.WhyNotSaturday("hill_trail", locations.First(l => l.id == "hill_trail"), catalog));
                StringAssert.Contains("關了", DateSpots.WhyNotDestination("beach", locations.First(l => l.id == "beach"), DeparturePeriod.OnTime), "海邊平日下班後不開");

                // 再約一次（go_out）也選得到新登記、下班後開的去處；第一次約會、來你家不動
                var goOut = new ConsentRequestDefinition { id = "go_out", minimumStage = RelationshipStage.Dating, askMinimumStage = RelationshipStage.Dating, declineMoods = { Mood.Tired }, companionDestination = "cafe", alternativeDestinations = { "park" } };
                var firstDate = new ConsentRequestDefinition { id = "first_date", minimumStage = RelationshipStage.Friends, askMinimumStage = RelationshipStage.Friends, declineMoods = { Mood.Tired }, companionDestination = "cafe", isMilestone = true, milestoneStage = RelationshipStage.Dating };
                var requests = new ConsentCatalog(new[] { goOut, firstDate });
                Assert.AreEqual(1, DateSpots.ExtendInvites(requests));
                CollectionAssert.AreEqual(new[] { "park", "arcade" }, goOut.alternativeDestinations, "電玩場所下班後開：加進去；海邊只有星期六：不加");
                CollectionAssert.IsEmpty(firstDate.alternativeDestinations, "第一次約會固定是咖啡廳");
                Assert.AreEqual(0, DateSpots.ExtendInvites(requests), "加過的不再加");

                // 地點蓋出來卻一個活動點都沒有：記下來，之後不再列出
                DateSpots.MarkWithoutSpots("arcade");
                CollectionAssert.DoesNotContain(DateSpots.Table.Select(s => s.LocationId), "arcade");
                DateSpots.MarkWithoutSpots("park");
                CollectionAssert.Contains(DateSpots.Table.Select(s => s.LocationId), "park", "現有的去處有約會的座位，不會被記成沒有活動點");

                // 沒有資料：表就是原本的五個
                DateSpots.Register(StoryCatalog.Empty, locations);
                CollectionAssert.AreEqual(DateSpots.All, DateSpots.Table);
            }
            finally
            {
                DateSpots.ResetRegistry();
                foreach (LocationDefinition d in created) Object.DestroyImmediate(d);
            }
        }

        // ---- 百貨的櫃位 ----

        [Test]
        public void ShopCounters_EveryDepartmentStoreItem_IsAtExactlyOneOfTheThreeCounters()
        {
            StoryCatalog real = RealCatalog();
            var counters = new Dictionary<string, List<string>>();
            foreach (ItemInfo item in real.Items)
            {
                string counter = ShopCounters.CounterOf(item);
                if (item.Shop != ShopCounters.DepartmentStore)
                {
                    Assert.AreEqual(string.Empty, counter, $"{item.Id} 不是百貨賣的（夾娃娃機的獎品）");
                    continue;
                }
                Assert.IsTrue(ShopCounters.IsCounter(counter), item.Id);
                if (!counters.TryGetValue(counter, out List<string> list)) counters[counter] = list = new List<string>();
                list.Add(item.Id);
            }
            Assert.AreEqual(3, counters.Count, "三個櫃位都有東西賣");
            CollectionAssert.Contains(counters[ShopCounters.BookCorner], "essay_book");
            CollectionAssert.Contains(counters[ShopCounters.SweetsCounter], "pudding_box");
            CollectionAssert.Contains(counters[ShopCounters.SweetsCounter], "drip_bags", "濾掛咖啡是喝的");
            CollectionAssert.Contains(counters[ShopCounters.GiftCorner], "pour_over_kit", "手沖的器材不是吃的");
            CollectionAssert.Contains(counters[ShopCounters.GiftCorner], "mustard_scarf");
            Debug.Log("[百貨的櫃位] " + string.Join("；", counters.Select(kv => kv.Key + "：" + string.Join("、", kv.Value))));
        }

        static StoryCatalog RealCatalog()
        {
            StoryCatalog catalog = StoryContent.Load(name =>
            {
                var asset = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Homebound/Content/Story/Resources/Story/{name}.json");
                return asset != null ? asset.text : null;
            }, null, null, out _);
            Assert.Greater(catalog.Items.Count, 0, "讀得到真的 items.json");
            return catalog;
        }

        // ---- 對話的 learn、use、memory：沒有資料時安靜（交辦的補充 2026-12-10）----

        sealed class FirstOption : IDialogueChoices
        {
            public Task<int> ChooseAsync(IReadOnlyList<string> labels, CancellationToken token) => Task.FromResult(0);
        }

        [Test]
        public void LearnUseMemory_WithoutStoryData_DoNothingQuietly()
        {
            var state = new GameState(3, new[] { Talk }, Requests(), null, StoryCatalog.Empty);
            EventSession session = state.BeginEvent(Talk, 1);
            var bridge = new DialogueBridge(session, new FirstOption(), null);
            bridge.Learn("first_talk_fact");
            bridge.Use("first_talk_fact");
            bridge.Memory("first_talk");
            LogAssert.NoUnexpectedReceived();
            Assert.AreEqual(0, state.Story.KnownCount);
            Assert.AreEqual(0, state.Story.MemoryCount);
            session.End();
        }

        [Test]
        public void LearnUseMemory_WithStoryData_StillWarnAboutTypos()
        {
            GameState state = NewState(RelationshipStage.Dating);
            EventSession session = state.BeginEvent(Talk, 1);
            var bridge = new DialogueBridge(session, new FirstOption(), null);
            LogAssert.Expect(LogType.Warning, new Regex("learn：資料裡沒有"));
            bridge.Learn("【自動測試】打錯的事");
            LogAssert.Expect(LogType.Warning, new Regex("use：資料裡沒有"));
            bridge.Use("【自動測試】打錯的事");
            LogAssert.Expect(LogType.Warning, new Regex("memory：資料裡沒有"));
            bridge.Memory("【自動測試】打錯的回憶");
            bridge.Learn("likes_hot_cocoa");
            Assert.IsTrue(state.Story.Knows("likes_hot_cocoa"), "有資料時照常知道");
            session.End();
        }

        // ---- 約會的活動、星期六到了去處：算約會（話題的地方）----

        [Test]
        public void FlowEvents_TalkAsADate_AndAreDefinedForPublicPlacesOnly()
        {
            GameState state = NewState(RelationshipStage.Dating);
            state.Story.BeginDate("park", 4);
            EventSession activity = state.BeginEvent(FlowActivityEvent.Definition, 4);
            Assert.AreEqual((StoryCatalog.Date, "park"), StoryHooks.PlaceFor(activity), "活動點之後的話題算約會（整次約會合計最多兩個）");
            activity.End();
            Assert.AreEqual(PrivacyRequirement.PublicOnly, FlowActivityEvent.Definition.requiredPrivacy, "R17：公共地點只有聊天");
            Assert.AreEqual(PrivacyRequirement.PublicOnly, FlowSaturdayArriveEvent.Definition.requiredPrivacy);
            Assert.IsTrue(FlowActivityEvent.Definition.requiresCharacterPresent);
            Assert.IsFalse(FlowPhoneSaturdayEvent.Definition.requiresCharacterPresent, "傳訊息：她不在這裡");
            Assert.AreEqual(1, FlowPhoneSaturdayEvent.Definition.cooldownDays, "傳訊息約她：一天一次");
            state.Story.FinishDate();
        }

        [Test]
        public void SafePlayerPosition_NeverPutsYouInsideHerPersonalSpace()
        {
            Vector3 her = new Vector3(1f, 0f, 1f);
            Vector3 close = new Vector3(1.3f, 0f, 1f);
            Vector3 moved = CommuteLoop.SafePlayerPosition(close, her);
            Assert.GreaterOrEqual(Vector3.Distance(new Vector3(moved.x, 0f, moved.z), her), FlowSpec.ActivityMinApart - 1e-4f, "太近就往外移（R13）");
            Assert.Less(Vector3.Angle(moved - her, close - her), 0.1f, "沿著兩個人的連線");
            Vector3 far = new Vector3(2f, 0f, 1f);
            Assert.AreEqual(far, CommuteLoop.SafePlayerPosition(far, her), "夠遠就不動");
        }
    }
}
