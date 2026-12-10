using System.Threading.Tasks;
using UnityEngine;
using Yarn.Unity;
using Homebound.Core;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Events;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 第八批第三波（flow）的對話指令和函式：選去處、約星期六、把準備的東西拿給她、夾娃娃機的獎品。
    /// 和 <see cref="HomeboundYarnActions"/>、<see cref="StoryYarnActions"/> 一樣只負責「讓 Yarn 認得」：實際做的事在通勤流程（<see cref="CommuteLoop"/>）
    /// 和 Core。沒有進行中的對話、或沒有在跑通勤流程時（例如沙盒、EditMode 的測試），函式回傳預設值，指令什麼都不做。
    /// <para>錢、禮物都不會改變她對任何同意請求的回答（R4、R9）：它們只決定選項出不出現、她說什麼台詞。</para>
    /// </summary>
    public static class FlowYarnActions
    {
        // ---- 指令 ----

        /// <summary><c>&lt;&lt;pick_venue&gt;&gt;</c>：她答應下班後一起去之後，選去哪裡（照去處表列出；咖啡廳在第一個）。</summary>
        [YarnCommand("pick_venue")]
        public static Task PickVenue()
        {
            DialogueBridge bridge = Require("pick_venue");
            CommuteLoop loop = CommuteLoop.Current;
            return bridge == null || loop == null ? Task.CompletedTask : loop.PickVenueAsync(bridge);
        }

        /// <summary><c>&lt;&lt;plan_saturday&gt;&gt;</c>：她答應了這個星期六之後，選去哪裡（星期六開的、錢夠的）。</summary>
        [YarnCommand("plan_saturday")]
        public static Task PlanSaturday()
        {
            DialogueBridge bridge = Require("plan_saturday");
            CommuteLoop loop = CommuteLoop.Current;
            return bridge == null || loop == null ? Task.CompletedTask : loop.PlanSaturdayAsync(bridge);
        }

        /// <summary><c>&lt;&lt;give_gift&gt;&gt;</c>：把準備的東西拿給她（有好幾樣時先選哪一樣）。她的反應用 gift_reaction() 選。</summary>
        [YarnCommand("give_gift")]
        public static Task GiveGift()
        {
            DialogueBridge bridge = Require("give_gift");
            CommuteLoop loop = CommuteLoop.Current;
            return bridge == null || loop == null ? Task.CompletedTask : loop.GiveGiftAsync(bridge);
        }

        /// <summary><c>&lt;&lt;obtain "shark_plush"&gt;&gt;</c>：夾娃娃機夾到的獎品放進包包（items.json 的 shop 是 arcade 的東西；不是獎品的不給）。</summary>
        [YarnCommand("obtain")]
        public static void Obtain(string itemId)
        {
            if (Require("obtain") == null) return;
            CommuteLoop loop = CommuteLoop.Current;
            if (loop == null || !loop.ObtainPrize(itemId)) Debug.LogWarning($"obtain：「{itemId}」不是夾娃娃機的獎品（或資料裡沒有），沒有放進包包");
        }

        // ---- 函式 ----

        /// <summary><c>saturday_planned()</c>：這個星期六（今天之後的第一個星期六）約好了沒。</summary>
        [YarnFunction("saturday_planned")]
        public static bool SaturdayPlanned()
        {
            DialogueBridge bridge = DialogueBridge.Current;
            return bridge != null && CommuteLoop.Current != null && CommuteLoop.Current.SaturdayPlannedFrom(bridge.Session.Day);
        }

        /// <summary><c>saturday_venue()</c>：約好的星期六去哪裡（去處 id；沒有約是空字串）。</summary>
        [YarnFunction("saturday_venue")]
        public static string SaturdayVenue() => DialogueBridge.Current?.Session.Story.SaturdayPlanVenue ?? string.Empty;

        /// <summary><c>venue_name("beach")</c>：去處給人看的名稱（例如「海邊」）。</summary>
        [YarnFunction("venue_name")]
        public static string VenueName(string venueId)
        {
            if (CommuteLoop.Current != null) return CommuteLoop.Current.VenueName(venueId);
            VenueInfo venue = DialogueBridge.Current?.Session.Story.Catalog.Venue(venueId);
            return venue != null ? venue.Name : venueId ?? string.Empty;
        }

        /// <summary><c>asked_today("go_out")</c>：今天已經問過她這件事了沒（不管她答應了沒；問過了就不再出現）。</summary>
        [YarnFunction("asked_today")]
        public static bool AskedToday(string requestId)
        {
            DialogueBridge bridge = DialogueBridge.Current;
            return bridge != null && CommuteLoop.Current != null && CommuteLoop.Current.AskedToday(requestId, bridge.Session.Day);
        }

        /// <summary><c>gift_count()</c>：包包裡有幾樣準備好的東西。</summary>
        [YarnFunction("gift_count")]
        public static int GiftCount() => DialogueBridge.Current?.Session.Story.Inventory.Count ?? 0;

        /// <summary><c>gift_given_today()</c>：今天已經把東西交給她了沒（她收下的那一份）。</summary>
        [YarnFunction("gift_given_today")]
        public static bool GiftGivenToday() => DialogueBridge.Current != null && FlowActivityEvent.GaveGiftToday(DialogueBridge.Current.Session);

        /// <summary><c>gift_reaction()</c>：剛才拿給她之後，她的反應的節點（沒有送是空字串）。</summary>
        [YarnFunction("gift_reaction")]
        public static string GiftReaction() => CommuteLoop.Current?.GiftReactionNode() ?? string.Empty;

        /// <summary><c>gift_name()</c>：剛才拿給她的東西的名稱。</summary>
        [YarnFunction("gift_name")]
        public static string GiftName() => CommuteLoop.Current?.LastGiftName() ?? string.Empty;

        /// <summary>
        /// <c>line_variant(3)</c>：同一種反應有好幾種寫法時挑哪一種（0 到 n−1）。照日子和送過幾次禮物決定（同一份存檔、同一天結果一樣），不是骰子。
        /// </summary>
        [YarnFunction("line_variant")]
        public static int LineVariant(int count)
        {
            DialogueBridge bridge = DialogueBridge.Current;
            if (bridge == null || count <= 1) return 0;
            int n = bridge.Session.Day * 7 + bridge.Session.Story.Gifts.Count * 3;
            return ((n % count) + count) % count;
        }

        static DialogueBridge Require(string command)
        {
            DialogueBridge bridge = DialogueBridge.Current;
            if (bridge == null) Debug.LogWarning($"對話指令 {command} 只能在事件的對話裡使用（現在沒有進行中的事件）");
            return bridge;
        }
    }
}
