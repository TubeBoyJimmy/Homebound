using Homebound.Core;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// 只有對話的事件（月台巧遇、E4、E8）：開始時跑一段對話，對話結束就結束事件。台詞寫在 .yarn，
    /// 規則相關的事（詢問、她的邀請、數值）都經過對話指令交給 Core 的 EventSession（DESIGN.md §5 M4 的指令表）。
    /// 沒有接觸、沒有道具；事件被提早移除時，對話會跟著停（<see cref="EventScript"/>）。
    /// </summary>
    public abstract class DialogueEvent : EventScript
    {
        protected abstract string StartNode { get; }

        protected override void OnBegin()
        {
            Run();
        }

        async void Run()
        {
            await RunDialogueAsync(StartNode);
            if (this != null) Finish();
        }

        /// <summary>開始前的場景條件：她要在這個地點（只有對話的事件，她不在就沒有對象）。</summary>
        public static string HeroineMustBePresent(EventRunner runner)
        {
            return CharacterActor.Find(CharacterIds.Heroine) == null ? "她不在這裡" : null;
        }
    }
}
