using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>讓玩家從幾個選項中選一個（桌面是對話框裡的選項，VR 之後可以是點頭／搖頭）。</summary>
    public interface IDialogueChoices
    {
        /// <summary>顯示選項，等玩家選好後回傳索引；被取消時回傳 -1。</summary>
        Task<int> ChooseAsync(IReadOnlyList<string> labels, CancellationToken token);
    }

    /// <summary>
    /// 對話腳本能做的事（DESIGN.md §5 M4「對話腳本可以用的指令」），不依賴 Yarn：
    /// Yarn 的指令和函式（<see cref="HomeboundYarnActions"/>）只是轉呼叫這裡，所以換對話系統時只要換那一層。
    /// 規則本身在 Core 的 <see cref="EventSession"/> 和同意閘門。
    /// <list type="bullet">
    /// <item>她的邀請（<see cref="OfferAsync"/>）一定由玩家親自回答：這裡自己擺出「答應」「婉拒」兩個選項，
    /// 腳本沒辦法替玩家答應，也拿不掉「婉拒」（R5、R6）。</item>
    /// <item>沒有模型時（膠囊佔位）表情指令直接略過。</item>
    /// </list>
    /// </summary>
    public sealed class DialogueBridge
    {
        /// <summary>正在進行的對話（同一時間只有一段）；沒有對話時是 null。Yarn 的靜態指令透過它找到目前的事件。</summary>
        public static DialogueBridge Current { get; internal set; }

        readonly EventSession _session;
        readonly IDialogueChoices _choices;
        readonly CharacterActor _character;
        readonly Func<string, bool> _eventActions;
        readonly Func<DeparturePeriod> _period;

        /// <param name="eventActions">目前事件自己的動作（<c>&lt;&lt;event 名稱&gt;&gt;</c>）；認得這個名稱時回傳 true。</param>
        /// <param name="dialogueToken">這段對話被停掉時會取消；等玩家回答她的邀請時用它，對話停掉就不算回答（R5）。</param>
        /// <param name="period">現在的下班時段（腳本的 period()）；沒有給就當成準時下班。</param>
        public DialogueBridge(EventSession session, IDialogueChoices choices, CharacterActor character,
            Func<string, bool> eventActions = null, CancellationToken dialogueToken = default, Func<DeparturePeriod> period = null)
        {
            _period = period;
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _choices = choices ?? throw new ArgumentNullException(nameof(choices));
            _character = character;
            _eventActions = eventActions;
            DialogueToken = dialogueToken;
        }

        /// <summary>這段對話被停掉時會取消。</summary>
        public CancellationToken DialogueToken { get; }

        public EventSession Session => _session;

        /// <summary>最近一次詢問或邀請的結果（腳本用 consent() 讀）：accepted、not_now、not_yet、declined、closed、already_declined、not_offered。</summary>
        public string LastConsent { get; private set; } = string.Empty;

        public bool CanAsk(string requestId) => _session.CanAsk(requestId);

        public void Ask(string requestId)
        {
            LastConsent = Describe(_session.Ask(requestId).Outcome);
        }

        /// <summary>
        /// 她主動提出邀請：她不會提出時結果是 not_offered；會的話，擺出「答應」「婉拒」讓玩家選，再交給同意閘門。
        /// 對話被中途停止時，邀請就沒有回答，不算同意（R5）。
        /// </summary>
        public async Task OfferAsync(string requestId, string acceptText, string declineText, CancellationToken token)
        {
            ConsentOffer offer = _session.Offer(requestId);
            if (offer == null)
            {
                LastConsent = "not_offered";
                return;
            }
            var labels = new[]
            {
                string.IsNullOrWhiteSpace(acceptText) ? "好啊。" : acceptText,
                string.IsNullOrWhiteSpace(declineText) ? "今天先不要。" : declineText,
            };
            int chosen = await _choices.ChooseAsync(labels, token);
            if (chosen < 0)
            {
                LastConsent = string.Empty;
                return;
            }
            LastConsent = Describe(_session.Answer(offer, chosen == 0).Outcome);
        }

        public void RespectRefusal() => _session.RespectLastRefusal();

        public void Relate(int familiarity, int affection, int trust, string reason) =>
            _session.Relate(familiarity, affection, trust, reason);

        public void Flag(string name) => _session.SetFlag(name);

        /// <summary>請目前的事件做它自己的動作；事件不認得這個名稱時提醒（多半是腳本打錯字）。</summary>
        public void EventAction(string name)
        {
            if (_eventActions == null || !_eventActions(name))
                Debug.LogWarning($"事件 {_session.EventId} 不認得對話裡的動作「{name}」");
        }

        public bool HasFlag(string name) => _session.HasFlag(name);

        /// <summary>剛才她的拒絕，是不是同一天第二次被問同一件事（白目，R10 的改寫）。</summary>
        public bool AskedAgain => _session.LastRefusalWasRepeat;

        public string Mood => _session.Mood.ToString();

        /// <summary>下班時段：OnTime、Overtime、LastTrain。只給台詞用，不影響她的判斷（R9）。</summary>
        public string Period => (_period != null ? _period() : DeparturePeriod.OnTime).ToString();

        public int Stage => (int)_session.Stage;

        /// <summary>換她的表情（Neutral、Happy、Surprised、Sad、Angry、Relaxed）。沒有模型或名稱打錯時略過並提醒。</summary>
        public void Face(string expression)
        {
            if (!Enum.TryParse(expression, true, out FaceExpression face))
            {
                Debug.LogWarning($"對話腳本的表情名稱不認得：{expression}（可用：{string.Join("、", Enum.GetNames(typeof(FaceExpression)))}）");
                return;
            }
            if (_character == null || _character.Face == null) return;
            _character.Face.SetExpression(face);
        }

        public static string Describe(ConsentOutcome outcome)
        {
            switch (outcome)
            {
                case ConsentOutcome.Accepted: return "accepted";
                case ConsentOutcome.NotNow: return "not_now";
                case ConsentOutcome.NotYet: return "not_yet";
                case ConsentOutcome.Declined: return "declined";
                case ConsentOutcome.Closed: return "closed";
                case ConsentOutcome.AlreadyDeclined: return "already_declined";
                default: return outcome.ToString();
            }
        }
    }
}
