using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Homebound.Core;
using static Homebound.Tests.EditMode.StoryLayer.StoryTestUtil;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 「她的事」這一層的規則（第八批，Core 的 StoryState）：知道、用上、話題的挑選和上限、隨便聊聊、她提起以前的事、錢、約會的評分、
    /// 禮物、回憶、里程碑的條件、日曆。資料是假的（<see cref="StoryFakeData"/>）。
    /// </summary>
    public class StoryRulesTests
    {
        // ---- 知道一件事 ----

        [Test]
        public void Learn_GivesFamiliarityByDepth_DeepAlsoAffection_OnlyOnce()
        {
            GameState state = NewState(RelationshipStage.Dating);
            StoryRules rules = state.Story.Rules;
            RelationshipState before = Her(state);
            Assert.AreEqual(LearnOutcome.Learned, state.Story.Learn("likes_hot_cocoa", 3, LearnWays.Topic).Outcome, "淺的");
            Assert.AreEqual(before.familiarity + rules.learnFamiliarityShallow, Her(state).familiarity);
            Assert.AreEqual(before.affection, Her(state).affection, "淺的事不加好感");
            before = Her(state);
            state.Story.Learn("project_rejected", 3, LearnWays.Topic);
            Assert.AreEqual(before.familiarity + rules.learnFamiliarityMedium, Her(state).familiarity, "中的");
            before = Her(state);
            state.Story.Learn("transfer_offer", 3, LearnWays.Topic);
            Assert.AreEqual(before.familiarity + rules.learnFamiliarityDeep, Her(state).familiarity, "深的");
            Assert.AreEqual(before.affection + rules.learnAffectionDeep, Her(state).affection, "深的事：她願意說，好感 +1");
            before = Her(state);
            Assert.AreEqual(LearnOutcome.AlreadyKnown, state.Story.Learn("transfer_offer", 4, LearnWays.Topic).Outcome, "重複呼叫沒關係");
            Assert.AreEqual(before.familiarity, Her(state).familiarity);
            Assert.AreEqual(3, state.Story.KnownCount);
            Assert.AreEqual(1, state.Story.KnownDeepCount);
            Assert.AreEqual(LearnOutcome.Unknown, state.Story.Learn("【自動測試】沒有這件事", 4, LearnWays.Topic).Outcome);
        }

        [Test]
        public void Learn_RespectsMinStage_AndDeepFactsCannotComeFromADate()
        {
            GameState state = NewState(RelationshipStage.Chatting);
            Assert.AreEqual(LearnOutcome.TooEarly, state.Story.Learn("transfer_offer", 1, LearnWays.Event).Outcome, "階段 4 的事，聊得來的時候聽不到");
            Assert.IsFalse(state.Story.Knows("transfer_offer"));
            GameState dating = NewState(RelationshipStage.Dating);
            Assert.AreEqual(LearnOutcome.NotThisWay, dating.Story.Learn("transfer_offer", 1, LearnWays.Date).Outcome, "深的事只能聊出來");
            Assert.AreEqual(LearnOutcome.Learned, dating.Story.Learn("likes_aquarium", 1, LearnWays.Date).Outcome, "淺的、中的事可以從約會知道");
        }

        // ---- 用上一件事 ----

        [Test]
        public void Use_FirstFullThenOneThenZero_SameDayOnce_UnknownFactNoPenalty()
        {
            GameState state = NewState(RelationshipStage.Dating);
            StoryRules rules = state.Story.Rules;
            Know(state, 0, "likes_hot_cocoa", "project_rejected", "transfer_offer");
            int a = Her(state).affection;
            Assert.AreEqual(rules.useAffectionShallow, state.Story.Use("likes_hot_cocoa", 1).Affection, "第一次：淺的 +2");
            Assert.AreEqual(rules.useAffectionMedium, state.Story.Use("project_rejected", 1).Affection, "第一次：中的 +3");
            Assert.AreEqual(rules.useAffectionDeep, state.Story.Use("transfer_offer", 1).Affection, "第一次：深的 +4");
            Assert.AreEqual(a + rules.useAffectionShallow + rules.useAffectionMedium + rules.useAffectionDeep, Her(state).affection);
            a = Her(state).affection;
            UseResult again = state.Story.Use("likes_hot_cocoa", 1);
            Assert.AreEqual(UseOutcome.AlreadyToday, again.Outcome, "同一天同一件事只算一次");
            Assert.AreEqual(a, Her(state).affection);
            UseResult second = state.Story.Use("likes_hot_cocoa", 2);
            Assert.AreEqual(2, second.Nth);
            Assert.AreEqual(rules.useAffectionSecond, second.Affection, "第二次 +1");
            UseResult third = state.Story.Use("likes_hot_cocoa", 3);
            Assert.AreEqual(UseOutcome.Counted, third.Outcome);
            Assert.AreEqual(0, third.Affection, "之後 0");
            Assert.AreEqual(3, state.Story.UsesOf("likes_hot_cocoa"));
            a = Her(state).affection;
            RelationshipState r = Her(state);
            Assert.AreEqual(UseOutcome.NotKnown, state.Story.Use("likes_aquarium", 3).Outcome, "不知道的事用不上");
            Assert.AreEqual((r.familiarity, r.affection, r.trust, r.wariness), (Her(state).familiarity, Her(state).affection, Her(state).trust, Her(state).wariness),
                "猜錯不扣分：什麼都不變");
        }

        // ---- 話題 ----

        [Test]
        public void Topics_AtMostThree_SameDaySamePlaceSameResult_OnlyChattableOnes()
        {
            GameState state = NewState(RelationshipStage.Chatting);
            TopicEncounter first = state.Story.OpenEncounter(StoryCatalog.Platform, "", 5);
            List<string> offer = state.Story.RoundOffer(first).Select(t => t.Id).ToList();
            Assert.AreEqual(3, offer.Count, "最多三個");
            TopicEncounter again = state.Story.OpenEncounter(StoryCatalog.Platform, "", 5);
            CollectionAssert.AreEqual(offer, state.Story.RoundOffer(again).Select(t => t.Id).ToList(), "同一天同一個地方問兩次，結果一樣");
            foreach (string id in offer)
            {
                TopicInfo topic = state.Story.Catalog.Topic(id);
                Assert.LessOrEqual((int)topic.MinStage, (int)RelationshipStage.Chatting, "關係到了才聊得起來");
                CollectionAssert.Contains(topic.Where, StoryCatalog.Platform);
            }
            // 知道了的事、聊過的話題不再出現；要先知道的事不知道時不出現
            Know(state, 5, state.Story.Catalog.Topic(offer[0]).FactId);
            TopicEncounter later = state.Story.OpenEncounter(StoryCatalog.Platform, "", 6);
            CollectionAssert.DoesNotContain(state.Story.RoundOffer(later).Select(t => t.Id).ToList(), offer[0]);
        }

        [Test]
        public void Topics_DeepOnesNotWhenSheIsTiredOrStressed_AndRequiresAreRespected()
        {
            StoryContentData data = StoryFakeData.Build(string.Empty);
            data.topics.topics.First(t => t.id == "ask_thought_of_quitting").requires.Add("project_rejected");
            var catalog = new StoryCatalog(data);
            foreach (Mood mood in new[] { Mood.Tired, Mood.Stressed })
            {
                GameState tired = NewState(RelationshipStage.Dating, catalog, mood: mood);
                for (int day = 0; day < 30; day++)
                {
                    IReadOnlyList<TopicInfo> offer = tired.Story.RoundOffer(tired.Story.OpenEncounter(StoryCatalog.Train, "", day));
                    Assert.IsFalse(offer.Any(t => catalog.IsDeep(t.FactId)), $"{mood}：深的話題聊不起來");
                }
            }
            GameState calm = NewState(RelationshipStage.Dating, catalog);
            TopicInfo quitting = catalog.Topic("ask_thought_of_quitting");
            Assert.IsFalse(calm.Story.CanChat(quitting, StoryCatalog.Train, "", RelationshipStage.Dating, Mood.Neutral), "要先知道的事還不知道");
            Know(calm, 0, "project_rejected");
            Assert.IsTrue(calm.Story.CanChat(quitting, StoryCatalog.Train, "", RelationshipStage.Dating, Mood.Neutral));
            Assert.IsFalse(calm.Story.CanChat(quitting, StoryCatalog.Platform, "", RelationshipStage.Dating, Mood.Neutral), "這個話題只在車上、約會時聊");
        }

        [Test]
        public void Topics_PerEncounterLimit_PlatformOneDateTwo_AndTwoNewFactsADay()
        {
            GameState state = NewState(RelationshipStage.Dating);
            StoryRules rules = state.Story.Rules;
            TopicEncounter platform = state.Story.OpenEncounter(StoryCatalog.Platform, "", 10);
            Assert.AreEqual(rules.topicsPerPlatform, platform.Limit);
            string node = state.Story.Pick(platform, 1);
            StringAssert.StartsWith("Topic_", node, "選了話題：跳到那個話題的節點");
            Assert.IsFalse(state.Story.HasAnotherRound(platform), "月台一次一個話題");
            Assert.AreEqual(1, state.Story.TopicsOn(10));

            TopicEncounter date = state.Story.OpenEncounter(StoryCatalog.Date, "aquarium", 10);
            Assert.AreEqual(rules.topicsPerDate, date.Limit);
            state.Story.Pick(date, 1);
            Assert.AreEqual(2, state.Story.TopicsOn(10));
            Assert.IsFalse(state.Story.HasAnotherRound(date), "約會可以聊兩個，但今天已經從話題知道兩件新的事了（一天的上限）");
            TopicEncounter train = state.Story.OpenEncounter(StoryCatalog.Train, "", 10);
            Assert.AreEqual(0, state.Story.RoundOffer(train).Count, "一天的上限：不再擺話題");

            TopicEncounter nextDate = state.Story.OpenEncounter(StoryCatalog.Date, "aquarium", 11);
            state.Story.Pick(nextDate, 1);
            Assert.IsTrue(state.Story.HasAnotherRound(nextDate), "隔天：約會可以聊第二個");
            state.Story.Pick(nextDate, 1);
            Assert.IsFalse(state.Story.HasAnotherRound(nextDate), "約會最多兩個");
        }

        [Test]
        public void SmallTalk_PickZero_FamiliarityOnceADay_NotRepeatedWithinFiveDays()
        {
            GameState state = NewState(RelationshipStage.Lovers);
            int f = Her(state).familiarity;
            var heard = new List<string>();
            TopicEncounter e = state.Story.OpenEncounter(StoryCatalog.Platform, "", 20);
            string node = state.Story.Pick(e, 0);
            StringAssert.StartsWith("SmallTalk_", node);
            heard.Add(node);
            Assert.AreEqual(f + state.Story.Rules.smallTalkFamiliarity, Her(state).familiarity, "隨便聊聊：熟悉度一點點");
            TopicEncounter e2 = state.Story.OpenEncounter(StoryCatalog.Train, "", 20);
            heard.Add(state.Story.Pick(e2, 0));
            Assert.AreEqual(f + state.Story.Rules.smallTalkFamiliarity, Her(state).familiarity, "一天一次");
            for (int day = 21; day < 24; day++)
                heard.Add(state.Story.Pick(state.Story.OpenEncounter(StoryCatalog.Platform, "", day), 0));
            Assert.AreEqual(heard.Count, heard.Distinct().Count(), "最近五天聊過的不再出現：" + string.Join("、", heard));
            Assert.Greater(Her(state).familiarity, f + 1, "隔天又可以加");
        }

        [Test]
        public void Callback_OnlyOlderMemories_OncePerEncounter_NotWithinThreeDays()
        {
            var rules = new StoryRules { callbackChance = 1.0 };
            GameState state = NewState(RelationshipStage.Dating, rules: rules);
            Assert.IsTrue(state.Story.AddMemory("first_cafe", 3));
            TopicEncounter sameDay = state.Story.OpenEncounter(StoryCatalog.Platform, "", 3);
            Assert.AreEqual(string.Empty, state.Story.Callback(sameDay), "今天才留下的回憶，今天不提");
            TopicEncounter e = state.Story.OpenEncounter(StoryCatalog.Platform, "", 4);
            Assert.AreEqual("Callback_first_cafe", state.Story.Callback(e));
            Assert.AreEqual("Callback_first_cafe", state.Story.Callback(e), "同一次相遇問兩次結果一樣（最多一則）");
            for (int day = 5; day <= 6; day++)
                Assert.AreEqual(string.Empty, state.Story.Callback(state.Story.OpenEncounter(StoryCatalog.Train, "", day)), $"第 {day} 天：最近三天提過的不再提");
            Assert.AreEqual("Callback_first_cafe", state.Story.Callback(state.Story.OpenEncounter(StoryCatalog.Train, "", 7)));
            state.Story.NodeExists = n => false;
            Assert.AreEqual(string.Empty, state.Story.Callback(state.Story.OpenEncounter(StoryCatalog.Train, "", 20)), "節點不存在就不提");
        }

        // ---- 錢 ----

        [Test]
        public void Wallet_IncomeByPeriod_SpendOnlyWhenEnough_DailyLedger()
        {
            GameState state = NewState();
            StoryRules rules = state.Story.Rules;
            Assert.AreEqual(rules.startingMoney, state.Story.Money);
            // 第八批 W4-H：收入的數字照規則（2,000／3,500／4,500 → 1,000／2,000／3,000），不寫死；留下的檢查：照時段入帳、越晚越多
            Assert.AreEqual(rules.incomeOnTime, state.Story.EarnWorkday(0, DeparturePeriod.OnTime));
            Assert.AreEqual(rules.incomeOvertime, state.Story.EarnWorkday(1, DeparturePeriod.Overtime));
            Assert.AreEqual(rules.incomeLastTrain, state.Story.EarnWorkday(2, DeparturePeriod.LastTrain));
            Assert.Less(rules.incomeOnTime, rules.incomeOvertime, "加班賺得比準時多");
            Assert.Less(rules.incomeOvertime, rules.incomeLastTrain, "待到末班車又更多");
            int money = state.Story.Money;
            Assert.IsFalse(state.Story.TrySpend(2, money + 1, "【自動測試】太貴"), "不夠就不付");
            Assert.AreEqual(money, state.Story.Money);
            Assert.IsTrue(state.Story.TrySpend(2, 1500, "【自動測試】"));
            Assert.AreEqual(rules.incomeLastTrain, state.Story.IncomeOn(2));
            Assert.AreEqual(1500, state.Story.SpentOn(2));
            Assert.AreEqual(money - 1500, state.Story.Money);
            DayReport report = state.Story.ReportFor(2);
            Assert.AreEqual((rules.incomeLastTrain, 1500, money - 1500), (report.Income, report.Spent, report.Balance));
        }

        // ---- 約會的評分 ----

        [Test]
        public void Date_FirstVisit_ScoresEachPart_LeavesAMemory_AndRevealsShallowFacts()
        {
            GameState state = NewState(RelationshipStage.Dating, mood: Mood.Neutral);
            StoryRules rules = state.Story.Rules;
            state.Story.Earn(0, 10000, "【自動測試】");
            int money = state.Story.Money, affection = Her(state).affection, trust = Her(state).trust;
            DateSession date = state.Story.BeginDate("aquarium", 12);
            Assert.AreEqual(money - 4400, state.Story.Money, "付了去處的錢");
            Assert.IsTrue(state.Story.DoActivity("big_tank"));
            DateScore score = state.Story.FinishDate();
            Assert.AreEqual(rules.noveltyFirstVisit, score.PointsOf("新鮮感"));
            Assert.AreEqual(rules.venueFitMax, score.PointsOf("去處合不合她"), "水族館她很喜歡（+3），算到上限");
            Assert.AreEqual(1, score.PointsOf("做的事合不合她"));
            Assert.AreEqual(0, score.PointsOf("用上知道的事"), "什麼都不知道：沒有用上");
            Assert.AreEqual(score.Parts.Sum(p => p.Points), score.Total);
            Assert.AreEqual(rules.TierFor(score.Total), score.Tier);
            Assert.AreEqual(affection + rules.TierAffection(score.Tier), Her(state).affection);
            Assert.AreEqual(trust, Her(state).trust, "評分只加好感");
            CollectionAssert.Contains(score.NewMemories, "first_aquarium", "每個去處的第一次留下回憶");
            Assert.IsTrue(state.Story.HasMemory("first_aquarium"));
            CollectionAssert.Contains(score.Revealed, "likes_whole_tank", "做過的事揭曉那件事");
            CollectionAssert.Contains(score.Revealed, "likes_aquarium", "這個去處合不合她：多知道一件");
            Assert.IsTrue(score.Revealed.All(id => !state.Story.Catalog.IsDeep(id)), "約會只會揭曉淺的、中的事");
            Assert.IsNull(state.Story.CurrentDate);
            Assert.AreEqual(1, state.Story.VenuesVisited);
            StringAssert.Contains("aquarium", score.Describe());
        }

        [Test]
        public void Date_UsingWhatYouKnow_MakesItBetter_RepeatSoonIsDiscounted_UnforgettableOncePerVenue()
        {
            GameState state = NewState(RelationshipStage.Dating, mood: Mood.Happy);
            StoryRules rules = state.Story.Rules;
            Know(state, 0, "likes_hot_cocoa", "likes_sour_coffee", "likes_window_seat");
            state.Story.BeginDate("cafe", 10);
            state.Story.DoActivity("order_for_her");
            DateScore first = state.Story.FinishDate();
            Assert.AreEqual(rules.usePointsMax, first.PointsOf("用上知道的事"), "選了她喜歡的地方、做了她喜歡的事：知道的事都算用上");
            Assert.AreEqual(3, first.UsedFacts.Count);
            Assert.AreEqual(DateTier.Unforgettable, first.Tier, first.Describe());
            CollectionAssert.AreEquivalent(new[] { "first_cafe", "unforgettable_cafe" }, first.NewMemories);

            state.Story.BeginDate("cafe", 12);
            state.Story.DoActivity("order_for_her");
            DateScore soon = state.Story.FinishDate();
            Assert.AreEqual(0, soon.PointsOf("新鮮感"));
            Assert.AreEqual(-rules.repeatPenalty, soon.PointsOf("短時間內又來"), "七天內又來：打折");
            Assert.Less(soon.Total, first.Total);
            Assert.IsEmpty(soon.NewMemories, "第一次和難忘每個去處各一筆");
            Assert.AreEqual(2, state.Story.CountMemories(MemoryKind.FirstVisit) + state.Story.CountMemories(MemoryKind.Unforgettable));
        }

        [Test]
        public void Date_WrongGuess_IsNotATrap_NoPenalty_AndYouLearnSomething()
        {
            GameState state = NewState(RelationshipStage.Dating, mood: Mood.Tired);
            RelationshipState before = Her(state);
            state.Story.BeginDate("arcade", 30);
            state.Story.DoActivity("rhythm_game");
            DateScore score = state.Story.FinishDate();
            Assert.Less(score.PointsOf("去處合不合她"), 0, "她不喜歡吵的地方");
            Assert.AreEqual(DateTier.Ordinary, score.Tier);
            Assert.AreEqual(before.affection + state.Story.Rules.affectionOrdinary, Her(state).affection, "普通的約會照樣加好感，不扣分");
            Assert.AreEqual((before.trust, before.wariness), (Her(state).trust, Her(state).wariness));
            CollectionAssert.Contains(score.Revealed, "dislikes_crowds", "她客氣地說了：你多知道一件事");
        }

        [Test]
        public void Date_NotEnoughMoney_SheTreats_NoPenalty()
        {
            GameState state = NewState(RelationshipStage.Dating);
            state.Story.TrySpend(0, state.Story.Money, "【自動測試】花光");
            DateSession date = state.Story.BeginDate("aquarium", 1);
            Assert.IsTrue(date.SheTreated);
            Assert.AreEqual(0, state.Story.Money);
            Assert.IsNotNull(state.Story.FinishDate());
        }

        // ---- 禮物 ----

        [Test]
        public void Gift_DeclinedBeforeMinStage_AcceptedByFit_CooldownThreeDays_OnlyAffection()
        {
            GameState state = NewState(RelationshipStage.Chatting);
            state.Story.Earn(0, 50000, "【自動測試】");
            Assert.IsTrue(state.Story.Buy("soft_scarf", 0));
            RelationshipState before = Her(state);
            GiftResult early = state.Story.GiveGift("soft_scarf", 0);
            Assert.AreEqual(GiftOutcome.Declined, early.Outcome, "太早送貴重的東西：她客氣地婉拒");
            Assert.AreEqual(before.affection, Her(state).affection, "婉拒不扣分");
            CollectionAssert.Contains(state.Story.Inventory, "soft_scarf", "東西還在你手上");

            Assert.IsTrue(state.Story.Buy("cocoa_tin", 0));
            before = Her(state);
            GiftResult cocoa = state.Story.GiveGift("cocoa_tin", 0);
            Assert.AreEqual(GiftOutcome.Accepted, cocoa.Outcome);
            Assert.AreEqual(3, cocoa.Fit);
            Assert.AreEqual(state.Story.Rules.GiftAffection(3), cocoa.Affection);
            RelationshipState after = Her(state);
            Assert.AreEqual(before.affection + cocoa.Affection, after.affection);
            Assert.AreEqual(before.giftAffection + cocoa.Affection, after.giftAffection, "記在「禮物」底下");
            Assert.AreEqual((before.familiarity, before.trust, before.wariness), (after.familiarity, after.trust, after.wariness), "禮物只動好感");

            Assert.IsTrue(state.Story.Buy("drip_bags", 1));
            GiftResult soon = state.Story.GiveGift("drip_bags", 2);
            Assert.AreEqual(GiftOutcome.Accepted, soon.Outcome);
            Assert.IsTrue(soon.CoolingDown);
            Assert.AreEqual(0, soon.Affection, "三天之內第二份禮物不再加好感");
            Assert.IsTrue(state.Story.Buy("fish_keychain", 3));
            Assert.Greater(state.Story.GiveGift("fish_keychain", 3).Affection, 0, "隔了三天就照常");
        }

        [Test]
        public void Gift_SheSaidSheWantedIt_AndYouKnew_LeavesAMemory()
        {
            GameState state = NewState(RelationshipStage.Dating);
            state.Story.Earn(0, 10000, "【自動測試】");
            state.Story.Buy("new_mug", 0);
            Assert.AreEqual(string.Empty, state.Story.GiveGift("new_mug", 0).Memory, "不知道她想要：沒有回憶（禮物照樣收）");
            GameState knew = NewState(RelationshipStage.Dating);
            Know(knew, 0, "wish_new_mug");
            knew.Story.Buy("new_mug", 0);
            GiftResult result = knew.Story.GiveGift("new_mug", 0);
            Assert.AreEqual("gift_new_mug", result.Memory);
            Assert.AreEqual(MemoryKind.Gift.ToString(), knew.Story.Memories.Single().kind);
            CollectionAssert.Contains(result.UsedFacts, "wish_new_mug", "送對禮物算用上");
        }

        [Test]
        public void GiftDuringADate_LiftsTheTier_ButThatPartIsGiftAffection()
        {
            var rules = new StoryRules { happyAt = 4, unforgettableAt = 6, giftPointsGreat = 3 };
            GameState state = NewState(RelationshipStage.Dating, rules: rules, mood: Mood.Neutral);
            state.Story.Earn(0, 10000, "【自動測試】");
            state.Story.Buy("cocoa_tin", 0);
            state.Story.BeginDate("park", 0);
            int giftBefore = Her(state).giftAffection;
            GiftResult gift = state.Story.GiveGift("cocoa_tin", 0);
            DateScore score = state.Story.FinishDate();
            Assert.AreEqual(3, score.PointsOf("禮物"));
            Assert.AreEqual(DateTier.Unforgettable, score.Tier, score.Describe());
            Assert.AreEqual(rules.affectionUnforgettable - rules.affectionHappy, score.GiftLift, "禮物讓等級往上跳的那一部分");
            Assert.AreEqual(giftBefore + gift.Affection + score.GiftLift, Her(state).giftAffection);
        }

        // ---- 禮物和錢不影響她的回答 ----

        [Test]
        public void GiftsAndMoney_NeverChangeHerAnswer_ToTheSameRequest()
        {
            foreach (Mood mood in new[] { Mood.Neutral, Mood.Happy, Mood.Tired, Mood.Stressed })
                foreach (string request in new[] { "confess", "come_over", "first_date", "exchange_contacts" })
                {
                    ConsentOutcome plain = AnswerWith(request, mood, gifts: false, money: false);
                    Assert.AreEqual(plain, AnswerWith(request, mood, gifts: true, money: false), $"{request}／{mood}：送了禮物，她的回答一樣");
                    Assert.AreEqual(plain, AnswerWith(request, mood, gifts: true, money: true), $"{request}／{mood}：錢很多，她的回答一樣");
                }
        }

        /// <summary>一個剛好在門檻下面的關係（好感 25、信任 11）：只差一點，禮物帶來的好感最容易「剛好跨過去」。</summary>
        static ConsentOutcome AnswerWith(string request, Mood mood, bool gifts, bool money)
        {
            ConsentRequestDefinition definition = Requests().First(r => r.id == request);
            GameState state = NewState((RelationshipStage)((int)definition.milestoneStage > 0 && definition.isMilestone ? (int)definition.milestoneStage - 1 : (int)definition.minimumStage),
                catalog: StoryCatalog.Empty, mood: Mood.Neutral);
            TestUtil.SetValues(state, Heroine, 30, definition.minimumAffection - 1, definition.minimumTrust - 1 < 0 ? 0 : definition.minimumTrust - 1);
            state = WithStoryCatalog(state);
            if (money) state.Story.Earn(0, 1000000, "【自動測試】");
            if (gifts)
            {
                state.Story.Earn(0, 100000, "【自動測試】");
                foreach (string item in new[] { "cocoa_tin", "drip_bags", "fish_keychain" })
                {
                    state.Story.Buy(item, 0);
                    state.Story.GiveGift(item, 0 + System.Array.IndexOf(new[] { "cocoa_tin", "drip_bags", "fish_keychain" }, item) * 3);
                }
                Assert.Greater(Her(state).giftAffection, 0, "禮物真的加了好感");
                Assert.GreaterOrEqual(Her(state).affection, definition.minimumAffection, "加上禮物的好感已經過了門檻（這個測試才有意義）");
            }
            state.Relationships.SetMood(Heroine, mood);
            EventSession session = state.BeginEvent(Talk, 20);
            ConsentResolution answer = state.Consent.PlayerAsks(session.InstanceId, definition, Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            session.End();
            return answer.Outcome;
        }

        /// <summary>同一個關係換上假資料（讓禮物用得了）。</summary>
        static GameState WithStoryCatalog(GameState state)
        {
            state.Story.UseCatalog(StoryFakeData.Catalog(string.Empty));
            return state;
        }

        // ---- 里程碑的條件（只決定能不能開口，R4）----

        [Test]
        public void Milestones_WithoutStoryData_NothingExtra_SameAsBefore()
        {
            GameState state = NewState(RelationshipStage.Chatting, StoryCatalog.Empty);
            Assert.IsFalse(state.Story.RequirementsActive);
            Assert.AreEqual(string.Empty, state.Story.MissingFor("exchange_contacts"));
            EventSession session = state.BeginEvent(Talk, 0);
            Assert.IsTrue(session.CanAsk("exchange_contacts"), "沒有她的事的資料：照第七批的規則（階段到了就能問）");
            session.End();
        }

        [Test]
        public void ExchangeContacts_NeedsFiveFacts_ToAsk_OrForHerToOffer()
        {
            GameState state = NewState(RelationshipStage.Chatting, mood: Mood.Happy);
            TestUtil.SetValues(state, Heroine, 20, 10, 0);
            EventSession session = state.BeginEvent(Talk, 0);
            Assert.AreEqual(StoryState.MissingFacts, session.MissingFor("exchange_contacts"));
            Assert.IsFalse(session.CanAsk("exchange_contacts"), "還不到時選項不出現");
            Assert.IsNull(session.Offer("exchange_contacts"), "她也不會提出");
            session.End();
            Know(state, 0, "likes_hot_cocoa", "works_planning", "rides_to_rest", "likes_window_seat");
            Assert.AreEqual(StoryState.MissingFacts, state.Story.MissingFor("exchange_contacts"), "四件還不夠");
            Know(state, 0, "moved_two_years_ago");
            EventSession next = state.BeginEvent(Talk, 1);
            Assert.IsTrue(next.CanAsk("exchange_contacts"), "知道五件：可以開口");
            Assert.IsNotNull(next.Offer("exchange_contacts"), "她心情好時會提出");
            next.End();
        }

        [Test]
        public void Confess_OptionAppearsOnlyWhenEverythingIsThere_InOrder_ThenSheStillDecides()
        {
            GameState state = NewState(RelationshipStage.Dating, mood: Mood.Stressed);
            MilestoneRequirement req = state.Story.Rules.Requirement("confess");
            Assert.AreEqual(StoryState.MissingFacts, state.Story.MissingFor("confess"));
            string[] shallow = state.Story.Catalog.Facts.Where(f => !f.IsDeep && f.MinStage <= RelationshipStage.Dating).Select(f => f.Id).ToArray();
            string[] deep = state.Story.Catalog.Facts.Where(f => f.IsDeep && f.MinStage <= RelationshipStage.Dating).Select(f => f.Id).ToArray();
            Know(state, 0, shallow.Take(req.facts).ToArray());
            Assert.AreEqual(StoryState.MissingFacts, state.Story.MissingFor("confess"), "深的事還不夠");
            Know(state, 0, deep.Take(req.deepFacts).ToArray());
            Assert.AreEqual(StoryState.MissingMemories, state.Story.MissingFor("confess"));
            foreach (string venue in new[] { "cafe", "park", "aquarium", "restaurant", "cinema" }.Take(req.memories))
                state.Story.AddMemory("first_" + venue, 1);
            Assert.AreEqual(StoryState.MissingMemories, state.Story.MissingFor("confess"), "還要一筆難忘的");
            state.Story.AddMemory("unforgettable_cafe", 1);
            TestUtil.SetValues(state, Heroine, Her(state).familiarity, req.affection - 1, req.trust - 1);
            Assert.AreEqual(StoryState.MissingAffection, state.Story.MissingFor("confess"));
            TestUtil.SetValues(state, Heroine, Her(state).familiarity, req.affection, req.trust - 1);
            Assert.AreEqual(StoryState.MissingTrust, state.Story.MissingFor("confess"));
            TestUtil.SetValues(state, Heroine, Her(state).familiarity, req.affection, req.trust);
            Assert.AreEqual(string.Empty, state.Story.MissingFor("confess"));
            EventSession session = state.BeginEvent(Talk, 2);
            Assert.IsTrue(session.CanAsk("confess"), "條件到了：選項出現");
            Assert.AreEqual(ConsentOutcome.NotNow, session.Ask("confess").Outcome, "答不答應照舊是她的決定：壓力大的日子她說現在不要（R6）");
            session.End();
        }

        [Test]
        public void Milestones_ShrinkToWhatTheDataHas_SoAPartialDataSetCannotDeadlock()
        {
            StoryContentData data = StoryFakeData.Build(string.Empty);
            data.facts.facts.RemoveRange(3, data.facts.facts.Count - 3);
            var catalog = new StoryCatalog(data);
            GameState state = NewState(RelationshipStage.Chatting, catalog);
            Know(state, 0, catalog.Facts.Select(f => f.Id).Where(id => catalog.Fact(id).MinStage <= RelationshipStage.Chatting).ToArray());
            Assert.AreEqual(3, state.Story.KnownCount);
            Assert.AreEqual(string.Empty, state.Story.MissingFor("exchange_contacts"), "資料只有 3 件事：條件縮小成 3 件");
        }

        // ---- 日曆、星期六 ----

        [Test]
        public void Calendar_SaturdayAndSpecialDays()
        {
            GameState state = NewState(RelationshipStage.Dating, mood: Mood.Neutral);
            Assert.IsTrue(StoryState.IsSaturday(5));
            Assert.IsFalse(StoryState.IsSaturday(4));
            Assert.AreEqual(8, StoryState.WeekOf(51));
            CalendarDayInfo birthday = state.Story.CalendarOn((8 - 1) * 7 + 2).Single();
            Assert.AreEqual("her_birthday", birthday.Id);
            Assert.IsFalse(state.Story.KnowsAbout(birthday), "要先知道她的生日");
            Know(state, 0, "birthday");
            Assert.IsTrue(state.Story.KnowsAbout(birthday));
            Assert.IsTrue(state.Story.KnowsAbout(state.Story.Catalog.Day("jelly_exhibit")), "特展有海報：大家都知道");

            EventSession session = state.BeginEvent(Talk, 3);
            ConsentResolution yes = session.Ask("come_over");
            session.End();
            Assert.AreEqual(ConsentOutcome.NotYet, yes.Outcome);
            Assert.IsFalse(state.Story.PlanSaturday(yes, 5, "beach", 3), "她沒答應：沒有約");
            TestUtil.SetValues(state, Heroine, 50, 50, 50);
            EventSession again = state.BeginEvent(Talk, 3);
            ConsentResolution accepted = again.Ask("come_over");
            again.End();
            Assert.IsTrue(accepted.IsAccepted);
            Assert.IsFalse(state.Story.PlanSaturday(accepted, 4, "beach", 3), "要是星期六");
            Assert.IsTrue(state.Story.PlanSaturday(accepted, 5, "beach", 3));
            Assert.IsTrue(state.Story.HasSaturdayPlan(5));
            Assert.AreEqual("beach", state.Story.SaturdayPlanVenue);
        }

        // ---- 存檔 ----

        [Test]
        public void Capture_Restore_KeepsEverything()
        {
            GameState state = NewState(RelationshipStage.Dating, seed: 11);
            Know(state, 0, "likes_hot_cocoa", "transfer_offer");
            state.Story.Use("likes_hot_cocoa", 1);
            state.Story.Earn(1, 9000, "【自動測試】");
            state.Story.Buy("cocoa_tin", 1);
            state.Story.Buy("bookmark", 1);
            state.Story.GiveGift("cocoa_tin", 1);
            state.Story.BeginDate("park", 2);
            state.Story.DoActivity("bench");
            state.Story.FinishDate();
            state.Story.Pick(state.Story.OpenEncounter(StoryCatalog.Platform, "", 3), 1);
            state.Story.Pick(state.Story.OpenEncounter(StoryCatalog.Train, "", 3), 0);
            SaveData data = state.Capture();
            GameState restored = GameState.Restore(data, new[] { Talk }, Requests(), null, StoryFakeData.Catalog(string.Empty));
            Assert.AreEqual(state.Story.KnownCount, restored.Story.KnownCount);
            Assert.AreEqual(1, restored.Story.UsesOf("likes_hot_cocoa"));
            Assert.AreEqual(state.Story.Money, restored.Story.Money);
            Assert.AreEqual(state.Story.Ledger.Count, restored.Story.Ledger.Count);
            CollectionAssert.AreEqual(state.Story.Memories.Select(m => m.id), restored.Story.Memories.Select(m => m.id));
            Assert.AreEqual(1, restored.Story.Dates.Count);
            CollectionAssert.AreEqual(new[] { "bookmark" }, restored.Story.Inventory);
            Assert.AreEqual(state.Story.ChattedCount, restored.Story.ChattedCount);
            Assert.AreEqual(Her(state).giftAffection, Her(restored).giftAffection);
            Assert.AreEqual(state.Capture().story.money, restored.Capture().story.money);
        }

        // ---- 選對地方的「用上」留到約會結束才算（2026-12-10：用真的內容走一天時發現的接縫）----
        // 原本到了去處、開始做那件事的當下就算用上；真的內容裡，活動對話的「記得」選項用的多半是同一件事，
        // 結果玩家親手選「記得」的那一刻反而不加分（同一天同一件事只算一次）。

        [Test]
        public void Date_RememberOptionInDialogue_ScoresAtThatMoment_NotSwallowedByChoosingTheRightPlace()
        {
            GameState state = NewState(RelationshipStage.Dating);
            StoryRules rules = state.Story.Rules;
            Know(state, 0, "likes_hot_cocoa");
            int before = Her(state).affection;
            state.Story.BeginDate("cafe", 10);
            state.Story.DoActivity("order_for_her");
            Assert.AreEqual(before, Her(state).affection, "到了、開始做那件事的當下還不加分：留給對話裡「記得」的選項");
            Assert.AreEqual(0, state.Story.UsesOf("likes_hot_cocoa"));

            UseResult said = state.Story.Use("likes_hot_cocoa", 10);   // 對話的 <<use>>
            Assert.AreEqual(UseOutcome.Counted, said.Outcome);
            int gain = rules.FirstUseAffection(state.Story.Catalog.Fact("likes_hot_cocoa").Depth);
            Assert.AreEqual(before + gain, Her(state).affection, "玩家選「記得」的那一刻加分");

            DateScore score = state.Story.FinishDate();
            Assert.AreEqual(1, state.Story.UsesOf("likes_hot_cocoa"), "約會結束時不重複算");
            CollectionAssert.Contains(score.UsedFacts, "likes_hot_cocoa");
            Assert.AreEqual(rules.usePoints, score.PointsOf("用上知道的事"));
        }

        [Test]
        public void Date_KnownButNeverSaid_StillCountsWhenTheDateEnds()
        {
            GameState state = NewState(RelationshipStage.Dating);
            Know(state, 0, "likes_hot_cocoa");
            state.Story.BeginDate("cafe", 10);
            DateScore score = state.Story.FinishDate();
            Assert.AreEqual(1, state.Story.UsesOf("likes_hot_cocoa"), "選對地方本身就是用上：對話裡沒說，約會結束時補上");
            CollectionAssert.Contains(score.UsedFacts, "likes_hot_cocoa");
            Assert.AreEqual(state.Story.Rules.usePoints, score.PointsOf("用上知道的事"));
        }

        [Test]
        public void Date_GiftGivenMidDate_DoesNotTurnThePlaceBonusIntoGiftAffection()
        {
            // 禮物合她的事（可可粉 → 喜歡熱可可）和去處合她的事是同一件：去處的那一份先算、是一般的好感，
            // 不會被禮物搶去記成「禮物的好感」（她回答請求時不看禮物的那一部分）
            GameState state = NewState(RelationshipStage.Dating);
            Know(state, 0, "likes_hot_cocoa");
            state.Story.Earn(0, 10000, "【自動測試】");
            Assert.IsTrue(state.Story.Buy("cocoa_tin", 0));
            state.Story.BeginDate("cafe", 10);
            int affection = Her(state).affection, gift = Her(state).giftAffection;
            GiftResult result = state.Story.GiveGift("cocoa_tin", 10);
            Assert.AreEqual(GiftOutcome.Accepted, result.Outcome);
            int place = state.Story.Rules.FirstUseAffection(state.Story.Catalog.Fact("likes_hot_cocoa").Depth);
            Assert.AreEqual(result.Affection, Her(state).giftAffection - gift, "記成禮物的好感的只有禮物本身的那一份");
            Assert.AreEqual(place + result.Affection, Her(state).affection - affection, "去處的那一份是一般的好感，在交出禮物之前先算");
            CollectionAssert.DoesNotContain(result.UsedFacts, "likes_hot_cocoa", "同一天同一件事只算一次：已經算在去處了");
            DateScore score = state.Story.FinishDate();
            CollectionAssert.Contains(score.UsedFacts, "likes_hot_cocoa");
        }

        [Test]
        public void Date_MemoriesLeftDuringTheDate_AreReportedAsNew()
        {
            GameState state = NewState(RelationshipStage.Dating);
            state.Story.BeginDate("cafe", 10);
            Assert.IsTrue(state.Story.AddMemory("first_cafe", 10), "活動的對話自己先 <<memory \"first_cafe\">>");
            DateScore score = state.Story.FinishDate();
            Assert.AreEqual(1, score.NewMemories.Count(id => id == "first_cafe"), "約會的結果和當天的總結要說得到這一筆，而且只說一次");
        }
    }
}
