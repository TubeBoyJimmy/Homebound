using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Yarn.Unity;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 對話腳本（Yarn）可以用的指令和函式。這一層只負責「讓 Yarn 認得」：
    /// Yarn 的程式產生器會掃描這些屬性，產生宣告檔（ProjectSettings/Packages/dev.yarnspinner/），
    /// 匯入腳本時就能檢查函式名稱和型別。實際做的事都在 <see cref="DialogueBridge"/>。
    /// 沒有進行中的對話時（例如在 Editor 裡預覽），函式回傳預設值，指令只提醒不出錯。
    /// </summary>
    public static class HomeboundYarnActions
    {
        // ---- 指令 ----

        /// <summary><c>&lt;&lt;ask "greet"&gt;&gt;</c>：玩家詢問她；結果用 consent() 讀。</summary>
        [YarnCommand("ask")]
        public static void Ask(string requestId) => Require("ask")?.Ask(requestId);

        /// <summary>
        /// <c>&lt;&lt;offer "hold_hands" "好啊" "今天先不要"&gt;&gt;</c>：她主動提出邀請，玩家從兩個選項中回答；結果用 consent() 讀。
        /// 「婉拒」一定會出現，腳本拿不掉（R6）。
        /// </summary>
        [YarnCommand("offer")]
        public static Task Offer(string requestId, string acceptText, string declineText)
        {
            DialogueBridge bridge = Require("offer");
            return bridge == null ? Task.CompletedTask : bridge.OfferAsync(requestId, acceptText, declineText, bridge.DialogueToken);
        }

        /// <summary><c>&lt;&lt;respect_refusal&gt;&gt;</c>：玩家好好接受了她剛才的拒絕（信任增加，R10）。</summary>
        [YarnCommand("respect_refusal")]
        public static void RespectRefusal() => Require("respect_refusal")?.RespectRefusal();

        /// <summary><c>&lt;&lt;relate 3 2 0 "原因"&gt;&gt;</c>：熟悉度、好感、信任的變化，原因會記下來。</summary>
        [YarnCommand("relate")]
        public static void Relate(int familiarity, int affection, int trust, string reason) =>
            Require("relate")?.Relate(familiarity, affection, trust, reason);

        /// <summary><c>&lt;&lt;flag "e1_badge_returned"&gt;&gt;</c>：設定一個旗標（會存檔）。</summary>
        [YarnCommand("flag")]
        public static void Flag(string name) => Require("flag")?.Flag(name);

        /// <summary>
        /// <c>&lt;&lt;event take_seat&gt;&gt;</c>：請目前的事件做它自己的動作（例如讓座時「你站起來、她坐下」）。
        /// 每個事件能用哪些名稱，寫在該事件腳本的說明裡。大部分的動作當下就做完；要花時間的動作（例如電影院換段，
        /// <c>&lt;&lt;event scene_bright&gt;&gt;</c>）做完了台詞才往下（見 <see cref="DialogueBridge.EventActionAsync"/>）。
        /// </summary>
        [YarnCommand("event")]
        public static Task EventAction(string name) => Require("event")?.EventActionAsync(name) ?? Task.CompletedTask;

        /// <summary><c>&lt;&lt;face Happy&gt;&gt;</c>：換她的表情。</summary>
        [YarnCommand("face")]
        public static void Face(string expression) => Require("face")?.Face(expression);

        /// <summary>
        /// <c>&lt;&lt;go_to "park"&gt;&gt;</c>：約會的去處（M5 第五批）。把今天同行的目的地換成這個地點：只能是這個事件裡她剛答應的那個請求自己列出的地點，
        /// 而且是登記過的 Public 地點、在約會地點表裡、現在開著。不能換就不換（記一個警告）。用 can_go() 當選項的條件。
        /// </summary>
        [YarnCommand("go_to")]
        public static void GoTo(string destinationId) => Require("go_to")?.GoTo(destinationId);

        // ---- 函式 ----

        /// <summary><c>can_ask("greet")</c>：玩家現在能不能提出這個請求（用在選項的條件）。</summary>
        [YarnFunction("can_ask")]
        public static bool CanAsk(string requestId) => DialogueBridge.Current != null && DialogueBridge.Current.CanAsk(requestId);

        /// <summary><c>consent()</c>：最近一次 ask 或 offer 的結果。</summary>
        [YarnFunction("consent")]
        public static string Consent() => DialogueBridge.Current?.LastConsent ?? string.Empty;

        /// <summary><c>mood()</c>：她今天的心情（Neutral、Happy、Tired、Stressed）。</summary>
        [YarnFunction("mood")]
        public static string Mood() => DialogueBridge.Current?.Mood ?? "Neutral";

        /// <summary>
        /// <c>period()</c>：現在的下班時段（OnTime 準時、Overtime 加班、LastTrain 末班車；通勤中照出發的班次）。
        /// 只給台詞用，例如末班車上不說「今天好早」；她答不答應不看這個（R9）。
        /// </summary>
        [YarnFunction("period")]
        public static string Period() => DialogueBridge.Current?.Period ?? "OnTime";

        /// <summary><c>stage()</c>：關係階段（0 認得臉 … 5 戀人）。</summary>
        [YarnFunction("stage")]
        public static int Stage() => DialogueBridge.Current?.Stage ?? 0;

        /// <summary>
        /// <c>asked_again()</c>：剛才她的拒絕，是不是同一天第二次被問同一件事（白目：信任已經下降，好好接受也不加分）。
        /// 用來讓她說「今天不是說過了嗎」。
        /// </summary>
        [YarnFunction("asked_again")]
        public static bool AskedAgain() => DialogueBridge.Current != null && DialogueBridge.Current.AskedAgain;

        /// <summary><c>has_flag("e1_badge_returned")</c>：有沒有這個旗標。</summary>
        [YarnFunction("has_flag")]
        public static bool HasFlag(string name) => DialogueBridge.Current != null && DialogueBridge.Current.HasFlag(name);

        /// <summary>
        /// <c>can_go("park")</c>：約會的去處，現在能不能選這個地點（go_to 的檢查都過，而且地點現在開著；水族館只有準時下班的班次之後開）。
        /// 用在選項的條件。
        /// </summary>
        [YarnFunction("can_go")]
        public static bool CanGo(string destinationId) => DialogueBridge.Current != null && DialogueBridge.Current.CanGo(destinationId);

        /// <summary><c>open_spots()</c>：現在可以選的約會地點有幾個（含主要目的地）。只有 1 個時台詞不顯示「去哪裡」的選項。</summary>
        [YarnFunction("open_spots")]
        public static int OpenSpots() => DialogueBridge.Current?.OpenSpots ?? 0;

        /// <summary><c>going_to()</c>：今天同行的目的地 id（例如 cafe、park、aquarium）；沒有同行就是空字串。</summary>
        [YarnFunction("going_to")]
        public static string GoingTo() => DialogueBridge.Current?.GoingTo ?? string.Empty;

        /// <summary><c>held_drink()</c>：你手上拿著販賣機的哪一種飲料（coffee、green_tea、cocoa；沒有就是空字串）。公園的約會（E15）用。</summary>
        [YarnFunction("held_drink")]
        public static string HeldDrink() => DialogueBridge.Current?.HeldDrink ?? string.Empty;

        /// <summary><c>watching()</c>：你現在看著哪一種魚（sardines、ray、shark、turtle、jellyfish；沒有就是空字串）。水族館的約會（E16）用。</summary>
        [YarnFunction("watching")]
        public static string Watching() => DialogueBridge.Current?.Watching ?? string.Empty;

        /// <summary>
        /// <c>my_dish()</c>：餐廳的約會（E17）你點了什麼（omurice 蛋包飯、hamburg 漢堡排、pasta 拿坡里義大利麵；還沒點、不是餐廳的約會是空字串）。
        /// </summary>
        [YarnFunction("my_dish")]
        public static string MyDish() => DialogueBridge.Current?.SceneFact(DialogueBridge.MyDishFact) ?? string.Empty;

        /// <summary><c>her_dish()</c>：餐廳的約會（E17）她點了什麼（同 my_dish() 的名稱；還沒點是空字串）。</summary>
        [YarnFunction("her_dish")]
        public static string HerDish() => DialogueBridge.Current?.SceneFact(DialogueBridge.HerDishFact) ?? string.Empty;

        /// <summary><c>screen_mood()</c>：電影院的銀幕現在是什麼氣氛（calm 平靜、bright 明亮、tense 緊張；不在電影院是空字串）。電影院的約會（E18）用。</summary>
        [YarnFunction("screen_mood")]
        public static string ScreenMood() => DialogueBridge.Current?.SceneFact(DialogueBridge.ScreenMoodFact) ?? string.Empty;

        static DialogueBridge Require(string command)
        {
            DialogueBridge bridge = DialogueBridge.Current;
            if (bridge == null) Debug.LogWarning($"對話指令 {command} 只能在事件的對話裡使用（現在沒有進行中的事件）");
            return bridge;
        }
    }
}
