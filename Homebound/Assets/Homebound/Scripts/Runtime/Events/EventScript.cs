using System;
using System.Threading.Tasks;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Dialogue;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// 一個事件在場景裡要做的事（擺道具、等玩家做某件事、開始對話）。每個事件一個子類別，由 <see cref="EventRunner"/> 建立。
    /// 規則相關的事（同意、數值、旗標）一律經過 <see cref="Session"/>。
    /// </summary>
    public abstract class EventScript : MonoBehaviour
    {
        protected EventRunner Runner { get; private set; }
        public EventSession Session { get; private set; }
        public bool IsFinished { get; private set; }

        internal void Begin(EventRunner runner, EventSession session)
        {
            Runner = runner;
            Session = session;
            OnBegin();
        }

        protected abstract void OnBegin();

        /// <summary>事件結束時的收尾（例如收回道具）。</summary>
        protected virtual void OnFinish() { }

        /// <summary>
        /// 對話腳本裡的 <c>&lt;&lt;event 名稱&gt;&gt;</c>：這個事件自己的動作（例如讓座時「你站起來、她坐下」）。
        /// 認得這個名稱就做、回傳 true；不認得回傳 false（對話系統會提醒）。
        /// 需要她同意才能做的動作，要在這裡自己查 <c>Session.HasConsent(請求 id)</c>，不能只靠對話腳本的 if（R4、R11；
        /// 寫法見 E2GiveUpSeat.TakeSeatIfSheAgreed）。
        /// </summary>
        protected virtual bool OnDialogueAction(string name) => false;

        /// <summary>事件的對象角色（場景裡的她）；不在場時是 null。</summary>
        protected CharacterActor Character => CharacterActor.Find(Session.CharacterId);

        /// <summary>跑這個事件的一段對話，結束時完成（例外會記到 Console）。</summary>
        protected async Task RunDialogueAsync(string startNode)
        {
            _dialogueRunning = true;
            try
            {
                await Runner.Dialogue.RunAsync(Session, Character, startNode, OnDialogueAction);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                _dialogueRunning = false;
            }
        }

        bool _dialogueRunning;

        /// <summary>結束事件：收尾、清掉這個事件的同意紀錄（R11）、移除事件腳本。</summary>
        protected void Finish()
        {
            if (IsFinished) return;
            IsFinished = true;
            OnFinish();
            Session.End();
            Runner.OnScriptFinished(this);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            // 場景被卸載時（例如測試換場景）也要把事件結束掉
            if (IsFinished || Session == null) return;
            IsFinished = true;
            StopOwnDialogue();
            OnFinish();
            Session.End();
            if (Runner != null) Runner.OnScriptFinished(this);
        }

        /// <summary>
        /// 事件被提早移除時（測試收掉事件、換場景），它還在跑的對話也要停：不然對話框留在畫面上，
        /// 通勤的時間一直停住，之後的對話指令還會碰到已經結束的事件。
        /// </summary>
        async void StopOwnDialogue()
        {
            if (!_dialogueRunning || Runner == null) return;
            DialogueHost dialogue = Runner.Dialogue;
            if (dialogue == null || !dialogue.isActiveAndEnabled) return;
            try
            {
                await dialogue.StopAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"事件 {Session.InstanceId} 被移除時，停止它的對話出錯：{e.Message}");
            }
        }
    }
}
