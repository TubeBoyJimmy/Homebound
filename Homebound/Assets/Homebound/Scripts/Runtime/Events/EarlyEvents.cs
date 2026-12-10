using Homebound.Core;
using Homebound.Runtime.Dialogue;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// 一個人的回家路上的那一小段（第八批 early）：她今天不在你這一班，月台、車上、出站後的街上只有你的一小段（Dialogue/Early/Early.yarn 的 Early_段落 id），
    /// 或月台上「她今天不在這一班」那一句（Early_Home）；後面可以接「要不要直接回家」（Early_GoHomeAsk）。
    /// <list type="bullet">
    /// <item>事件的定義寫在程式裡（<see cref="EarlyLife.Definition"/>，不在內容清單）：不會照機率自己發生，由通勤流程在對的時候開始；
    /// 事件 id 一段一個（E41_early_段落 id），發生紀錄記著上一次是哪一天（兩個禮拜內不重複）。</item>
    /// <item>她不在場（requiresCharacterPresent 是 false）：這些段落裡<b>沒有任何對她的詢問</b>（沒有 ask、offer）、沒有接觸、不碰她的任何數值；
    /// 選項只花你的錢、記下你自己的事（<see cref="EarlyLife.Choose"/>）。其他人只是背景，沒有任何「被看到」的判斷。</item>
    /// </list>
    /// </summary>
    public sealed class EarlyAloneEvent : EventScript
    {
        /// <summary>這一次要跑的節點（開始事件之前由通勤流程設定；用一次就清掉）。節點不在對話專案裡時跳過。</summary>
        public static string PendingNode { get; set; } = string.Empty;
        /// <summary>這一次最後要不要問「直接回家」（月台、車上的那一段之後；街上不問）。</summary>
        public static bool PendingAskHome { get; set; }

        /// <summary>這一次跑的是哪個節點（測試看）。</summary>
        public string Node { get; private set; } = string.Empty;
        public bool AskedHome { get; private set; }

        protected override void OnBegin()
        {
            Node = PendingNode ?? string.Empty;
            AskedHome = PendingAskHome;
            PendingNode = string.Empty;
            PendingAskHome = false;
            Run();
        }

        async void Run()
        {
            DialogueHost dialogue = Runner.Dialogue;
            if (Node.Length > 0 && Has(dialogue, Node))
            {
                await RunDialogueAsync(Node);
                if (this == null || IsFinished) return;
            }
            if (AskedHome && Has(dialogue, EarlyLife.AskHomeNode))
            {
                await RunDialogueAsync(EarlyLife.AskHomeNode);
                if (this == null || IsFinished) return;
            }
            Finish();
        }

        static bool Has(DialogueHost dialogue, string node) =>
            dialogue != null && dialogue.Project != null && System.Array.IndexOf(dialogue.Project.NodeNames, node) >= 0;
    }
}
