using Yarn.Unity;
using Homebound.Core;
using Homebound.Runtime.Commute;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 第八批（early）一個人的回家路的對話函式和指令。和 <see cref="DailyYarnActions"/> 一樣只負責「讓 Yarn 認得」：
    /// 實際做的事在通勤流程（<see cref="CommuteLoop"/>，CommuteLoop.Early.cs）和 Core（<see cref="EarlyLife"/>）。
    /// <para><b>沒有進行中的對話、沒有通勤流程時，函式回傳預設值、指令什麼都不做，都不出聲。</b></para>
    /// <list type="bullet">
    /// <item>一個人的那一段：<c>&lt;&lt;early_choose "id"&gt;&gt;</c>（選了哪一個選項）、<c>early_can("id")</c>（錢夠不夠、手上有沒有別的東西）、<c>early_cost("id")</c>、
    /// <c>early_place()</c>、<c>early_tally()</c>（通勤筆記）、<c>early_venue_cost("cafe")</c>（去處兩個人要花多少）、<c>&lt;&lt;early_go_home&gt;&gt;</c>（直接回家）。</item>
    /// <item>遇到她的時候：<c>early_followup()</c>（offer／seed／空字串）、<c>early_seed_node()</c>、<c>early_seed_opt()</c>、<c>early_when()</c>、
    /// <c>early_item()</c>、<c>early_item_name()</c>、<c>early_item_when()</c>；<c>&lt;&lt;early_told&gt;&gt;</c>、<c>&lt;&lt;early_give&gt;&gt;</c>、<c>&lt;&lt;early_keep&gt;&gt;</c>、<c>&lt;&lt;early_later&gt;&gt;</c>。</item>
    /// </list>
    /// 錢、你帶的東西都不會改變她對任何同意請求的回答（R4、R9）：它們只決定選項出不出現、她說什麼台詞。
    /// </summary>
    public static class EarlyYarnActions
    {
        static DialogueBridge Bridge => DialogueBridge.Current;
        static CommuteLoop Loop => CommuteLoop.Current;

        // ---- 一個人的那一段 ----

        /// <summary><c>&lt;&lt;early_choose "bakery.two"&gt;&gt;</c>：選了這個選項（付錢、記下下次的話、帶給她的東西、你自己的生活）。不碰她的任何數值。</summary>
        [YarnCommand("early_choose")]
        public static void Choose(string optionId)
        {
            if (Bridge == null || Loop == null) return;
            Loop.EarlyChoose(Bridge, optionId);
        }

        /// <summary><c>early_can("bakery.two")</c>：這個選項現在選不選得了（錢夠；要買給她的東西時，手上還沒有別的）。用在要花錢的選項的條件。</summary>
        [YarnFunction("early_can")]
        public static bool Can(string optionId) => Bridge != null && Loop != null && Loop.EarlyCan(Bridge, optionId);

        /// <summary><c>early_cost("warmer.one")</c>：這個選項要花多少錢（排好的字，例如 1,500；台詞裡寫「{early_cost(…)} 圓」）。</summary>
        [YarnFunction("early_cost")]
        public static string Cost(string optionId) => Amount(EarlyLife.Option(optionId)?.Cost ?? 0);

        /// <summary><c>early_place()</c>：現在在哪裡（platform 公司站的月台、train 車上、street 住家站出站後的街上）。</summary>
        [YarnFunction("early_place")]
        public static string Place() => Loop != null ? Loop.EarlyPlaceNow : "platform";

        /// <summary><c>early_tally()</c>：通勤筆記上，今天和明天是星期幾、搭這一班幾次、遇到她幾次（一句話）。</summary>
        [YarnFunction("early_tally")]
        public static string Tally() => Loop != null ? Loop.EarlyTally() : string.Empty;

        /// <summary><c>early_venue_cost("cafe")</c>：這個去處兩個人要花多少（venues.json；排好的字，例如 1,700。只是讓你知道錢之後花在哪裡）。</summary>
        [YarnFunction("early_venue_cost")]
        public static string VenueCost(string venueId) => Amount(Bridge != null ? Bridge.Session.Story.VenueCost(venueId) : 0);

        static string Amount(int yen) => yen.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary><c>&lt;&lt;early_go_home&gt;&gt;</c>：直接回家（對話結束之後，一句旁白帶過剩下的路；那一天街上還有那一段時先演完）。</summary>
        [YarnCommand("early_go_home")]
        public static void GoHome()
        {
            if (Loop != null) Loop.EarlyGoHome();
        }

        // ---- 遇到她的時候 ----

        /// <summary><c>early_followup()</c>：這一次聊天的開場要說什麼——offer（問她要不要你帶的東西）、seed（說起前幾天看到的事）、或空字串。</summary>
        [YarnFunction("early_followup")]
        public static string Followup() => Bridge != null && Loop != null ? Loop.EarlyFollowup(Bridge) : string.Empty;

        /// <summary><c>early_seed_opt()</c>：那件事是哪一個選項留下的（例如 dinner.cook；台詞照這個換說法）。</summary>
        [YarnFunction("early_seed_opt")]
        public static string SeedOption() => Bridge != null && Loop != null ? Loop.EarlySeedOption(Bridge.Session.Day) : string.Empty;

        /// <summary><c>early_seed_node()</c>：說起那件事的節點（Early_Tell_段落 id）；沒有是空字串。</summary>
        [YarnFunction("early_seed_node")]
        public static string SeedNode()
        {
            EarlySegment segment = EarlyLife.SegmentOfOption(SeedOption());
            return segment != null ? segment.TellNode : string.Empty;
        }

        /// <summary><c>early_when()</c>：那件事是什麼時候看到的（昨天、前天、上星期五、前幾天）。</summary>
        [YarnFunction("early_when")]
        public static string When() => Bridge != null && Loop != null ? Loop.EarlySeedWhen(Bridge.Session.Day) : "昨天";

        /// <summary><c>early_item()</c>：手上那一樣要給她的東西（warmer_pack、croissant、throat_candy；沒有是空字串）。</summary>
        [YarnFunction("early_item")]
        public static string Item() => Bridge != null && Loop != null ? Loop.EarlyHeldItem(Bridge.Session.Day) : string.Empty;

        /// <summary><c>early_item_name()</c>：那一樣東西的名稱。</summary>
        [YarnFunction("early_item_name")]
        public static string ItemName() => EarlyLife.Item(Item())?.Name ?? string.Empty;

        /// <summary><c>early_item_when()</c>：那一樣東西是什麼時候買的（昨天、前天…）。</summary>
        [YarnFunction("early_item_when")]
        public static string ItemWhen() => Bridge != null && Loop != null ? Loop.EarlyItemWhen(Bridge.Session.Day) : "昨天";

        /// <summary><c>early_given()</c>：今天拿出來問她的那一樣東西（她收下、或說今天先不要之後，台詞照這個寫；沒有是空字串）。</summary>
        [YarnFunction("early_given")]
        public static string Given() => Loop != null ? Loop.EarlyOffered : string.Empty;

        /// <summary><c>&lt;&lt;early_told&gt;&gt;</c>：說完了那件事（不再提；熟悉度照日常每天的上限 +1）。</summary>
        [YarnCommand("early_told")]
        public static void Told()
        {
            if (Bridge == null || Loop == null) return;
            Loop.EarlyTold(Bridge);
        }

        /// <summary><c>&lt;&lt;early_give&gt;&gt;</c>：她答應了（offer_snack）之後把東西拿給她。這個事件裡她沒有答應時什麼都不做（R4）。</summary>
        [YarnCommand("early_give")]
        public static void Give()
        {
            if (Bridge == null || Loop == null) return;
            Loop.EarlyGive(Bridge);
        }

        /// <summary><c>&lt;&lt;early_keep&gt;&gt;</c>：她說今天先不要（可頌就是你自己吃掉了；其他的留著）。不加任何數值。</summary>
        [YarnCommand("early_keep")]
        public static void Keep()
        {
            if (Bridge == null || Loop == null) return;
            Loop.EarlyKeep(Bridge);
        }

        /// <summary><c>&lt;&lt;early_later&gt;&gt;</c>：今天先不拿出來（東西留著，今天不再提）。</summary>
        [YarnCommand("early_later")]
        public static void Later()
        {
            if (Loop != null) Loop.EarlyLater();
        }
    }
}
