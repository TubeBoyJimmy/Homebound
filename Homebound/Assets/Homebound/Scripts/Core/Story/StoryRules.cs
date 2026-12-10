using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 里程碑「能不能開口」多出來的條件（第八批，DESIGN「第八批」第三節第 5 點）：只決定這個請求的選項出不出現、她會不會提出，
    /// 不會變成她回答的理由（R4）——條件到了之後答不答應，照舊由同意閘門決定（她還是可以說「現在不要」「還不到時候」）。
    /// </summary>
    [Serializable]
    public sealed class MilestoneRequirement
    {
        /// <summary>同意請求的 id（例如 exchange_contacts、confess）。</summary>
        public string requestId;
        /// <summary>知道她幾件事。</summary>
        public int facts;
        /// <summary>其中至少幾件是深的。</summary>
        public int deepFacts;
        /// <summary>回憶至少幾筆。</summary>
        public int memories;
        /// <summary>其中至少幾筆是難忘的約會。</summary>
        public int unforgettable;
        /// <summary>好感至少多少（0＝不看）。</summary>
        public int affection;
        /// <summary>信任至少多少（0＝不看）。</summary>
        public int trust;
    }

    /// <summary>
    /// 「她的事」這一層的數字（第八批）：知道、用上、話題的上限、錢、約會的評分、禮物、回憶、里程碑的條件。
    /// 都集中在這裡，可以調；預設值是 2026-12-10 用規則核心的機器人玩家（Tests/EditMode/Story/RouteSim）調出來的，
    /// 表在 tools-spine/results/numbers.md。
    /// </summary>
    [Serializable]
    public sealed class StoryRules
    {
        /// <summary>新存檔、舊存檔升級時錢包裡一開始有多少（圓）。</summary>
        public const int DefaultStartingMoney = 3000;

        // ---- 她的事 ----

        /// <summary>知道一件事：熟悉度（淺／中／深）。</summary>
        public int learnFamiliarityShallow = 1;
        public int learnFamiliarityMedium = 2;
        public int learnFamiliarityDeep = 3;
        /// <summary>知道一件深的事：她願意說，另外好感 +1。</summary>
        public int learnAffectionDeep = 1;

        /// <summary>第一次用上一件事：好感（淺／中／深）。</summary>
        public int useAffectionShallow = 2;
        public int useAffectionMedium = 3;
        public int useAffectionDeep = 4;
        /// <summary>第二次用上同一件事：好感。第三次以後：<see cref="useAffectionLater"/>。同一天同一件事只算一次。</summary>
        public int useAffectionSecond = 1;
        public int useAffectionLater = 0;

        // ---- 話題 ----

        /// <summary>一天最多從話題知道幾件新的事（月台、車上、約會加起來）。</summary>
        public int dailyTopics = 2;
        /// <summary>選單一次最多擺幾個話題（另外一定有「只是隨便聊聊」）。</summary>
        public int topicChoices = 3;
        /// <summary>每次相遇能聊幾個話題：月台、加班巧遇、車上、約會。</summary>
        public int topicsPerPlatform = 1;
        public int topicsPerOvertime = 1;
        public int topicsPerTrain = 1;
        public int topicsPerDate = 2;
        /// <summary>她累或壓力大的日子，深的話題聊不起來（選單不擺）。</summary>
        public bool deepTopicsNeedCalmMood = true;

        /// <summary>隨便聊聊：熟悉度 +多少，一天一次。</summary>
        public int smallTalkFamiliarity = 1;
        /// <summary>最近幾天聊過的隨便聊聊不再出現。</summary>
        public int smallTalkRepeatDays = 5;

        /// <summary>她提起以前的事：最近幾天提過的不再提；有可以提的回憶時，一次相遇提起的機率。</summary>
        public int callbackRepeatDays = 3;
        public double callbackChance = 0.5;

        // ---- 錢 ----

        public int startingMoney = DefaultStartingMoney;
        /// <summary>每個上班日的收入（照下班的時段；一天結束時入帳）。</summary>
        public int incomeOnTime = 2000;
        public int incomeOvertime = 3500;
        public int incomeLastTrain = 4500;
        /// <summary>星期六去咖啡廳打工（第三波接）：每一杯多少、做得很好的一杯另外多少。</summary>
        public int shiftPayPerCup = 900;
        public int shiftPayGreatBonus = 300;

        // ---- 星期六、約會的流程（第八批第三波，flow）----

        /// <summary>一次約會最多做幾件事（活動點；舊去處坐下時做的那一件也算）。第三件的標記提示「今天差不多了」。</summary>
        public int maxActivitiesPerDate = 2;
        /// <summary>
        /// 星期六約好了卻沒有去（放她鴿子）：信任減多少。不做懲罰的玩法——她晚上傳一則訊息、這個約取消，只有這一點信任
        /// （她答不答應任何請求照舊只看同意閘門；信任本來就是同意請求的門檻之一，所以數字很小）。
        /// </summary>
        public int saturdayNoShowTrust = 2;

        // ---- 約會的評分 ----

        /// <summary>新鮮感：第一次去 +多少；隔了 <see cref="noveltyLongAgoDays"/> 天以上再去 +多少。</summary>
        public int noveltyFirstVisit = 3;
        public int noveltyLongAgo = 1;
        public int noveltyLongAgoDays = 14;
        /// <summary>短時間內又去同一個地方：最近 <see cref="repeatWindowDays"/> 天裡每去過一次扣多少。</summary>
        public int repeatWindowDays = 7;
        public int repeatPenalty = 2;
        /// <summary>
        /// 去處合不合她、每一件做的事合不合她，各自最多算幾分、最少算幾分（資料寫了好幾條喜歡的時候不會一下子就難忘：
        /// 「心意」——用上知道的事——要佔大部分）。
        /// </summary>
        public int venueFitMax = 2;
        public int venueFitMin = -2;
        public int activityFitMax = 1;
        public int activityFitMin = -1;
        /// <summary>這次約會用上幾件知道的事（有加到好感的那種）：每件幾分、最多幾分。</summary>
        public int usePoints = 2;
        public int usePointsMax = 6;
        /// <summary>她今天的心情：開心、累、壓力大。</summary>
        public int moodHappy = 1;
        public int moodTired = -1;
        public int moodStressed = -1;
        /// <summary>禮物合不合（禮物的 fit）：≥2、1 各幾分。合不上的禮物是 0（不會讓約會變差：猜錯不扣分，禮物也不能讓她的回答變差）。</summary>
        public int giftPointsGreat = 1;
        public int giftPointsGood = 0;
        /// <summary>總分到這裡是「開心」、「難忘」。</summary>
        public int happyAt = 5;
        public int unforgettableAt = 11;
        /// <summary>三個等級的好感：普通、開心、難忘。</summary>
        public int affectionOrdinary = 2;
        public int affectionHappy = 5;
        public int affectionUnforgettable = 9;

        // ---- 禮物 ----

        /// <summary>禮物的 fit（−2 到 +3）對應的好感（索引 0 是 −2）。</summary>
        public List<int> giftAffectionByFit = new List<int> { 0, 0, 1, 2, 3, 4 };
        /// <summary>幾天之內第二份禮物不再加好感。</summary>
        public int giftCooldownDays = 3;

        // ---- 里程碑的條件（只決定能不能開口，R4）----

        public List<MilestoneRequirement> milestones = new List<MilestoneRequirement>
        {
            new MilestoneRequirement { requestId = "exchange_contacts", facts = 5 },
            new MilestoneRequirement
            {
                requestId = "confess", facts = 20, deepFacts = 3, memories = 6, unforgettable = 1, affection = 60, trust = 18,
            },
        };

        public int TopicsPer(string place)
        {
            switch (place)
            {
                case StoryCatalog.Platform: return topicsPerPlatform;
                case StoryCatalog.Overtime: return topicsPerOvertime;
                case StoryCatalog.Train: return topicsPerTrain;
                case StoryCatalog.Date: return topicsPerDate;
                default: return 1;
            }
        }

        public int IncomeFor(DeparturePeriod period)
        {
            switch (period)
            {
                case DeparturePeriod.OnTime: return incomeOnTime;
                case DeparturePeriod.Overtime: return incomeOvertime;
                default: return incomeLastTrain;
            }
        }

        public int LearnFamiliarity(int depth) => depth >= 3 ? learnFamiliarityDeep : depth == 2 ? learnFamiliarityMedium : learnFamiliarityShallow;

        public int FirstUseAffection(int depth) => depth >= 3 ? useAffectionDeep : depth == 2 ? useAffectionMedium : useAffectionShallow;

        /// <summary>第 n 次（從 1 算）用上一件這個深淺的事，好感加多少。</summary>
        public int UseAffection(int depth, int nth) => nth <= 1 ? FirstUseAffection(depth) : nth == 2 ? useAffectionSecond : useAffectionLater;

        public int TierAffection(DateTier tier) =>
            tier == DateTier.Unforgettable ? affectionUnforgettable : tier == DateTier.Happy ? affectionHappy : affectionOrdinary;

        public DateTier TierFor(int total) => total >= unforgettableAt ? DateTier.Unforgettable : total >= happyAt ? DateTier.Happy : DateTier.Ordinary;

        public int MoodPoints(Mood mood) => mood == Mood.Happy ? moodHappy : mood == Mood.Tired ? moodTired : mood == Mood.Stressed ? moodStressed : 0;

        public int GiftPoints(int fit) => Math.Max(0, fit >= 2 ? giftPointsGreat : fit == 1 ? giftPointsGood : 0);

        public int GiftAffection(int fit)
        {
            if (giftAffectionByFit == null || giftAffectionByFit.Count == 0) return 0;
            int index = Math.Max(0, Math.Min(giftAffectionByFit.Count - 1, fit + 2));
            return Math.Max(0, giftAffectionByFit[index]);
        }

        public MilestoneRequirement Requirement(string requestId)
        {
            if (milestones == null || string.IsNullOrEmpty(requestId)) return null;
            foreach (MilestoneRequirement m in milestones)
                if (m != null && m.requestId == requestId) return m;
            return null;
        }

        public List<string> Validate()
        {
            var problems = new List<string>();
            if (dailyTopics < 0 || topicChoices < 1) problems.Add("話題的上限不能是負的，選單至少擺一個");
            if (topicsPerPlatform < 0 || topicsPerOvertime < 0 || topicsPerTrain < 0 || topicsPerDate < 0) problems.Add("每次相遇能聊的話題數不能是負的");
            if (startingMoney < 0 || incomeOnTime < 0 || incomeOvertime < 0 || incomeLastTrain < 0) problems.Add("錢的數字不能是負的");
            if (shiftPayPerCup < 0 || shiftPayGreatBonus < 0) problems.Add("打工的錢不能是負的");
            if (maxActivitiesPerDate < 1) problems.Add("一次約會至少可以做一件事");
            if (saturdayNoShowTrust < 0) problems.Add("放鴿子的信任是「減多少」，不能是負的");
            if (happyAt > unforgettableAt) problems.Add("「開心」的門檻不能比「難忘」高");
            if (affectionOrdinary < 0 || affectionHappy < affectionOrdinary || affectionUnforgettable < affectionHappy)
                problems.Add("約會三個等級的好感要由小到大");
            if (giftCooldownDays < 0 || repeatWindowDays < 0 || smallTalkRepeatDays < 0 || callbackRepeatDays < 0) problems.Add("天數不能是負的");
            if (callbackChance < 0 || callbackChance > 1) problems.Add("提起以前的事的機率必須在 0–1 之間");
            if (milestones != null)
                foreach (MilestoneRequirement m in milestones)
                    if (m == null || string.IsNullOrEmpty(m.requestId)) problems.Add("里程碑的條件要寫同意請求的 id");
                    else if (m.facts < m.deepFacts || m.memories < m.unforgettable) problems.Add($"{m.requestId}：總數不能比其中的一部分少");
            return problems;
        }
    }
}
