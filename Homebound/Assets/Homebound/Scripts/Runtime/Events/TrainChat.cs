using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// 車上聊天（第八批）：她在車上、聊得來以上、今天還沒在車上聊過時，你走到她旁邊、準心對著她按 E，開始聊一個話題
    /// （對話的入口，不是碰她：R13 照舊——空手對著她按 E 本來沒有動作，這裡加的只是「開始一段對話」）。
    /// 台詞在 Dialogue/StoryMenus.yarn 的 TrainChat_Start：她抬頭、叫出話題的選單（一趟一個話題）、快到站時收尾。
    /// <list type="bullet">
    /// <item>事件的定義寫在程式裡（<see cref="Definition"/>，不在內容清單）：不會照機率自動發生，只有你開口才有；
    /// 一天一次靠發生紀錄（<see cref="WhyNotNow"/>）。要改成定義檔的話，加一個同 id 的 EventAsset 就好（id 不能改）。</item>
    /// <item>只在這一層有內容（車上聊得起來的話題或隨便聊聊）時出現：沒有資料的時候，對著她按 E 照舊沒有動作。</item>
    /// </list>
    /// 兩個檢查（DESIGN.md §1.6）：沒有接觸（只有對話）；車上的其他乘客只是背景，沒有任何「被看到」的判斷（R15）。
    /// </summary>
    public sealed class TrainChat : DialogueEvent
    {
        public const string EventId = "E19_train_chat";
        public const string Node = "TrainChat_Start";
        protected override string StartNode => Node;

        /// <summary>車上聊天的事件定義（程式裡的；在營運中的車廂、聊得來以上、她在場）。</summary>
        public static EventDefinition Definition => new EventDefinition
        {
            id = EventId,
            characterId = CharacterIds.Heroine,
            locationIds = { EventRunner.TrainCarLocationId },
            requiredPrivacy = PrivacyRequirement.PublicOnly,
            requiresCharacterPresent = true,
            minimumStage = RelationshipStage.Chatting,
        };

        /// <summary>現在能不能找她聊（不行時回傳原因）。</summary>
        public static string WhyNotNow(EventRunner runner)
        {
            GameState state = runner != null ? runner.State : null;
            if (state == null) return "遊戲狀態還沒建立";
            if (state.ActiveEvent != null) return "還有事件在進行";
            if (runner.Dialogue == null || !runner.Dialogue.HasProject || runner.Dialogue.IsRunning) return "對話進行中或沒有對話專案";
            if (LocationRoot.Current == null || LocationRoot.Current.Id != EventRunner.TrainCarLocationId) return "不在車上";
            if (CharacterActor.Find(CharacterIds.Heroine) == null) return "她不在這裡";
            // 第八批 W4-A（日常）：她睡著了（R8：睡著的人不能被問任何事，這一趟不能找她聊天）
            if (runner.IsAsleep != null && runner.IsAsleep(CharacterIds.Heroine)) return "她睡著了";
            if (state.Relationships.StageOf(CharacterIds.Heroine) < RelationshipStage.Chatting) return "還沒聊得來";
            if (!StoryHooks.HasTalkFor(state.Story.Catalog, StoryCatalog.Train)) return "沒有車上聊得起來的內容";
            int today = runner.Today;
            foreach (EventFireRecord r in state.Events.History)
                if (r.eventId == EventId && r.day == today) return "今天已經在車上聊過了";
            return null;
        }
    }
}
