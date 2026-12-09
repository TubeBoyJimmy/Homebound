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

        // ---- 台詞讀場景的事實（M5 第六批：餐廳、電影院的約會；用名稱向 SceneFactProvider 查）----

        /// <summary>腳本的 my_dish()：餐廳的約會（E17）你點了什麼。</summary>
        public const string MyDishFact = "my_dish";
        /// <summary>腳本的 her_dish()：餐廳的約會（E17）她點了什麼。</summary>
        public const string HerDishFact = "her_dish";
        /// <summary>腳本的 screen_mood()：電影院的銀幕現在是什麼氣氛。</summary>
        public const string ScreenMoodFact = "screen_mood";

        readonly EventSession _session;
        readonly IDialogueChoices _choices;
        readonly CharacterActor _character;
        readonly Func<string, bool> _eventActions;
        readonly Func<DeparturePeriod> _period;
        readonly Func<string, DeparturePeriod, string> _destinationCheck;
        readonly Func<string> _heldDrink;
        readonly Func<string> _watching;
        readonly Func<string, string> _sceneFacts;
        /// <summary>事件的動作在處理時登記的「做完才繼續」的工作（<see cref="ContinueAfter"/>）。</summary>
        Task _continueAfter;

        /// <param name="eventActions">目前事件自己的動作（<c>&lt;&lt;event 名稱&gt;&gt;</c>）；認得這個名稱時回傳 true。</param>
        /// <param name="dialogueToken">這段對話被停掉時會取消；等玩家回答她的邀請時用它，對話停掉就不算回答（R5）。</param>
        /// <param name="period">現在的下班時段（腳本的 period()）；沒有給就當成準時下班。</param>
        /// <param name="destinationCheck">
        /// 約會的去處在執行時的檢查（地點 id、時段 → null 代表可以，不然是原因）：登記過的 Public 地點、在約會地點表裡、現在開著（R17）。
        /// 沒有給時一律不能換目的地。
        /// </param>
        /// <param name="heldDrink">腳本的 held_drink()：玩家手上拿著的飲料；沒有給就是空字串。</param>
        /// <param name="watching">腳本的 watching()：玩家看著的魚；沒有給就是空字串。</param>
        /// <param name="sceneFacts">
        /// 台詞讀場景的事實（名稱 → 值，例如 my_dish、her_dish、screen_mood；不認得的名稱回傳 null）。一個通用的提供者，
        /// 之後再加這種函式不用再多一個參數。沒有給時一律是空字串。
        /// </param>
        public DialogueBridge(EventSession session, IDialogueChoices choices, CharacterActor character,
            Func<string, bool> eventActions = null, CancellationToken dialogueToken = default, Func<DeparturePeriod> period = null,
            Func<string, DeparturePeriod, string> destinationCheck = null, Func<string> heldDrink = null, Func<string> watching = null,
            Func<string, string> sceneFacts = null)
        {
            _period = period;
            _destinationCheck = destinationCheck;
            _heldDrink = heldDrink;
            _watching = watching;
            _sceneFacts = sceneFacts;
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

        /// <summary>請目前的事件做它自己的動作；事件不認得這個名稱時提醒（多半是腳本打錯字）。不等動作做完（見 <see cref="EventActionAsync"/>）。</summary>
        public void EventAction(string name)
        {
            _ = EventActionAsync(name);
        }

        /// <summary>
        /// 腳本的 <c>&lt;&lt;event 名稱&gt;&gt;</c>：請目前的事件做它自己的動作，回傳「對話什麼時候可以往下」。
        /// 大部分的動作當下就做完（回傳已經完成的工作，和原本一樣）；要花時間的動作（例如電影院把銀幕換到下一段，要等淡入淡出做完）
        /// 在處理時呼叫 <see cref="ContinueAfter"/>，對話就等那個工作做完才繼續。對話被停掉時不再等（不會卡住）。
        /// 事件不認得這個名稱時提醒（多半是腳本打錯字）。
        /// </summary>
        public Task EventActionAsync(string name)
        {
            _continueAfter = null;
            bool known = _eventActions != null && _eventActions(name);
            Task work = _continueAfter;
            _continueAfter = null;
            if (!known)
            {
                Debug.LogWarning($"事件 {_session.EventId} 不認得對話裡的動作「{name}」");
                return Task.CompletedTask;
            }
            return work == null || work.IsCompleted ? Task.CompletedTask : WaitUnlessStopped(work, DialogueToken);
        }

        /// <summary>
        /// 給事件腳本用：在處理 <c>&lt;&lt;event 名稱&gt;&gt;</c> 的時候呼叫（<c>EventScript.OnDialogueAction</c> 裡），
        /// 這句指令要等 work 做完，台詞才往下。只對正在處理的那一句指令有效。
        /// </summary>
        public void ContinueAfter(Task work)
        {
            _continueAfter = work;
        }

        /// <summary>等 work 做完；對話被停掉（stop 取消）時馬上結束，不讓停止對話的人一直等。</summary>
        static async Task WaitUnlessStopped(Task work, CancellationToken stop)
        {
            if (!stop.CanBeCanceled)
            {
                await work;
                return;
            }
            var stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (stop.Register(() => stopped.TrySetResult(true)))
                await Task.WhenAny(work, stopped.Task);
        }

        public bool HasFlag(string name) => _session.HasFlag(name);

        /// <summary>剛才她的拒絕，是不是同一天第二次被問同一件事（白目，R10 的改寫）。</summary>
        public bool AskedAgain => _session.LastRefusalWasRepeat;

        public string Mood => _session.Mood.ToString();

        /// <summary>下班時段：OnTime、Overtime、LastTrain。只給台詞用，不影響她的判斷（R9）。</summary>
        public string Period => CurrentPeriod.ToString();

        DeparturePeriod CurrentPeriod => _period != null ? _period() : DeparturePeriod.OnTime;

        // ---- 約會的去處（M5 第五批）----

        /// <summary>
        /// 現在不能選這個地點的原因；可以選時是 null。兩層都要過：
        /// Core——這個事件裡她剛答應的同行計畫、那個請求自己列出的地點（<see cref="EventSession.CanChooseDestination"/>，R11）；
        /// 執行時——登記過的 Public 地點、在約會地點表裡、現在開著（R17）。
        /// </summary>
        public string WhyNotGo(string destinationId)
        {
            if (string.IsNullOrEmpty(destinationId)) return "沒有指定地點";
            if (!_session.CanChooseDestination(destinationId))
                return "不是她在這個事件裡答應的那個同行可以去的地點（只能在她答應的那個請求自己列出的地點之間選）";
            if (_destinationCheck == null) return "沒有地點的資料，確認不了是不是 Public 地點（R17）";
            return _destinationCheck(destinationId, CurrentPeriod);
        }

        /// <summary>現在能不能選這個地點（腳本的 can_go()）。</summary>
        public bool CanGo(string destinationId) => WhyNotGo(destinationId) == null;

        /// <summary>
        /// 把同行的目的地換成這個地點（腳本的 <c>&lt;&lt;go_to&gt;&gt;</c>）。兩層的檢查都過才換；不能換就不換，記一個警告。
        /// 換了之後還是同一個同行計畫（她答應的是同一件事），只有目的地不同。
        /// </summary>
        public void GoTo(string destinationId)
        {
            string why = WhyNotGo(destinationId);
            if (why == null && _session.ChooseDestination(destinationId)) return;
            Debug.LogWarning($"事件 {_session.EventId}：不能把同行的目的地換成「{destinationId}」（{why ?? "規則核心不接受"}），維持原本的目的地");
        }

        /// <summary>現在可以選的地點有幾個（主要目的地也算；腳本的 open_spots()）。只有 1 個時台詞不顯示選項。</summary>
        public int OpenSpots
        {
            get
            {
                int count = 0;
                foreach (string destination in _session.DestinationChoices)
                    if (CanGo(destination)) count++;
                return count;
            }
        }

        /// <summary>現在同行的目的地 id；沒有同行就是空字串（腳本的 going_to()）。</summary>
        public string GoingTo => _session.CompanionDestination ?? string.Empty;

        /// <summary>玩家手上拿著販賣機的哪一種飲料（腳本的 held_drink()）：coffee、green_tea、cocoa；沒有就是空字串。</summary>
        public string HeldDrink => Read(_heldDrink, "held_drink");

        /// <summary>玩家現在看著哪一種魚（腳本的 watching()）：sardines、ray、shark、turtle、jellyfish；沒有就是空字串。</summary>
        public string Watching => Read(_watching, "watching");

        /// <summary>
        /// 台詞讀場景的事實（腳本的 my_dish()、her_dish()、screen_mood()…）：用名稱向提供者查。資料由 DialogueHost 的
        /// SceneFactProvider 給（通勤流程接上），對話這一層不直接找場景物件。沒有接上、不認得的名稱是空字串；讀的時候出錯也當成空字串（記警告）。
        /// </summary>
        public string SceneFact(string name)
        {
            if (_sceneFacts == null || string.IsNullOrEmpty(name)) return string.Empty;
            return Read(() => _sceneFacts(name), name);
        }

        /// <summary>讀場景的函式出錯時不能讓對話卡住：記下來，當成「沒有」。</summary>
        static string Read(Func<string> provider, string name)
        {
            if (provider == null) return string.Empty;
            try
            {
                return provider() ?? string.Empty;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"對話函式 {name}() 讀場景時出錯，當成空字串：{e.Message}");
                return string.Empty;
            }
        }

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
