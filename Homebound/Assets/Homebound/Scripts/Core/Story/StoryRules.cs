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
    /// 表在 tools-spine/results/numbers.md。第八批 W4-H（balance）把錢、約會的等級、里程碑的條件重調過一次（流程、日常、對話裡的回憶都接上之後量的；
    /// 驗收在 Tests/EditMode/Story/BalanceRouteTests，紀錄在 tools-balance/results/）。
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
        /// <summary>
        /// 每個上班日的收入（照下班的時段；一天結束時入帳）。這是「可以自由用的錢」，不是薪水。
        /// 第八批 W4-H（balance）：2,000／3,500／4,500 → 1,000／2,000／3,000。原本十二週收入 12 萬以上、用心的玩家最後還剩 4–8 萬，
        /// 錢不是取捨；現在準時下班一週 5,000，一次約會（去處＋一件事）大約是兩三天的收入，加班一天多賺一倍——「搭她那班車還是多賺一點」要想。
        /// </summary>
        public int incomeOnTime = 1000;
        public int incomeOvertime = 2000;
        public int incomeLastTrain = 3000;
        /// <summary>
        /// 星期六去咖啡廳打工：每一杯多少、做得很好的一杯另外多少（第八批 W4-H：900／300 → 300／200。原本一次打工 5,100，
        /// 比一整週準時下班還多，前五週存下來的錢讓後面怎麼花都花不完）。
        /// </summary>
        public int shiftPayPerCup = 300;
        public int shiftPayGreatBonus = 200;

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
        /// 「心意」——用上知道的事——要佔大部分）。第八批 W4-H：去處的上限 2 → 3（她特別喜歡的地方——資料加起來 +3 的——多一分，
        /// 選對地方才看得出差別；和「難忘」的門檻 11 → 14 一起調）。
        /// </summary>
        public int venueFitMax = 3;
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
        /// <summary>
        /// 總分到這裡是「開心」、「難忘」。第八批 W4-H：5／11 → 8／14。對話裡「記得」的選項、活動的節點都會用上知道的事之後，
        /// 用心的玩家一半以上的約會都是難忘（量到 52%）、幾乎沒有普通的；現在大約普通一成、開心六成、難忘三成。
        /// </summary>
        public int happyAt = 8;
        public int unforgettableAt = 14;
        /// <summary>三個等級的好感：普通、開心、難忘。</summary>
        public int affectionOrdinary = 2;
        public int affectionHappy = 5;
        public int affectionUnforgettable = 9;

        // ---- 禮物 ----

        /// <summary>禮物的 fit（−2 到 +3）對應的好感（索引 0 是 −2）。</summary>
        public List<int> giftAffectionByFit = new List<int> { 0, 0, 1, 2, 3, 4 };
        /// <summary>幾天之內第二份禮物不再加好感。</summary>
        public int giftCooldownDays = 3;

        // ---- 日常（第八批 W4-A daily：她每天在做的小事、請她喝一罐、三個小事件、下雨、她晚上的訊息；規則在 DailyLife）----

        /// <summary>看著她多久（秒）才算注意到她在做的那件小事（觀察：一天一次，看到了就結束）。</summary>
        public double observeSeconds = 2.0;
        /// <summary>請她喝一罐（公司站月台的自動販賣機）：一罐多少錢。一天一次；錢只動好感（用上她的事的那一點）。</summary>
        public int drinkPrice = 150;
        /// <summary>她睡著了：快到站時輕聲叫她，信任 +多少。不叫她不會怎樣。</summary>
        public int wakeTrust = 1;
        /// <summary>她今天很糟：安靜地陪她等車，信任 +多少。</summary>
        public int quietCompanyTrust = 1;
        /// <summary>列車誤點：多出來的五分鐘一起聊了幾句，熟悉度 +多少。</summary>
        public int delayChatFamiliarity = 1;
        /// <summary>下雨：一起撐一把傘走到路口，信任 +多少（另外留下回憶 shared_umbrella）。</summary>
        public int umbrellaTrust = 1;
        /// <summary>小事件的加分（熟悉度＋信任合計）一天最多幾點：日常是讓每天不一樣，不是拿來刷數值的。</summary>
        public int dailyBonusCap = 2;
        /// <summary>雨天：每兩週有幾天（平日；開頭兩天沒有）。</summary>
        public int rainPerFortnightMin = 1;
        public int rainPerFortnightMax = 2;
        /// <summary>列車誤點：每兩週幾次、晚幾分鐘（遊戲的分鐘）。</summary>
        public int delaysPerFortnight = 1;
        public int delayMinutes = 5;
        /// <summary>
        /// 她累、坐著的日子（加班、末班車那幾班；準時下班的尖峰她站著），在車上睡著的機率。這種日子本來就少（十二週大約六天），
        /// 0.5 的時候預設的存檔整整十二週只睡著一次，所以訂高一點。
        /// </summary>
        public double dozeChance = 0.75;
        /// <summary>她壓力大的日子，「今天很糟」表現在月台上的機率。</summary>
        public double badDayChance = 0.6;
        /// <summary>什麼特別的事都沒有的晚上，她傳一則訊息的機率（朋友以上）。</summary>
        public double plainNightMessageChance = 0.4;

        /// <summary>小事件的那一種加多少（熟悉度、信任）：wake 叫醒她、quiet 安靜陪她、delay 誤點的閒聊、umbrella 共撐一把傘。不認得的是 (0, 0)。</summary>
        public (int familiarity, int trust) DailyBonusFor(string kind)
        {
            switch (kind)
            {
                case "wake": return (0, wakeTrust);
                case "quiet": return (0, quietCompanyTrust);
                case "delay": return (delayChatFamiliarity, 0);
                case "umbrella": return (0, umbrellaTrust);
                default: return (0, 0);
            }
        }

        // ---- 一個人的回家路（第八批 early：她沒搭同一班車的那一天；規則在 EarlyLife）----

        /// <summary>
        /// 她不在你這一班的平日，回家路上有一小段「只有你的事」的機率（月台、車上、出站後的街上，EarlyLife.SegmentToday）。
        /// 不是 1：有的日子就只是安靜地回家（不變成每天的例行公事）。
        /// </summary>
        public double earlySegmentChance = 0.8;
        /// <summary>同一段幾天之內不再出現（兩個禮拜）。</summary>
        public int earlyRepeatDays = 14;
        /// <summary>那一段留下的「下次的話」，幾天之內遇到她還會提（跨一個週末還來得及）；之後就算了。</summary>
        public int earlyTellDays = 5;
        /// <summary>
        /// 說起前幾天看到的事、她收下你帶的小東西：熟悉度 +多少（照日常每天的上限 dailyBonusCap，和其他小事件合計）。
        /// 只有熟悉度：熟悉度不是任何里程碑和同意請求的條件，所以不會把十二週的節奏拉快。
        /// </summary>
        public int earlyFamiliarity = 1;

        // ---- 里程碑的條件（只決定能不能開口，R4）----

        /// <summary>
        /// 照片的回憶算不算進里程碑的「回憶幾筆」（第八批 W4-H）。**預設＝不算**（2026-12-10 照平衡量到的結果改的；使用者可以改回來）：
        /// 算的時候，從不拍照的用心玩家 20 局只有 5 局走得到告白；而且拍照是要先問她、她可以說不要的事（R5、R6），
        /// 不該變成「為了告白一直問她可不可以拍」。不算的時候相簿裡照樣有照片，只是告白（和其他里程碑）要的回憶筆數不看照片。
        /// 要改成算：這裡設成 true，同時把告白的 memories 改成 22（兩種的差別量在 tools-balance/results/REPORT.md）。
        /// </summary>
        public bool photosCountForMilestones = false;

        /// <summary>
        /// 第八批 W4-H（balance）：照用心的玩家「第 2–3 週聊得來、第 4–5 週朋友、第 6–7 週曖昧、第 8 週前後告白」調的（數字和量法在
        /// tools-balance/results/tuning-log.md）：
        /// <list type="bullet">
        /// <item>交換聯絡方式：知道 5 件 → 14 件（原本第 2 週就是朋友）。</item>
        /// <item>第一次約會（→ 曖昧；新加的一筆）：知道 26 件。原本交換完聯絡方式隔天就約得出去，朋友這一階只有一兩天。
        /// 還不到時「下車之後一起去坐坐」不出現、她也不會先開口（R4：只決定能不能開口；答不答應照舊是她的決定）。</item>
        /// <item>告白：知道 20 → 36 件（深的照舊 3 件）、回憶 6 → 14 筆（照片不算；照片算的話要 22 筆）、其中難忘 1 → 2 筆（不同的去處；只去咖啡廳的人最多 1 筆）、
        /// 信任 18 → 40；好感 60 照舊。對話裡的回憶（第一次聊開、交換聯絡方式、第一次約會、來你家…）、照片、禮物、日子都進來之後，
        /// 原本的 6 筆第 2–3 週就到了。信任 40 是「相處的時間」：守約的約會、好好接受她的拒絕一點一點累積，照片算或不算都一樣。</item>
        /// </list>
        /// 告白的回憶 14 筆是配「照片不算」（<see cref="photosCountForMilestones"/> 關著）量的：用心的玩家拍不拍照都是第 8 週左右（見回報）。
        /// </summary>
        public List<MilestoneRequirement> milestones = new List<MilestoneRequirement>
        {
            new MilestoneRequirement { requestId = "exchange_contacts", facts = 14 },
            new MilestoneRequirement { requestId = "first_date", facts = 26 },
            new MilestoneRequirement
            {
                requestId = "confess", facts = 36, deepFacts = 3, memories = 14, unforgettable = 2, affection = 60, trust = 40,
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
            if (observeSeconds <= 0 || drinkPrice < 0) problems.Add("觀察的秒數要大於 0；一罐飲料的錢不能是負的");
            if (wakeTrust < 0 || quietCompanyTrust < 0 || delayChatFamiliarity < 0 || umbrellaTrust < 0 || dailyBonusCap < 0)
                problems.Add("日常的小事只會加一點點、不會扣分（數字不能是負的）");
            if (rainPerFortnightMin < 0 || rainPerFortnightMax < rainPerFortnightMin || rainPerFortnightMax > 10) problems.Add("雨天的天數要在 0–10，最少不能比最多多");
            if (delaysPerFortnight < 0 || delayMinutes < 0) problems.Add("誤點的次數、分鐘不能是負的");
            if (dozeChance < 0 || dozeChance > 1 || badDayChance < 0 || badDayChance > 1 || plainNightMessageChance < 0 || plainNightMessageChance > 1)
                problems.Add("日常的機率必須在 0–1 之間");
            if (earlySegmentChance < 0 || earlySegmentChance > 1) problems.Add("一個人的回家路的機率必須在 0–1 之間");
            if (earlyRepeatDays < 0 || earlyTellDays < 0 || earlyFamiliarity < 0) problems.Add("一個人的回家路的天數、熟悉度不能是負的");
            if (milestones != null)
                foreach (MilestoneRequirement m in milestones)
                    if (m == null || string.IsNullOrEmpty(m.requestId)) problems.Add("里程碑的條件要寫同意請求的 id");
                    else if (m.facts < m.deepFacts || m.memories < m.unforgettable) problems.Add($"{m.requestId}：總數不能比其中的一部分少");
            return problems;
        }
    }
}
