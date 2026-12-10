using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using Homebound.Core;
using Homebound.Runtime.Content;
using Homebound.Tests.EditMode.StoryLayer;

namespace Homebound.Tests.EditMode.Early
{
    /// <summary>
    /// 【自動測試】一個人的回家路（第八批 early）的規則（Core 的 <see cref="EarlyLife"/>，不進 Play Mode）：
    /// 表本身、每一段都演得到（條件不會互相擋死）、兩個禮拜內不重複、照種子固定、選項不碰她的任何數值也不多給「知道的事」、
    /// 帶給她的東西一次一樣（可頌只放到隔天）、遇到她時一天一次（先問東西、再說那件事；說過、超過天數就不提）、熟悉度照日常每天的上限。
    /// </summary>
    public class EarlyRulesTests
    {
        const string Heroine = CharacterIds.Heroine;

        static StoryCatalog Real()
        {
            StoryCatalog catalog = StoryRealContentBotTests.RealCatalog(out string message);
            Assert.AreEqual(string.Empty, message, "真的內容要讀得乾淨");
            return catalog;
        }

        static GameState State(RelationshipStage stage, StoryCatalog catalog = null, Mood mood = Mood.Neutral) =>
            StoryTestUtil.NewState(stage, catalog ?? Real(), new StoryRules(), mood);

        static EarlyDayContext Context(GameState s, int day, bool rainy = false, DeparturePeriod period = DeparturePeriod.OnTime, bool sheRides = true) => new EarlyDayContext
        {
            Seed = s.Seed, Day = day, Stage = s.Relationships.StageOf(Heroine), Story = s.Story, Relationships = s.Relationships,
            History = s.Events.History, Rainy = rainy, Period = period, SheRidesToday = sheRides,
        };

        // ---- 表 ----

        [Test]
        public void Table_IsValid_AtLeastTwentySegments_EveryPlaceAndKind()
        {
            CollectionAssert.IsEmpty(EarlyLife.Validate(), "段落表本身的檢查");
            Assert.GreaterOrEqual(EarlyLife.Segments.Count, 20, "至少二十段");
            foreach (EarlyPlace place in new[] { EarlyPlace.Platform, EarlyPlace.Train, EarlyPlace.Street })
                Assert.GreaterOrEqual(EarlyLife.Segments.Count(s => s.Place == place), 5, $"{place}：至少五段");
            foreach (EarlyKind kind in new[] { EarlyKind.Seed, EarlyKind.Prepare, EarlyKind.OwnLife, EarlyKind.Anticipation })
                Assert.Greater(EarlyLife.Segments.Count(s => s.Kind == kind), 0, $"{kind}：至少一段");
            StoryCatalog catalog = Real();
            foreach (EarlySegment s in EarlyLife.Segments)
            {
                foreach (string fact in s.Facts) Assert.IsNotNull(catalog.Fact(fact), $"{s.Id}：要先知道的 {fact} 不在 facts.json");
                Assert.IsTrue(s.Options.Any(o => o.Seed || o.Item.Length > 0 || o.Flag.Length > 0) || s.Kind == EarlyKind.Anticipation,
                    $"{s.Id}：每一段都要連到她或連到明天（下次的話、帶給她的東西、你自己的生活、期待）");
                foreach (EarlyOption o in s.Options)
                {
                    // 替她準備的小東西是幾百圓的等級；你自己的生活（一包豆子、寄回家的點心）最多兩千多
                    if (o.Item.Length > 0) Assert.LessOrEqual(o.Cost, 500, $"{o.Id}：替她準備的是小東西（幾百圓的等級）");
                    else Assert.LessOrEqual(o.Cost, 2500, $"{o.Id}：你自己的生活，也只是下班路上的小花費");
                }
            }
            Assert.IsTrue(EarlyLife.Segments.Any(s => s.Options.Any(o => o.Item.Length > 0)), "有替下次準備的小東西");
        }

        /// <summary>每一段都有一個情境讓它出現（條件不會互相擋死）：階段、週數、星期幾、天氣、時段、海報、要先知道的事、旗標都給它需要的。</summary>
        [Test]
        public void EverySegment_HasADayItCanAppear()
        {
            StoryCatalog catalog = Real();
            foreach (EarlySegment segment in EarlyLife.Segments)
            {
                // 要先知道的事有它自己的階段（例如亮著燈的窗要聊得來以後才聽得到）：關係推到兩個裡面比較高的那一階
                RelationshipStage stage = segment.MinStage;
                foreach (string fact in segment.Facts)
                    if (catalog.Fact(fact).MinStage > stage) stage = catalog.Fact(fact).MinStage;
                Assert.LessOrEqual(stage, segment.MaxStage, $"{segment.Id}：要先知道的事的階段，不能超過這一段的最高階段");
                GameState s = State(stage, catalog);
                foreach (string fact in segment.Facts) Assert.IsTrue(s.Story.Learn(fact, 0, LearnWays.Event).IsNew, $"{segment.Id}：知道 {fact}");
                if (segment.Flag.Length > 0) s.Relationships.SetFlag(Heroine, segment.Flag);
                bool found = false;
                string last = string.Empty;
                for (int day = 0; day < 12 * 7 && !found; day++)
                {
                    if (!DailyLife.IsWeekday(day)) continue;
                    foreach (DeparturePeriod period in new[] { DeparturePeriod.OnTime, DeparturePeriod.Overtime })
                    {
                        EarlyDayContext c = Context(s, day, rainy: (segment.When & EarlyWhen.Rainy) != 0, period: period,
                            sheRides: (segment.When & EarlyWhen.SheIsOff) == 0);
                        if (EarlyLife.Eligible(segment, c, s.Story.Rules, out last))
                        {
                            found = true;
                            break;
                        }
                    }
                }
                Assert.IsTrue(found, $"{segment.Id}：十二週裡找不到它能出現的一天（最後一個原因：{last}）");
            }
        }

        /// <summary>每個平日都是她不在的日子（最壞的情況）：十二週裡同一段兩個禮拜內不重複；一半以上的日子有一段；照種子固定。</summary>
        [Test]
        public void EveryWeekdayAlone_NoSegmentRepeatsWithinTwoWeeks_AndItIsDeterministic()
        {
            StoryCatalog catalog = Real();
            foreach (int seed in new[] { 1, 2, 3, 4, 5 })
            {
                GameState s = StoryTestUtil.NewState(RelationshipStage.Acquaintance, catalog, new StoryRules(), Mood.Neutral, seed);
                var picks = new List<(int day, string id)>();
                var again = new List<string>();
                int weekdays = 0;
                for (int day = 0; day < 12 * 7; day++)
                {
                    if (!DailyLife.IsWeekday(day)) continue;
                    weekdays++;
                    if (day == 14) TestUtil.AdvanceTo(s, Heroine, RelationshipStage.Chatting);
                    if (day == 28) TestUtil.AdvanceTo(s, Heroine, RelationshipStage.Friends);
                    EarlyDayContext c = Context(s, day, rainy: DailyLife.IsRainy(seed, day, s.Story.Rules), period: day % 3 == 0 ? DeparturePeriod.Overtime : DeparturePeriod.OnTime);
                    EarlySegment pick = EarlyLife.SegmentToday(c, s.Story.Rules);
                    Assert.AreSame(pick, EarlyLife.SegmentToday(c, s.Story.Rules), "同一天問兩次，結果一樣");
                    if (pick == null) continue;
                    foreach ((int day, string id) previous in picks)
                        if (previous.id == pick.Id) Assert.GreaterOrEqual(day - previous.day, s.Story.Rules.earlyRepeatDays, $"種子 {seed}：{pick.Id} 在第 {previous.day + 1} 天和第 {day + 1} 天都出現");
                    picks.Add((day, pick.Id));
                    s.BeginEvent(EarlyLife.Definition(pick.EventId), day).End();
                    again.Add(pick.Id);
                }
                Assert.Greater(picks.Count, weekdays / 2, $"種子 {seed}：她不在的平日，一半以上有一段（{picks.Count}/{weekdays}）");
                Assert.Less(picks.Count, weekdays, $"種子 {seed}：不是每一天都有（不變成例行公事）");
                Assert.GreaterOrEqual(again.Distinct().Count(), 12, $"種子 {seed}：十二週裡至少看到十二種不同的段落");
            }
        }

        [Test]
        public void NoSegment_OnWeekends_OrWithoutTheStoryLayer()
        {
            GameState s = State(RelationshipStage.Chatting);
            Assert.IsNull(EarlyLife.SegmentToday(Context(s, 5), s.Story.Rules), "星期六沒有通勤");
            GameState empty = StoryTestUtil.NewState(RelationshipStage.Chatting, StoryCatalog.Empty, new StoryRules());
            for (int day = 0; day < 10; day++) Assert.IsNull(EarlyLife.SegmentToday(Context(empty, day), empty.Story.Rules), "沒有她的事的資料：什麼都沒有");
            var never = new StoryRules { earlySegmentChance = 0 };
            for (int day = 0; day < 30; day++) Assert.IsNull(EarlyLife.SegmentToday(Context(s, day), never), "機率是 0：開工前的樣子");
        }

        // ---- 選項：只花你的錢、只記你的事 ----

        [Test]
        public void Choose_SpendsYourMoney_NeverTouchesHerNumbers_NorWhatYouKnow()
        {
            GameState s = State(RelationshipStage.Chatting);
            s.Story.Earn(0, 20000, "【自動測試】");
            RelationshipState before = s.Relationships.Get(Heroine);
            int facts = s.Story.KnownCount, memories = s.Story.MemoryCount;
            int day = 9;
            foreach (EarlySegment segment in EarlyLife.Segments)
                foreach (EarlyOption o in segment.Options)
                {
                    foreach (string flag in s.Relationships.Get(Heroine).flags.Where(f => f.StartsWith(EarlyLife.ItemFlagPrefix)).ToList())
                        s.Relationships.ClearFlag(Heroine, flag);
                    int money = s.Story.Money;
                    Assert.IsTrue(EarlyLife.Choose(s.Story, s.Relationships, day, o.Id), o.Id);
                    Assert.AreEqual(money - o.Cost, s.Story.Money, $"{o.Id}：花了 {o.Cost} 圓");
                    if (o.Cost > 0) Assert.AreEqual(o.Note, s.Story.Ledger.Last().reason, $"{o.Id}：收支的原因是當天總結的那一句");
                    if (o.Flag.Length > 0) Assert.IsTrue(s.Relationships.HasFlag(Heroine, o.Flag), o.Id);
                    if (o.Seed) Assert.AreEqual(o.Id, EarlyLife.PendingSeed(s.Relationships, day + 1, s.Story.Rules)?.optionId, $"{o.Id}：留下下次的話");
                    if (o.Item.Length > 0) Assert.AreEqual(o.Item, EarlyLife.HeldItem(s.Relationships, day)?.itemId, o.Id);
                }
            RelationshipState after = s.Relationships.Get(Heroine);
            Assert.AreEqual(before.familiarity, after.familiarity, "她不在場：熟悉度不動");
            Assert.AreEqual(before.affection, after.affection, "好感不動");
            Assert.AreEqual(before.trust, after.trust, "信任不動");
            Assert.AreEqual(before.stage, after.stage);
            Assert.AreEqual(facts, s.Story.KnownCount, "不多給「知道的事」");
            Assert.AreEqual(memories, s.Story.MemoryCount, "不留回憶");
        }

        [Test]
        public void Items_OneAtATime_CroissantOnlyKeepsUntilTomorrow_CannotBuyWithoutMoney()
        {
            GameState s = State(RelationshipStage.Chatting);
            s.Story.Earn(0, 5000, "【自動測試】");
            Assert.IsTrue(EarlyLife.Choose(s.Story, s.Relationships, 10, "bakery.two"));
            Assert.IsFalse(EarlyLife.CanChoose(s.Story, s.Relationships, 10, "candy.buy", out string why), "手上已經有一樣：" + why);
            Assert.AreEqual("croissant", EarlyLife.HeldItem(s.Relationships, 11)?.itemId, "隔天還可以拿給她");
            Assert.IsNull(EarlyLife.HeldItem(s.Relationships, 12), "可頌只放到隔天");
            string note = EarlyLife.Expire(s.Relationships, 12, s.Story.Rules);
            StringAssert.Contains("可頌", note, "放太久的：你自己吃掉了（當天總結寫一句）");
            StringAssert.Contains("吃掉了", note);
            Assert.IsTrue(EarlyLife.CanChoose(s.Story, s.Relationships, 12, "candy.buy", out _), "收掉之後可以再買別的");
            Assert.IsTrue(EarlyLife.Choose(s.Story, s.Relationships, 12, "candy.buy"));
            Assert.AreEqual("throat_candy", EarlyLife.HeldItem(s.Relationships, 20)?.itemId, "喉糖放得久");

            GameState poor = State(RelationshipStage.Chatting);
            while (poor.Story.Money > 100) poor.Story.TrySpend(0, poor.Story.Money - 100, "【自動測試】");
            Assert.IsFalse(EarlyLife.CanChoose(poor.Story, poor.Relationships, 3, "dinner.cook", out string short_), "錢不夠：" + short_);
            Assert.IsFalse(EarlyLife.Choose(poor.Story, poor.Relationships, 3, "dinner.cook"));
            Assert.AreEqual(100, poor.Story.Money, "錢不夠就不付");
        }

        // ---- 遇到她的時候 ----

        [Test]
        public void Followup_OncePerDay_OfferBeforeSeed_OnlyFromChatting_SeedExpires()
        {
            GameState s = State(RelationshipStage.Acquaintance);
            s.Story.Earn(0, 5000, "【自動測試】");
            StoryRules rules = s.Story.Rules;
            Assert.IsTrue(EarlyLife.Choose(s.Story, s.Relationships, 3, "door.stand"));
            Assert.AreEqual(string.Empty, EarlyLife.FollowupKind(s.Relationships, 4, RelationshipStage.Acquaintance, false, true, rules), "聊得來以前不說");
            Assert.AreEqual(EarlyLife.FollowupSeed, EarlyLife.FollowupKind(s.Relationships, 4, RelationshipStage.Chatting, false, true, rules));
            Assert.AreEqual(string.Empty, EarlyLife.FollowupKind(s.Relationships, 4, RelationshipStage.Chatting, true, true, rules), "一天一次");
            Assert.AreEqual(string.Empty, EarlyLife.FollowupKind(s.Relationships, 3, RelationshipStage.Chatting, false, true, rules), "當天看到的事，隔天才說");
            Assert.AreEqual(string.Empty, EarlyLife.FollowupKind(s.Relationships, 3 + rules.earlyTellDays + 1, RelationshipStage.Chatting, false, true, rules), "太久了就不提");
            Assert.AreEqual("昨天", EarlyLife.When(3, 4));
            Assert.AreEqual("上星期五", EarlyLife.When(4, 7), "星期五看到、星期一說");

            Assert.IsTrue(EarlyLife.Choose(s.Story, s.Relationships, 4, "warmer.two"));
            Assert.AreEqual(EarlyLife.FollowupOffer, EarlyLife.FollowupKind(s.Relationships, 5, RelationshipStage.Chatting, false, true, rules), "手上有東西：先問她要不要");
            Assert.AreEqual(EarlyLife.FollowupSeed, EarlyLife.FollowupKind(s.Relationships, 5, RelationshipStage.Chatting, false, false, rules), "今天不能開口問：說那件事");
        }

        [Test]
        public void ToldAndGave_OnlyFamiliarity_WithinTheDailyCap()
        {
            GameState s = State(RelationshipStage.Chatting);
            s.Story.Earn(0, 5000, "【自動測試】");
            EarlyLife.Choose(s.Story, s.Relationships, 3, "door.stand");
            EarlyLife.Choose(s.Story, s.Relationships, 3, "warmer.two");
            RelationshipState before = s.Relationships.Get(Heroine);
            Assert.AreEqual(s.Story.Rules.earlyFamiliarity, EarlyLife.Told(s.Story, s.Relationships, 4));
            Assert.AreEqual(s.Story.Rules.earlyFamiliarity, EarlyLife.Gave(s.Story, s.Relationships, 4));
            Assert.AreEqual(0, s.Story.DailyBonus(4, 5, 5, "【自動測試】上限"), "和其他小事件合計，一天最多 dailyBonusCap");
            RelationshipState after = s.Relationships.Get(Heroine);
            Assert.AreEqual(before.familiarity + s.Story.Rules.dailyBonusCap, after.familiarity);
            Assert.AreEqual(before.affection, after.affection, "不是禮物：好感不動");
            Assert.AreEqual(before.trust, after.trust, "信任不動");
            Assert.IsNull(EarlyLife.PendingSeed(s.Relationships, 5, s.Story.Rules), "說過了就不再提");
            Assert.IsNull(EarlyLife.HeldItem(s.Relationships, 5), "給了就不在手上");
        }

        /// <summary>問她要不要（offer_snack）照同意閘門：她壓力大的日子說今天先不要（R6），答不答應只看關係和心情（R9）。</summary>
        [Test]
        public void OfferSnackRequest_IsInTheLibrary_SheCanSayNo()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>("Assets/Homebound/Content/ContentLibrary.asset");
            ConsentRequestDefinition request = library.ConsentDefinitions().FirstOrDefault(r => r.id == EarlyLife.OfferRequestId);
            Assert.IsNotNull(request, "內容清單裡有 offer_snack");
            CollectionAssert.IsEmpty(request.Validate(), "合格的請求（一定有她說不要的心情）");
            Assert.AreEqual(RelationshipStage.Chatting, request.askMinimumStage, "聊得來以後才問得出口");
            Assert.IsFalse(request.isMilestone);
            Assert.AreEqual(string.Empty, request.companionDestination, "不帶同行");
            CollectionAssert.Contains(request.declineMoods, Mood.Stressed, "壓力大的日子她說今天先不要");
            var her = new RelationshipState { characterId = Heroine, stage = RelationshipStage.Chatting, mood = Mood.Stressed };
            Assert.AreEqual(ConsentOutcome.NotNow, ConsentDecision.Decide(request, her));
            her.mood = Mood.Neutral;
            Assert.AreEqual(ConsentOutcome.Accepted, ConsentDecision.Decide(request, her));
        }
    }
}
