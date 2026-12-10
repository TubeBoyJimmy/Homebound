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
        readonly Func<string> _currentNode;
        readonly Func<(string place, string venue)> _topicPlace;
        readonly Func<string, bool> _nodeExists;
        /// <summary>這段對話裡的「選話題」（第八批）；叫出選單時才建立。</summary>
        TopicEncounter _encounter;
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
        /// <param name="currentNode">現在跑到哪個對話節點（對話的 learn 照這個判斷是怎麼知道的：話題的節點、活動的節點、其他）。</param>
        /// <param name="topicPlace">話題的選單在這個事件裡算哪裡、哪個去處（第八批）；沒有給就不擺話題。</param>
        /// <param name="nodeExists">對話專案裡有沒有這個節點（活動的節點用）；沒有給就當成都沒有。</param>
        public DialogueBridge(EventSession session, IDialogueChoices choices, CharacterActor character,
            Func<string, bool> eventActions = null, CancellationToken dialogueToken = default, Func<DeparturePeriod> period = null,
            Func<string, DeparturePeriod, string> destinationCheck = null, Func<string> heldDrink = null, Func<string> watching = null,
            Func<string, string> sceneFacts = null, Func<string> currentNode = null, Func<(string place, string venue)> topicPlace = null,
            Func<string, bool> nodeExists = null)
        {
            _currentNode = currentNode;
            _topicPlace = topicPlace;
            _nodeExists = nodeExists;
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
            string why = _destinationCheck(destinationId, CurrentPeriod);
            if (why != null) return why;
            // 第八批：錢不夠的去處不能選（主要的目的地不在這裡擋：她答應的就是那裡，到了付不出來時她請客）
            int cost = _session.Story.VenueCost(destinationId);
            if (destinationId != PrimaryDestination && !_session.Story.CanAfford(cost))
                return $"錢不夠：去{VenueName(destinationId)}要 {cost} 圓，還差 {cost - _session.Story.Money} 圓";
            return null;
        }

        /// <summary>這個事件裡她答應的同行計畫的主要目的地（DestinationChoices 的第一個）；沒有是空字串。</summary>
        string PrimaryDestination => _session.DestinationChoices.Count > 0 ? _session.DestinationChoices[0] : string.Empty;

        string VenueName(string venueId)
        {
            VenueInfo venue = _session.Story.Catalog.Venue(venueId);
            return venue != null && venue.Name.Length > 0 ? venue.Name : venueId;
        }

        /// <summary>
        /// 開著、但錢不夠去的地方和差多少（腳本的 short_places()，例如「水族館差 1200 圓」；沒有是空字串）。
        /// 選去處的時候在選項上面說一句，玩家才知道為什麼沒有那個選項。
        /// </summary>
        public string ShortPlaces
        {
            get
            {
                var list = new List<string>();
                foreach (string destination in _session.DestinationChoices)
                {
                    if (destination == PrimaryDestination || !_session.CanChooseDestination(destination) || _destinationCheck == null) continue;
                    if (_destinationCheck(destination, CurrentPeriod) != null) continue;
                    int cost = _session.Story.VenueCost(destination);
                    if (!_session.Story.CanAfford(cost)) list.Add($"{VenueName(destination)}差 {cost - _session.Story.Money} 圓");
                }
                return string.Join("、", list);
            }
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

        // ---- 她的事（第八批；規則在 Core 的 StoryState）----

        StoryState Story => _session.Story;
        int Day => _session.Day;

        /// <summary>現在的對話節點是怎麼讓玩家知道一件事的：話題的節點（Topic_…）、活動的節點（Act_…，深的事不會這樣知道）、其他（事件）。</summary>
        public LearnWays ChannelOfCurrentNode()
        {
            string node = _currentNode?.Invoke() ?? string.Empty;
            if (node.StartsWith(FixturePrefix, StringComparison.Ordinal)) node = node.Substring(FixturePrefix.Length);
            if (node.StartsWith("Topic_", StringComparison.Ordinal)) return LearnWays.Topic;
            if (node.StartsWith("Act_", StringComparison.Ordinal)) return LearnWays.Date;
            return LearnWays.Event;
        }

        /// <summary>測試用的假節點的開頭（Dialogue/Fixture_Story.yarn）：Fixture_Topic_… 也算話題的節點。</summary>
        public const string FixturePrefix = "Fixture_";

        /// <summary>
        /// 「她的事」這一層有沒有資料（facts.json 有內容）。沒有的時候（例如現有的 PlayMode 測試都用空的資料跑 E1–E18），
        /// 對話裡的 learn、use、memory 安靜地什麼都不做；有資料、但 id 打錯時照舊警告（2026-12-10 交辦的補充）。
        /// </summary>
        bool HasStoryLayer => Story.Catalog.HasStoryLayer;

        /// <summary>腳本的 &lt;&lt;learn "fact_id"&gt;&gt;：玩家知道了這件事（重複呼叫沒關係）。沒有「她的事」的資料時什麼都不做。</summary>
        public void Learn(string factId)
        {
            if (!HasStoryLayer) return;
            LearnResult result = Story.Learn(factId, Day, ChannelOfCurrentNode());
            if (result.Outcome == LearnOutcome.Unknown) Debug.LogWarning($"事件 {_session.EventId} 的 learn：資料裡沒有「{factId}」這件事");
        }

        /// <summary>腳本的 &lt;&lt;use "fact_id"&gt;&gt;：玩家在這裡用上了這件事（加分照規則算；同一天同一件事只算一次）。沒有資料時什麼都不做。</summary>
        public void Use(string factId)
        {
            if (!HasStoryLayer) return;
            UseResult result = Story.Use(factId, Day);
            if (result.Outcome == UseOutcome.Unknown) Debug.LogWarning($"事件 {_session.EventId} 的 use：資料裡沒有「{factId}」這件事");
        }

        /// <summary>腳本的 &lt;&lt;memory "memory_id"&gt;&gt;：留下這一筆回憶（重複呼叫沒關係）。沒有資料時什麼都不做。</summary>
        public void Memory(string memoryId)
        {
            if (!HasStoryLayer) return;
            if (!Story.AddMemory(memoryId, Day) && Story.Catalog.Memory(memoryId) == null)
                Debug.LogWarning($"事件 {_session.EventId} 的 memory：資料裡沒有「{memoryId}」這筆回憶");
        }

        /// <summary>腳本的 &lt;&lt;spend 600&gt;&gt;：付錢。付不起時不付（腳本前面要用 can_afford 擋住付不起的選項），記一個警告。</summary>
        public void Spend(int amount)
        {
            if (!Story.TrySpend(Day, amount, $"{_session.EventId}：對話裡的花費"))
                Debug.LogWarning($"事件 {_session.EventId} 的 spend {amount}：錢不夠（{Story.Money} 圓），沒有付");
        }

        public bool Knows(string factId) => Story.Knows(factId);
        public int KnownCount => Story.KnownCount;
        public bool CanAfford(int amount) => Story.CanAfford(amount);
        public int Money => Story.Money;
        public bool HasMemory(string memoryId) => Story.HasMemory(memoryId);
        public int MemoryCount => Story.MemoryCount;

        /// <summary>這個約會的去處（正在進行的約會；沒有的話照話題的選單算的去處）。</summary>
        string DateVenue => Story.CurrentDate != null ? Story.CurrentDate.VenueId : (_topicPlace?.Invoke().venue ?? string.Empty);

        /// <summary>腳本的 first_visit()：這是不是第一次來這個去處（不算現在這一次）。</summary>
        public bool FirstVisit => DateVenue.Length > 0 && !Story.Visited(DateVenue);

        /// <summary>腳本的 did("activity_id")：這次約會做過這件事了沒。</summary>
        public bool Did(string activityId) => Story.CurrentDate != null && Story.CurrentDate.Did(activityId);

        public bool IsSaturday => StoryState.IsSaturday(Day);
        public string GiftHeld => Story.HeldGift;
        public int GiftFit(string itemId) => Story.GiftFit(itemId);

        /// <summary>腳本的 confess_missing()：告白還缺什麼才能開口（facts、memories、affection、trust，或空字串）。不是她拒絕你的理由（R4）。</summary>
        public string ConfessMissing => _session.MissingFor("confess");

        /// <summary>腳本的 missing("request_id")：這個請求還缺什麼才能開口（facts、memories、affection、trust，或空字串）。只是提示（R4）。</summary>
        public string MissingFor(string requestId) => _session.MissingFor(requestId);

        /// <summary>腳本的 confess_needs_unforgettable()：告白缺的只是「難忘的那幾天」（回憶的筆數已經夠了）。</summary>
        public bool ConfessNeedsUnforgettable => Story.MissingOnlyUnforgettable("confess");

        // ---- 話題的選單（StoryMenus.yarn 的 TopicMenu、TopicRound）----

        /// <summary>
        /// 腳本的 &lt;&lt;topics_open&gt;&gt;：開始這次相遇的「選話題」（地方照事件算；同一段對話只開一次）。
        /// 約會（第八批第三波）：整次約會共用同一個「相遇」——坐下時的約會事件、每一個活動點之後的話題加起來，最多兩個話題
        /// （<see cref="StoryRules.topicsPerDate"/>）、她提起以前的事最多一則。
        /// </summary>
        public void OpenTopics()
        {
            if (_encounter != null) return;
            (string place, string venue) where = _topicPlace?.Invoke() ?? (string.Empty, string.Empty);
            if (string.IsNullOrEmpty(where.place)) return;
            _encounter = where.place == StoryCatalog.Date && Story.CurrentDate != null
                ? DateEncounter(Story, where.venue, Day)
                : Story.OpenEncounter(where.place, where.venue, Day);
        }

        /// <summary>每一次約會（<see cref="DateSession"/>）共用的話題「相遇」：約會結束、物件不用了就跟著回收。</summary>
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DateSession, TopicEncounter> DateEncounters =
            new System.Runtime.CompilerServices.ConditionalWeakTable<DateSession, TopicEncounter>();

        static TopicEncounter DateEncounter(StoryState story, string venue, int day)
        {
            DateSession date = story.CurrentDate;
            if (!DateEncounters.TryGetValue(date, out TopicEncounter encounter))
            {
                encounter = story.OpenEncounter(StoryCatalog.Date, string.IsNullOrEmpty(venue) ? date.VenueId : venue, day);
                DateEncounters.Add(date, encounter);
            }
            return encounter;
        }

        /// <summary>
        /// 這次約會還能再聊幾輪話題（整次約會合計；活動點之後要不要叫出話題的選單看這個）。沒有進行中的約會是 0。
        /// 一天的上限（<see cref="StoryRules.dailyTopics"/>）到了的時候，選單那一輪會變成「隨便聊聊」，這裡不管。
        /// </summary>
        public static int DateTopicRoundsLeft(StoryState story)
        {
            DateSession date = story?.CurrentDate;
            if (date == null) return 0;
            if (!DateEncounters.TryGetValue(date, out TopicEncounter encounter)) return Math.Max(0, story.Rules.TopicsPer(StoryCatalog.Date));
            return Math.Max(0, encounter.Limit - encounter.RoundsDone);
        }

        /// <summary>給 Yarn 指令用：玩家從幾個選項中選一個（和她的邀請同一個對話框；VR 的對話面板也是同一個）。</summary>
        public IDialogueChoices Choices => _choices;

        /// <summary>腳本的 topic_count()：這一輪擺出來幾個話題（0–3）。</summary>
        public int TopicCount => _encounter == null ? 0 : Story.RoundOffer(_encounter).Count;

        /// <summary>腳本的 topic_prompt(1..3)：第幾個話題的那一句（玩家選的話）；沒有那一個是空字串。</summary>
        public string TopicPrompt(int index)
        {
            if (_encounter == null) return string.Empty;
            IReadOnlyList<TopicInfo> offer = Story.RoundOffer(_encounter);
            return index >= 1 && index <= offer.Count ? offer[index - 1].Prompt : string.Empty;
        }

        /// <summary>腳本的 &lt;&lt;topic_pick 0..3&gt;&gt;：選了第幾個（0 是「只是隨便聊聊」）。要跳去的節點用 picked_node() 讀。</summary>
        public void PickTopic(int index)
        {
            if (_encounter == null) return;
            Story.Pick(_encounter, index);
        }

        /// <summary>腳本的 picked_node()：這一輪選了之後要跳去的節點（話題或隨便聊聊）；沒有可以聊的是空字串。</summary>
        public string PickedNode => _encounter != null ? _encounter.PickedNode : string.Empty;

        /// <summary>腳本的 topics_left()：還能再聊一輪嗎（約會可以聊兩個；1 或 0）。</summary>
        public int TopicsLeft => _encounter != null && Story.HasAnotherRound(_encounter) ? 1 : 0;

        /// <summary>腳本的 callback_node()：她這次提起的以前的事（回憶的節點；一次相遇最多一則）；沒有是空字串。</summary>
        public string CallbackNode => _encounter != null ? Story.Callback(_encounter) : string.Empty;

        /// <summary>
        /// 腳本的 last_topic_category()（第八批 W4-A）：這次相遇剛聊的話題是哪一類的事（Like、Dislike、Daily、Past、Wish、AboutYou）；
        /// 選了隨便聊聊、還沒聊、資料裡沒有那件事時是空字串。約會時看整次約會共用的那一個「相遇」（坐下時聊的、活動點之後聊的都算）。
        /// </summary>
        public string LastTopicCategory
        {
            get
            {
                TopicEncounter encounter = _encounter;
                if (encounter == null && Story.CurrentDate != null) DateEncounters.TryGetValue(Story.CurrentDate, out encounter);
                if (encounter == null || string.IsNullOrEmpty(encounter.PickedTopic)) return string.Empty;
                TopicInfo topic = Story.Catalog.Topic(encounter.PickedTopic);
                FactInfo fact = topic != null ? Story.Catalog.Fact(topic.FactId) : null;
                return fact != null ? fact.Category.ToString() : string.Empty;
            }
        }

        /// <summary>
        /// 腳本的 date_activity_node()：這次約會坐下時做的那件事的節點（Act_去處_活動）；資料或節點沒有時是空字串。
        /// 第八批第三波：先在活動點做了別的事（例如公園先散步、再坐到長椅），坐下時要跑的是坐下的那一件，
        /// 所以先找這個去處「坐下時做的那一件」（StoryHooks.MainActivity），沒有再照做過的順序。
        /// </summary>
        public string DateActivityNode
        {
            get
            {
                DateSession date = Story.CurrentDate;
                if (date == null) return string.Empty;
                VenueInfo venue = Story.Catalog.Venue(date.VenueId);
                if (venue == null) return string.Empty;
                string main = Homebound.Runtime.Events.StoryHooks.MainActivity(date.VenueId);
                if (main.Length > 0 && date.Did(main))
                {
                    ActivityInfo activity = venue.Activity(main);
                    if (activity != null && !string.IsNullOrEmpty(activity.Node) && _nodeExists != null && _nodeExists(activity.Node)) return activity.Node;
                }
                foreach (string id in date.Activities)
                {
                    ActivityInfo activity = venue.Activity(id);
                    if (activity != null && !string.IsNullOrEmpty(activity.Node) && _nodeExists != null && _nodeExists(activity.Node)) return activity.Node;
                }
                return string.Empty;
            }
        }

        /// <summary>換她的表情（Neutral、Happy、Surprised、Sad、Angry、Relaxed）。沒有模型或名稱打錯時略過並提醒。</summary>
        public void Face(string expression)
        {
            if (!Enum.TryParse(expression, true, out FaceExpression face))
            {
                Debug.LogWarning($"對話腳本的表情名稱不認得：{expression}（可用：{string.Join("、", Enum.GetNames(typeof(FaceExpression)))}）");
                return;
            }
            if (_character == null || _character.Face == null) return;
            // 「笑」先閉眼笑一下，再換成睜著眼的微笑停著（用她本人的模型看過：Happy 是完全閉眼的笑，整句話都閉著眼很怪）。
            // 只有對話的這一條路這樣做；拍照的姿勢、除錯的 F2 直接設表情，不受影響。
            _character.Face.SetDialogueExpression(face);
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
