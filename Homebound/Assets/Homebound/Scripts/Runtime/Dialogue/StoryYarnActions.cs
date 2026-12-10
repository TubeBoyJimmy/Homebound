using UnityEngine;
using Yarn.Unity;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 「她的事」這一層的對話指令和函式（第八批；合約在 tools-common/STORY-DATA.md §10，加上話題的選單用的幾個）。
    /// 和 <see cref="HomeboundYarnActions"/> 一樣只負責「讓 Yarn 認得」：實際做的事在 <see cref="DialogueBridge"/>，規則在 Core 的 StoryState。
    /// 沒有進行中的對話時，函式回傳預設值，指令只提醒不出錯。
    /// <para>錢、禮物、知道幾件事、回憶都不會改變她對任何同意請求的回答（R4、R9）：它們只決定選項出不出現、她會說什麼台詞。</para>
    /// </summary>
    public static class StoryYarnActions
    {
        // ---- 指令（STORY-DATA.md §10）----

        /// <summary><c>&lt;&lt;learn "fact_id"&gt;&gt;</c>：玩家知道了這件事（重複呼叫沒關係）。</summary>
        [YarnCommand("learn")]
        public static void Learn(string factId) => Require("learn")?.Learn(factId);

        /// <summary><c>&lt;&lt;use "fact_id"&gt;&gt;</c>：玩家在這裡用上了這件事（加分由程式照規則算；同一天同一件事只算一次）。</summary>
        [YarnCommand("use")]
        public static void Use(string factId) => Require("use")?.Use(factId);

        /// <summary><c>&lt;&lt;memory "memory_id"&gt;&gt;</c>：留下這一筆回憶（重複呼叫沒關係）。</summary>
        [YarnCommand("memory")]
        public static void Memory(string memoryId) => Require("memory")?.Memory(memoryId);

        /// <summary><c>&lt;&lt;spend 600&gt;&gt;</c>：付錢（前面要用 can_afford(600) 擋住付不起的選項）。</summary>
        [YarnCommand("spend")]
        public static void Spend(int amount) => Require("spend")?.Spend(amount);

        // ---- 話題的選單（Dialogue/StoryMenus.yarn 的 TopicMenu、TopicRound 用）----

        /// <summary><c>&lt;&lt;topics_open&gt;&gt;</c>：開始這次相遇的「選話題」（地方照現在的事件算）。</summary>
        [YarnCommand("topics_open")]
        public static void TopicsOpen() => Require("topics_open")?.OpenTopics();

        /// <summary><c>&lt;&lt;topic_pick 1&gt;&gt;</c>：選了這一輪的第幾個話題（0 是「只是隨便聊聊」）。</summary>
        [YarnCommand("topic_pick")]
        public static void TopicPick(int index) => Require("topic_pick")?.PickTopic(index);

        // ---- 函式（STORY-DATA.md §10）----

        /// <summary><c>knows("fact_id")</c>：玩家知不知道這件事。</summary>
        [YarnFunction("knows")]
        public static bool Knows(string factId) => DialogueBridge.Current != null && DialogueBridge.Current.Knows(factId);

        /// <summary><c>known_count()</c>：玩家知道幾件事。</summary>
        [YarnFunction("known_count")]
        public static int KnownCount() => DialogueBridge.Current?.KnownCount ?? 0;

        /// <summary><c>can_afford(600)</c>：錢夠不夠。</summary>
        [YarnFunction("can_afford")]
        public static bool CanAfford(int amount) => DialogueBridge.Current != null && DialogueBridge.Current.CanAfford(amount);

        /// <summary><c>money()</c>：現在有多少錢（圓）。</summary>
        [YarnFunction("money")]
        public static int Money() => DialogueBridge.Current?.Money ?? 0;

        /// <summary><c>has_memory("memory_id")</c>：有沒有這筆回憶。</summary>
        [YarnFunction("has_memory")]
        public static bool HasMemory(string memoryId) => DialogueBridge.Current != null && DialogueBridge.Current.HasMemory(memoryId);

        /// <summary><c>memory_count()</c>：回憶一共幾筆。</summary>
        [YarnFunction("memory_count")]
        public static int MemoryCount() => DialogueBridge.Current?.MemoryCount ?? 0;

        /// <summary><c>first_visit()</c>：這是不是第一次來這個去處（不算現在這一次）。</summary>
        [YarnFunction("first_visit")]
        public static bool FirstVisit() => DialogueBridge.Current != null && DialogueBridge.Current.FirstVisit;

        /// <summary><c>did("activity_id")</c>：這次約會做過這件事了沒。</summary>
        [YarnFunction("did")]
        public static bool Did(string activityId) => DialogueBridge.Current != null && DialogueBridge.Current.Did(activityId);

        /// <summary><c>is_saturday()</c>：今天是不是星期六。</summary>
        [YarnFunction("is_saturday")]
        public static bool IsSaturday() => DialogueBridge.Current != null && DialogueBridge.Current.IsSaturday;

        /// <summary><c>gift_held()</c>：玩家手上拿著的禮物的 id（沒有是空字串）。</summary>
        [YarnFunction("gift_held")]
        public static string GiftHeld() => DialogueBridge.Current?.GiftHeld ?? string.Empty;

        /// <summary><c>gift_fit("item_id")</c>：這樣禮物合不合她（−2 到 +3）。</summary>
        [YarnFunction("gift_fit")]
        public static int GiftFit(string itemId) => DialogueBridge.Current?.GiftFit(itemId) ?? 0;

        /// <summary>
        /// <c>confess_missing()</c>：告白還缺什麼才能開口（facts、memories、affection、trust；都不缺是空字串）。
        /// 拿來挑道別時你心裡的那一句話。不是她拒絕你的理由（R4）。
        /// </summary>
        [YarnFunction("confess_missing")]
        public static string ConfessMissing() => DialogueBridge.Current?.ConfessMissing ?? string.Empty;

        /// <summary>
        /// <c>missing("request_id")</c>：這個請求還缺什麼才能開口（facts、memories、affection、trust；都不缺、或沒有條件是空字串）。
        /// 拿來挑你心裡的那一句提示（例如朋友的時候還不能約她出去）。不是她拒絕你的理由（R4）。
        /// </summary>
        [YarnFunction("missing")]
        public static string Missing(string requestId) => DialogueBridge.Current?.MissingFor(requestId) ?? string.Empty;

        /// <summary>
        /// <c>confess_needs_unforgettable()</c>：告白缺的是不是只剩「難忘的那幾天」（回憶的筆數已經夠了）。
        /// confess_missing() 是 memories 的時候，用這個分兩種提示。
        /// </summary>
        [YarnFunction("confess_needs_unforgettable")]
        public static bool ConfessNeedsUnforgettable() => DialogueBridge.Current != null && DialogueBridge.Current.ConfessNeedsUnforgettable;

        /// <summary><c>short_places()</c>：開著、但錢不夠去的地方和差多少（例如「水族館差 1200 圓」）；沒有是空字串。選去處的時候用。</summary>
        [YarnFunction("short_places")]
        public static string ShortPlaces() => DialogueBridge.Current?.ShortPlaces ?? string.Empty;

        // ---- 話題的選單用的函式 ----

        /// <summary><c>topic_count()</c>：這一輪擺出來幾個話題（0–3）。</summary>
        [YarnFunction("topic_count")]
        public static int TopicCount() => DialogueBridge.Current?.TopicCount ?? 0;

        /// <summary><c>topic_prompt(1)</c>：第幾個話題的那一句（1–3）；沒有那一個是空字串。</summary>
        [YarnFunction("topic_prompt")]
        public static string TopicPrompt(int index) => DialogueBridge.Current?.TopicPrompt(index) ?? string.Empty;

        /// <summary><c>picked_node()</c>：選了之後要跳去的節點（話題或隨便聊聊）；沒有可以聊的是空字串。</summary>
        [YarnFunction("picked_node")]
        public static string PickedNode() => DialogueBridge.Current?.PickedNode ?? string.Empty;

        /// <summary><c>topics_left()</c>：還能再聊一輪嗎（1 或 0；約會可以聊兩個）。</summary>
        [YarnFunction("topics_left")]
        public static int TopicsLeft() => DialogueBridge.Current?.TopicsLeft ?? 0;

        /// <summary><c>callback_node()</c>：她這次提起的以前的事的節點（一次相遇最多一則）；沒有是空字串。</summary>
        [YarnFunction("callback_node")]
        public static string CallbackNode() => DialogueBridge.Current?.CallbackNode ?? string.Empty;

        /// <summary><c>date_activity_node()</c>：這次約會坐下時做的那件事的節點（Act_去處_活動）；沒有是空字串。</summary>
        [YarnFunction("date_activity_node")]
        public static string DateActivityNode() => DialogueBridge.Current?.DateActivityNode ?? string.Empty;

        static DialogueBridge Require(string command)
        {
            DialogueBridge bridge = DialogueBridge.Current;
            if (bridge == null) Debug.LogWarning($"對話指令 {command} 只能在事件的對話裡使用（現在沒有進行中的事件）");
            return bridge;
        }
    }
}
