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
        /// 每個事件能用哪些名稱，寫在該事件腳本的說明裡。
        /// </summary>
        [YarnCommand("event")]
        public static void EventAction(string name) => Require("event")?.EventAction(name);

        /// <summary><c>&lt;&lt;face Happy&gt;&gt;</c>：換她的表情。</summary>
        [YarnCommand("face")]
        public static void Face(string expression) => Require("face")?.Face(expression);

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

        static DialogueBridge Require(string command)
        {
            DialogueBridge bridge = DialogueBridge.Current;
            if (bridge == null) Debug.LogWarning($"對話指令 {command} 只能在事件的對話裡使用（現在沒有進行中的事件）");
            return bridge;
        }
    }
}
