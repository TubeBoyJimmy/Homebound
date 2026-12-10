using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 「她的事」這一層的規則和狀態（第八批，DESIGN「第八批」第三節）。升溫的來源從「同車、不踩雷」換成「了解她、用上你知道的事、一起留下回憶」：
    /// <list type="number">
    /// <item><b>她的事</b>：知道一件事熟悉度 +1／+2／+3（照深淺），深的事另外好感 +1；<b>用上</b>一件事才是好感的主要來源——
    /// 第一次照深淺 +2／+3／+4、第二次 +1、之後 0，同一天同一件事只算一次。玩家不知道的事用不上（不扣分）。</item>
    /// <item><b>話題</b>：每次相遇最多擺三個聊得起來的話題（固定的亂數：同一天同一個地方結果一樣）；能聊幾個有上限（月台、加班巧遇、車上 1，約會 2），
    /// 一天最多從話題知道兩件新的事；她累或壓力大時深的話題聊不起來。另外一定有「只是隨便聊聊」（最近五天聊過的不再出現，熟悉度一天 +1）。</item>
    /// <item><b>錢</b>：上班日一天結束時照下班的時段入帳；支出要先夠才付得出去；每天的收支留紀錄。</item>
    /// <item><b>約會的評分</b>：新鮮感、去處和做的事合不合她（不管玩家知不知道都照算）、這次用上了幾件知道的事、禮物、心情、短時間內又來 →
    /// 普通、開心、難忘 → 好感；第一次去和難忘的約會留下回憶；做過的事揭曉淺的、中的事（深的事只能聊出來）。猜錯不扣分。</item>
    /// <item><b>禮物</b>：合不合照資料；關係不到就客氣地婉拒（不扣分）；三天之內第二份不加好感；她說過想要的而且你知道 → 一筆回憶。
    /// 禮物帶來的好感都記在「禮物」底下：她回答任何同意請求都不看這一部分（<see cref="ConsentDecision"/>）。錢完全不碰她的數值。</item>
    /// <item><b>回憶</b>：相簿；她提起以前的事（最近三天提過的不再提、一次相遇最多一則）。</item>
    /// <item><b>里程碑的條件</b>（<see cref="MissingFor"/>）：只決定能不能開口（R4），不是她回答的理由。資料裡沒有「她的事」時一律不算（照第七批的規則走）。</item>
    /// </list>
    /// 同意的規則（R4–R11）完全沒有經過這裡：這裡只會透過 <see cref="RelationshipService.Apply"/> 加熟悉度和好感，不碰信任、戒心、階段。
    /// 例外只有兩個，都很小：星期六放她鴿子（信任 −2，<see cref="MissSaturday"/>）、日常的小事件（信任或熟悉度 +1、有每天的上限，<see cref="DailyBonus"/>）。
    /// </summary>
    public sealed class StoryState
    {
        public const string MissingFacts = "facts";
        public const string MissingMemories = "memories";
        public const string MissingAffection = "affection";
        public const string MissingTrust = "trust";

        /// <summary>收支、相簿最多留幾筆（舊的先丟），存檔才不會一直變大。</summary>
        public const int MaxLedger = 400;
        public const int MaxDates = 300;

        readonly RelationshipService _relationships;
        readonly int _seed;
        readonly Dictionary<string, KnownFactRecord> _known = new Dictionary<string, KnownFactRecord>();
        readonly List<KnownFactRecord> _knownOrder = new List<KnownFactRecord>();
        readonly List<TopicChatRecord> _topics = new List<TopicChatRecord>();
        readonly List<TopicChatRecord> _smallTalk = new List<TopicChatRecord>();
        readonly List<TopicChatRecord> _callbacks = new List<TopicChatRecord>();
        readonly List<MemoryRecord> _memories = new List<MemoryRecord>();
        readonly List<MoneyRecord> _ledger = new List<MoneyRecord>();
        readonly List<DateRecord> _dates = new List<DateRecord>();
        readonly List<GiftRecord> _gifts = new List<GiftRecord>();
        readonly List<string> _inventory = new List<string>();
        int _smallTalkFamiliarityDay = -1;
        int _saturdayDay = -1;
        string _saturdayVenue = string.Empty;
        int _saturdayAgreedDay = -1;

        public StoryState(int seed, RelationshipService relationships, StoryCatalog catalog = null, StoryRules rules = null)
        {
            _seed = seed;
            _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
            Catalog = catalog ?? StoryCatalog.Empty;
            Rules = rules ?? new StoryRules();
            List<string> problems = Rules.Validate();
            if (problems.Count > 0) throw new ArgumentException("她的事的數字有誤：" + string.Join("；", problems));
            Money = Rules.startingMoney;
        }

        /// <summary>這一層的對象（女主角）。</summary>
        public string CharacterId { get; } = CharacterIds.Heroine;
        public StoryCatalog Catalog { get; private set; }
        public StoryRules Rules { get; }

        /// <summary>
        /// 這個對話節點存不存在（Runtime 用對話專案設定；沒有設定時一律當成存在）。節點不存在的話題、隨便聊聊、回憶不會被挑出來，
        /// 對話才不會跳到一個不存在的節點。
        /// </summary>
        public Func<string, bool> NodeExists { get; set; } = _ => true;

        /// <summary>換一套資料（Runtime 開機讀完資料之後；讀檔之後也可以換）。已經知道的事、回憶照樣留著。</summary>
        public void UseCatalog(StoryCatalog catalog)
        {
            Catalog = catalog ?? StoryCatalog.Empty;
        }

        RelationshipState Her => _relationships.Live(CharacterId);

        // =====================================================================
        // 她的事
        // =====================================================================

        public bool Knows(string factId) => factId != null && _known.ContainsKey(factId);
        public int KnownCount => _knownOrder.Count;
        public IReadOnlyList<KnownFactRecord> KnownFacts => _knownOrder;

        public int KnownDeepCount
        {
            get
            {
                int count = 0;
                foreach (KnownFactRecord r in _knownOrder)
                    if (Catalog.IsDeep(r.id)) count++;
                return count;
            }
        }

        /// <summary>某一類知道了幾件。</summary>
        public int KnownIn(FactCategory category)
        {
            int count = 0;
            foreach (KnownFactRecord r in _knownOrder)
                if (Catalog.Fact(r.id)?.Category == category) count++;
            return count;
        }

        /// <summary>這件事用上過幾次（不知道是 0）。</summary>
        public int UsesOf(string factId) => factId != null && _known.TryGetValue(factId, out KnownFactRecord r) ? r.uses : 0;

        /// <summary>
        /// 玩家知道了這件事（對話的 <c>&lt;&lt;learn&gt;&gt;</c>、約會揭曉）。重複呼叫沒關係。熟悉度照深淺加，深的事另外好感 +1。
        /// 關係還不到那件事的 minStage 時不算；深的事不能從約會知道（只能聊出來、或在事件裡聽到）。
        /// </summary>
        public LearnResult Learn(string factId, int day, LearnWays via)
        {
            FactInfo fact = Catalog.Fact(factId);
            if (fact == null) return new LearnResult(LearnOutcome.Unknown);
            if (_known.ContainsKey(factId)) return new LearnResult(LearnOutcome.AlreadyKnown);
            if (Her.stage < fact.MinStage) return new LearnResult(LearnOutcome.TooEarly);
            if (via == LearnWays.Date && fact.IsDeep) return new LearnResult(LearnOutcome.NotThisWay);
            var record = new KnownFactRecord { id = factId, day = day, via = WayName(via) };
            _known.Add(factId, record);
            _knownOrder.Add(record);
            int familiarity = Rules.LearnFamiliarity(fact.Depth);
            int affection = fact.IsDeep ? Rules.learnAffectionDeep : 0;
            _relationships.Apply(CharacterId, new RelationshipDelta(familiarity, affection, 0), ChangeSource.Dialogue,
                $"知道了她的事：{(fact.Note.Length > 0 ? fact.Note : fact.Id)}");
            return new LearnResult(LearnOutcome.Learned, familiarity, affection);
        }

        /// <summary>
        /// 玩家用上了這件事（對話的 <c>&lt;&lt;use&gt;&gt;</c>、約會選對地方、送對禮物）。第一次照深淺加好感，第二次 +1，之後 0；
        /// 同一天同一件事只算一次。不知道的事不算（不扣分）。viaGift：經過禮物用上的（好感記在「禮物」底下，約會的評分也不重複算）。
        /// </summary>
        public UseResult Use(string factId, int day, bool viaGift = false)
        {
            FactInfo fact = Catalog.Fact(factId);
            if (fact == null) return new UseResult(UseOutcome.Unknown);
            if (!_known.TryGetValue(factId, out KnownFactRecord record)) return new UseResult(UseOutcome.NotKnown);
            if (record.lastUseDay == day) return new UseResult(UseOutcome.AlreadyToday);
            record.uses++;
            record.lastUseDay = day;
            int affection = Rules.UseAffection(fact.Depth, record.uses);
            if (affection > 0)
            {
                _relationships.Apply(CharacterId, new RelationshipDelta(affection: affection), viaGift ? ChangeSource.Gift : ChangeSource.Dialogue,
                    $"用上了她的事（第 {record.uses} 次）：{(fact.Note.Length > 0 ? fact.Note : fact.Id)}");
                if (!viaGift && CurrentDate != null && CurrentDate.Day == day && !CurrentDate.UsedList.Contains(factId))
                    CurrentDate.UsedList.Add(factId);
            }
            return new UseResult(UseOutcome.Counted, affection, record.uses);
        }

        /// <summary>這一天知道了幾件事（via 給了就只算那一種方式）。</summary>
        public int LearnedOn(int day, LearnWays via = LearnWays.None)
        {
            string name = via == LearnWays.None ? null : WayName(via);
            int count = 0;
            foreach (KnownFactRecord r in _knownOrder)
                if (r.day == day && (name == null || r.via == name)) count++;
            return count;
        }

        static string WayName(LearnWays via)
        {
            switch (via)
            {
                case LearnWays.Topic: return "topic";
                case LearnWays.Observe: return "observe";
                case LearnWays.Date: return "date";
                default: return "event";
            }
        }

        // =====================================================================
        // 話題、隨便聊聊、她提起以前的事
        // =====================================================================

        /// <summary>聊過這個話題了沒。</summary>
        public bool Chatted(string topicId)
        {
            foreach (TopicChatRecord r in _topics)
                if (r.id == topicId) return true;
            return false;
        }

        public int ChattedCount => _topics.Count;

        /// <summary>這一天選過幾個話題（一天的上限看這個）。</summary>
        public int TopicsOn(int day)
        {
            int count = 0;
            foreach (TopicChatRecord r in _topics)
                if (r.day == day) count++;
            return count;
        }

        /// <summary>開始一次相遇的「選話題」。place：platform、overtime、train、date；約會時 venueId 是去處的 id。</summary>
        public TopicEncounter OpenEncounter(string place, string venueId, int day)
        {
            return new TopicEncounter(place, place == StoryCatalog.Date ? venueId : string.Empty, day, Math.Max(0, Rules.TopicsPer(place)));
        }

        /// <summary>
        /// 這個話題現在聊不聊得起來（不看一次相遇和一天的上限）：在這個地方、關係到了、要先知道的事都知道、還沒聊過、
        /// 那件事還不知道、對話節點存在；她累或壓力大的日子，深的話題聊不起來。
        /// </summary>
        public bool CanChat(TopicInfo topic, string place, string venueId, RelationshipStage stage, Mood mood)
        {
            if (topic == null || !StoryCatalog.PlaceMatches(topic.Where, place, venueId)) return false;
            FactInfo fact = Catalog.Fact(topic.FactId);
            if (fact == null || Knows(fact.Id) || Chatted(topic.Id)) return false;
            if (stage < topic.MinStage || stage < fact.MinStage) return false;
            if (Rules.deepTopicsNeedCalmMood && fact.IsDeep && (mood == Mood.Tired || mood == Mood.Stressed)) return false;
            foreach (string required in topic.Requires)
                if (!Knows(required)) return false;
            return !string.IsNullOrEmpty(topic.Node) && NodeExists(topic.Node);
        }

        /// <summary>
        /// 這一輪擺出來的話題（最多三個）：還有可以聊的輪數、今天還沒到上限才有。同一天、同一個地方、同一輪，結果一樣（固定的亂數）。
        /// 準備過一次之後，到選了為止都是同一組。
        /// </summary>
        public IReadOnlyList<TopicInfo> RoundOffer(TopicEncounter encounter)
        {
            if (encounter == null) return Array.Empty<TopicInfo>();
            if (encounter.RoundPrepared) return encounter.Offer;
            encounter.RoundPrepared = true;
            encounter.Offer.Clear();
            if (encounter.RoundsDone >= encounter.Limit || TopicsOn(encounter.Day) >= Rules.dailyTopics) return encounter.Offer;
            RelationshipState her = Her;
            var candidates = new List<TopicInfo>();
            foreach (TopicInfo t in Catalog.Topics)
                if (CanChat(t, encounter.Place, encounter.VenueId, her.stage, her.mood)) candidates.Add(t);
            var rng = DeterministicRandom.For(_seed, encounter.Day, $"topics:{encounter.Place}:{encounter.VenueId}:{encounter.RoundsDone}");
            Shuffle(candidates, rng);
            for (int i = 0; i < candidates.Count && encounter.Offer.Count < Rules.topicChoices; i++) encounter.Offer.Add(candidates[i]);
            return encounter.Offer;
        }

        /// <summary>還能再聊一輪嗎（約會可以聊兩個）：還有輪數、今天還沒到上限、而且有聊得起來的話題。</summary>
        public bool HasAnotherRound(TopicEncounter encounter)
        {
            if (encounter == null || encounter.RoundsDone == 0 || encounter.RoundsDone >= encounter.Limit) return false;
            return RoundOffer(encounter).Count > 0;
        }

        /// <summary>
        /// 選了這一輪的第幾個：0 是「只是隨便聊聊」，1 以後是擺出來的話題。回傳要跳過去的對話節點（沒有可以聊的是空字串）。
        /// 選了話題就算聊過了（那件事由話題的節點裡的 &lt;&lt;learn&gt;&gt; 知道）。
        /// </summary>
        public string Pick(TopicEncounter encounter, int index)
        {
            if (encounter == null) return string.Empty;
            IReadOnlyList<TopicInfo> offer = RoundOffer(encounter);
            encounter.RoundsDone++;
            encounter.RoundPrepared = false;
            encounter.PickedTopic = string.Empty;
            if (index >= 1 && index <= offer.Count)
            {
                TopicInfo topic = offer[index - 1];
                _topics.Add(new TopicChatRecord { id = topic.Id, day = encounter.Day });
                encounter.PickedTopic = topic.Id;
                encounter.PickedNode = topic.Node;
                return topic.Node;
            }
            encounter.PickedNode = PickSmallTalk(encounter);
            return encounter.PickedNode;
        }

        /// <summary>
        /// 隨便聊聊：從這個地方、這個階段的裡面挑一段（最近 <see cref="StoryRules.smallTalkRepeatDays"/> 天聊過的不再出現；固定的亂數）。
        /// 熟悉度 +1，一天一次。沒有可以聊的時回傳空字串。
        /// </summary>
        public string PickSmallTalk(TopicEncounter encounter)
        {
            RelationshipState her = Her;
            var candidates = new List<SmallTalkInfo>();
            foreach (SmallTalkInfo s in Catalog.SmallTalk)
            {
                if (her.stage < s.MinStage || !StoryCatalog.PlaceMatches(s.Where, encounter.Place, encounter.VenueId)) continue;
                if (string.IsNullOrEmpty(s.Node) || !NodeExists(s.Node) || HeardRecently(s.Id, encounter.Day)) continue;
                candidates.Add(s);
            }
            if (candidates.Count == 0) return string.Empty;
            var rng = DeterministicRandom.For(_seed, encounter.Day, $"smalltalk:{encounter.Place}:{encounter.RoundsDone}");
            SmallTalkInfo chosen = candidates[rng.NextInt(0, candidates.Count)];
            _smallTalk.Add(new TopicChatRecord { id = chosen.Id, day = encounter.Day });
            if (_smallTalk.Count > 200) _smallTalk.RemoveRange(0, _smallTalk.Count - 200);
            if (_smallTalkFamiliarityDay != encounter.Day && Rules.smallTalkFamiliarity > 0)
            {
                _smallTalkFamiliarityDay = encounter.Day;
                _relationships.Apply(CharacterId, new RelationshipDelta(Rules.smallTalkFamiliarity), ChangeSource.Dialogue, "隨便聊聊");
            }
            return chosen.Node;
        }

        bool HeardRecently(string smallTalkId, int day)
        {
            foreach (TopicChatRecord r in _smallTalk)
                if (r.id == smallTalkId && day - r.day < Rules.smallTalkRepeatDays) return true;
            return false;
        }

        /// <summary>
        /// 她這次要不要提起以前的事（一次相遇最多一則；問兩次結果一樣）：今天以前留下、有對話節點、最近三天沒提過的回憶裡，照機率挑一則。
        /// 回傳對話節點；沒有是空字串。只是聊天，不加任何數值。
        /// </summary>
        public string Callback(TopicEncounter encounter)
        {
            if (encounter == null) return string.Empty;
            if (encounter.CallbackDecided) return encounter.CallbackNode;
            encounter.CallbackDecided = true;
            var candidates = new List<MemoryRecord>();
            foreach (MemoryRecord m in _memories)
            {
                if (m.day >= encounter.Day) continue;
                MemoryInfo info = Catalog.Memory(m.id);
                if (info == null || string.IsNullOrEmpty(info.CallbackNode) || !NodeExists(info.CallbackNode)) continue;
                if (MentionedRecently(m.id, encounter.Day)) continue;
                candidates.Add(m);
            }
            if (candidates.Count == 0) return string.Empty;
            var rng = DeterministicRandom.For(_seed, encounter.Day, $"callback:{encounter.Place}");
            if (!rng.Chance(Rules.callbackChance)) return string.Empty;
            MemoryRecord chosen = candidates[rng.NextInt(0, candidates.Count)];
            _callbacks.Add(new TopicChatRecord { id = chosen.id, day = encounter.Day });
            if (_callbacks.Count > 200) _callbacks.RemoveRange(0, _callbacks.Count - 200);
            encounter.CallbackMemory = chosen.id;
            encounter.CallbackNode = Catalog.Memory(chosen.id).CallbackNode;
            return encounter.CallbackNode;
        }

        bool MentionedRecently(string memoryId, int day)
        {
            foreach (TopicChatRecord r in _callbacks)
                if (r.id == memoryId && day - r.day < Rules.callbackRepeatDays) return true;
            return false;
        }

        static void Shuffle<T>(List<T> list, DeterministicRandom rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        // =====================================================================
        // 錢
        // =====================================================================

        public int Money { get; private set; }
        public IReadOnlyList<MoneyRecord> Ledger => _ledger;

        public bool CanAfford(int amount) => amount <= 0 || Money >= amount;

        /// <summary>入帳（收入、打工）。</summary>
        public void Earn(int day, int amount, string reason)
        {
            if (amount <= 0) return;
            Money += amount;
            AddLedger(day, amount, reason);
        }

        /// <summary>付錢：夠才付（回傳 true），不夠就不付、回傳 false。</summary>
        public bool TrySpend(int day, int amount, string reason)
        {
            if (amount <= 0) return true;
            if (Money < amount) return false;
            Money -= amount;
            AddLedger(day, -amount, reason);
            return true;
        }

        /// <summary>一個上班日結束：照下班的時段入帳。回傳入了多少。</summary>
        public int EarnWorkday(int day, DeparturePeriod period)
        {
            int income = Rules.IncomeFor(period);
            Earn(day, income, period == DeparturePeriod.OnTime ? "下班（準時）" : period == DeparturePeriod.Overtime ? "下班（加班）" : "下班（待到末班車）");
            return income;
        }

        /// <summary>星期六去咖啡廳打工（第三波接流程）：照出杯的品質算錢。回傳入了多少。</summary>
        public int EarnShift(int day, int cups, int greatCups)
        {
            int pay = Math.Max(0, cups) * Rules.shiftPayPerCup + Math.Max(0, Math.Min(cups, greatCups)) * Rules.shiftPayGreatBonus;
            Earn(day, pay, "咖啡廳打工");
            return pay;
        }

        public int IncomeOn(int day)
        {
            int sum = 0;
            foreach (MoneyRecord r in _ledger)
                if (r.day == day && r.amount > 0) sum += r.amount;
            return sum;
        }

        public int SpentOn(int day)
        {
            int sum = 0;
            foreach (MoneyRecord r in _ledger)
                if (r.day == day && r.amount < 0) sum -= r.amount;
            return sum;
        }

        void AddLedger(int day, int amount, string reason)
        {
            _ledger.Add(new MoneyRecord { day = day, amount = amount, reason = reason ?? string.Empty });
            if (_ledger.Count > MaxLedger) _ledger.RemoveRange(0, _ledger.Count - MaxLedger);
        }

        /// <summary>去這個地方約會要花多少（去處的錢；資料裡沒有就是 0）。</summary>
        public int VenueCost(string venueId) => Catalog.Venue(venueId)?.Cost ?? 0;

        // =====================================================================
        // 約會
        // =====================================================================

        /// <summary>正在進行的約會；沒有是 null。</summary>
        public DateSession CurrentDate { get; private set; }
        /// <summary>最近一次約會的評分（除錯面板、當天總結用）；還沒有是 null。</summary>
        public DateScore LastDate { get; private set; }
        public IReadOnlyList<DateRecord> Dates => _dates;

        /// <summary>這個去處有沒有約會過（不算正在進行的這一次）。</summary>
        public bool Visited(string venueId)
        {
            foreach (DateRecord r in _dates)
                if (r.venue == venueId) return true;
            return false;
        }

        /// <summary>去過幾個不同的去處。</summary>
        public int VenuesVisited
        {
            get
            {
                var seen = new HashSet<string>();
                foreach (DateRecord r in _dates) seen.Add(r.venue);
                return seen.Count;
            }
        }

        /// <summary>
        /// 到了約會的去處：開始一次約會，付去處的錢（不夠就不付：她請客，不扣分）。
        /// 選這個地方本身就是「用上」：玩家在出發前就知道、而且她喜歡這個地方的事，算用上一次（約會結束時才算，見 FinishDate）。
        /// 上一次的約會還沒結束時先把它結束（評分照算）。
        /// </summary>
        public DateSession BeginDate(string venueId, int day)
        {
            if (CurrentDate != null) FinishDate();
            var date = new DateSession(venueId, day, Her.mood);
            CurrentDate = date;
            int cost = VenueCost(venueId);
            VenueInfo venue = Catalog.Venue(venueId);
            if (cost > 0)
            {
                if (TrySpend(day, cost, $"約會：{venue?.Name ?? venueId}")) date.Spent += cost;
                else date.SheTreated = true;
            }
            // 選這個地方本身就是「用上」，但留到約會結束才算（FinishDate）：玩家在對話裡親口用上同一件事（「記得」的選項）時，
            // 加分要發生在他選的那一刻，不能先被這裡算掉（同一天同一件事只算一次）。
            if (venue != null)
                foreach (FitEntry fit in venue.Fit)
                    if (fit.Score > 0 && Knows(fit.FactId) && !date.PendingUseList.Contains(fit.FactId)) date.PendingUseList.Add(fit.FactId);
            date.MemoryCountAtStart = _memories.Count;
            return date;
        }

        /// <summary>
        /// 這次約會做了這件事（每個去處兩三個可以做的事）。付這件事的錢（不夠就不做，回傳 false）；同一次約會做過的不再算。
        /// 玩家知道、而且她喜歡這件事的事，算用上一次。沒有進行中的約會時回傳 false。
        /// </summary>
        public bool DoActivity(string activityId)
        {
            DateSession date = CurrentDate;
            if (date == null || string.IsNullOrEmpty(activityId)) return false;
            if (date.Did(activityId)) return true;
            ActivityInfo activity = Catalog.Venue(date.VenueId)?.Activity(activityId);
            int cost = activity?.Cost ?? 0;
            if (cost > 0)
            {
                if (!TrySpend(date.Day, cost, $"約會：{activity.Name}")) return false;
                date.Spent += cost;
            }
            date.ActivityList.Add(activityId);
            // 做這件事本身就是「用上」：和去處一樣，留到約會結束才算（這件事的對話裡「記得」的選項先算）
            if (activity != null)
                foreach (FitEntry fit in activity.Fit)
                    if (fit.Score > 0 && Knows(fit.FactId) && !date.PendingUseList.Contains(fit.FactId)) date.PendingUseList.Add(fit.FactId);
            return true;
        }

        /// <summary>
        /// 選對地方、做對的事：當下就知道、而且她喜歡的事，在這裡算用上；對話裡今天已經親口用上的不重複算（Use 自己會擋）。
        /// 約會結束時、把禮物交給她之前各做一次：禮物帶來的「用上」排在這些後面（和原本到了就算的順序一樣，
        /// 這樣同一件事不會被記成禮物的好感——她回答請求時不看禮物的那一部分）。
        /// </summary>
        void FlushPendingUses(DateSession date)
        {
            if (date == null || date.PendingUseList.Count == 0) return;
            var pending = new List<string>(date.PendingUseList);
            date.PendingUseList.Clear();
            foreach (string factId in pending) Use(factId, date.Day);
        }

        /// <summary>
        /// 約會結束：評分、加好感、留回憶、揭曉做過的事和這個去處合不合她（淺的、中的事；一次多知道一件去處的）。
        /// 沒有進行中的約會時回傳 null。每一項的分數都在回傳的 <see cref="DateScore.Parts"/>。
        /// </summary>
        public DateScore FinishDate()
        {
            DateSession date = CurrentDate;
            if (date == null) return null;
            FlushPendingUses(date);
            CurrentDate = null;
            VenueInfo venue = Catalog.Venue(date.VenueId);
            var score = new DateScore { VenueId = date.VenueId, Day = date.Day, Spent = date.Spent };
            score.Activities.AddRange(date.ActivityList);
            score.UsedFacts.AddRange(date.UsedList);

            // 新鮮感、短時間內又來
            int lastVisit = -1, recent = 0;
            foreach (DateRecord r in _dates)
            {
                if (r.venue != date.VenueId || r.day >= date.Day) continue;
                lastVisit = Math.Max(lastVisit, r.day);
                if (date.Day - r.day < Rules.repeatWindowDays) recent++;
            }
            bool firstVisit = lastVisit < 0;
            int novelty = firstVisit ? Rules.noveltyFirstVisit : date.Day - lastVisit >= Rules.noveltyLongAgoDays ? Rules.noveltyLongAgo : 0;
            score.Parts.Add(new ScorePart("新鮮感", novelty));
            // 這個去處、做的事合不合她（不管玩家知不知道都照算）
            score.Parts.Add(new ScorePart("去處合不合她", venue != null ? Clamp(FitSum(venue.Fit), Rules.venueFitMin, Rules.venueFitMax) : 0));
            score.Parts.Add(new ScorePart("今天的心情和去處", venue != null ? venue.MoodScore(date.Mood) : 0));
            int activityFit = 0;
            if (venue != null)
                foreach (string id in date.ActivityList)
                {
                    ActivityInfo a = venue.Activity(id);
                    if (a != null) activityFit += Clamp(FitSum(a.Fit), Rules.activityFitMin, Rules.activityFitMax);
                }
            score.Parts.Add(new ScorePart("做的事合不合她", activityFit));
            score.Parts.Add(new ScorePart("用上知道的事", Math.Min(Rules.usePointsMax, Rules.usePoints * date.UsedList.Count)));
            int giftPoints = date.HasGift ? Math.Max(0, Rules.GiftPoints(date.GiftFit)) : 0;
            score.Parts.Add(new ScorePart("禮物", giftPoints));
            score.Parts.Add(new ScorePart("她今天的心情", Rules.MoodPoints(date.Mood)));
            score.Parts.Add(new ScorePart("短時間內又來", -Rules.repeatPenalty * recent));
            foreach (ScorePart p in score.Parts) score.Total += p.Points;
            score.Tier = Rules.TierFor(score.Total);

            // 好感：禮物讓等級往上跳的那一部分記在「禮物」底下（她的回答不看那一部分）
            DateTier withoutGift = Rules.TierFor(score.Total - giftPoints);
            score.Affection = Rules.TierAffection(withoutGift);
            score.GiftLift = Math.Max(0, Rules.TierAffection(score.Tier) - score.Affection);
            if (score.Affection > 0)
                _relationships.Apply(CharacterId, new RelationshipDelta(affection: score.Affection), ChangeSource.Dialogue,
                    $"約會（{venue?.Name ?? date.VenueId}）：{DateScore.TierName(withoutGift)}");
            if (score.GiftLift > 0)
                _relationships.Apply(CharacterId, new RelationshipDelta(affection: score.GiftLift), ChangeSource.Gift,
                    $"約會（{venue?.Name ?? date.VenueId}）：禮物讓她更開心");

            // 回憶：每個去處的第一次、難忘的約會（每個去處一筆）
            if (firstVisit) AddMemory("first_" + date.VenueId, date.Day);
            if (score.Tier == DateTier.Unforgettable) AddMemory("unforgettable_" + date.VenueId, date.Day);
            // 這次約會期間留下的回憶都是「新的回憶」：對話裡先留下的（活動的節點自己 <<memory "first_…">>）、送對禮物的那一筆也算，
            // 約會的結果和當天的總結才說得到它們
            for (int i = Math.Min(date.MemoryCountAtStart, _memories.Count); i < _memories.Count; i++)
                if (!score.NewMemories.Contains(_memories[i].id)) score.NewMemories.Add(_memories[i].id);

            // 揭曉：做過的事各自的那一件、這個去處合不合她（還不知道的裡面，分數最明顯的一件）
            if (venue != null)
            {
                foreach (string id in date.ActivityList)
                {
                    ActivityInfo a = venue.Activity(id);
                    if (a != null && !string.IsNullOrEmpty(a.Reveals) && Learn(a.Reveals, date.Day, LearnWays.Date).IsNew)
                        score.Revealed.Add(a.Reveals);
                }
                FitEntry? strongest = null;
                foreach (FitEntry fit in venue.Fit)
                {
                    FactInfo fact = Catalog.Fact(fit.FactId);
                    if (fact == null || fact.IsDeep || Knows(fact.Id) || !fact.CanLearnBy(LearnWays.Date) || Her.stage < fact.MinStage) continue;
                    if (strongest == null || Math.Abs(fit.Score) > Math.Abs(strongest.Value.Score)) strongest = fit;
                }
                if (strongest != null && Learn(strongest.Value.FactId, date.Day, LearnWays.Date).IsNew) score.Revealed.Add(strongest.Value.FactId);
            }

            _dates.Add(new DateRecord
            {
                day = date.Day,
                venue = date.VenueId,
                activities = new List<string>(date.ActivityList),
                score = score.Total,
                tier = (int)score.Tier,
            });
            if (_dates.Count > MaxDates) _dates.RemoveRange(0, _dates.Count - MaxDates);
            LastDate = score;
            return score;
        }

        static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

        int FitSum(IReadOnlyList<FitEntry> fits)
        {
            int sum = 0;
            foreach (FitEntry f in fits)
                if (Catalog.Fact(f.FactId) != null) sum += f.Score;
            return sum;
        }

        // =====================================================================
        // 禮物
        // =====================================================================

        public IReadOnlyList<string> Inventory => _inventory;
        public IReadOnlyList<GiftRecord> Gifts => _gifts;

        /// <summary>手上拿著的禮物（買了還沒送的第一樣）；沒有是空字串。</summary>
        public string HeldGift => _inventory.Count > 0 ? _inventory[0] : string.Empty;

        /// <summary>這樣東西合不合她（−2 到 +3，照資料；不管玩家知不知道）。資料裡沒有是 0。</summary>
        public int GiftFit(string itemId)
        {
            ItemInfo item = Catalog.Item(itemId);
            if (item == null) return 0;
            return Math.Max(-2, Math.Min(3, FitSum(item.Fit)));
        }

        /// <summary>買一樣東西（錢夠才買得到）。</summary>
        public bool Buy(string itemId, int day)
        {
            ItemInfo item = Catalog.Item(itemId);
            if (item == null || !TrySpend(day, item.Price, $"買了{item.Name}")) return false;
            _inventory.Add(itemId);
            return true;
        }

        /// <summary>
        /// 把手上的這樣東西送給她。關係還不到這樣東西的 minStage：她客氣地婉拒（不扣分，東西留在你手上）。
        /// 收下：照合不合加好感（記在「禮物」底下）；三天之內的第二份不加好感；玩家知道、而且她喜歡的事算用上一次；
        /// 她說過想要的、而且你知道那件事 → 一筆回憶。正在約會的話，這份禮物也算進約會的評分。不碰信任、戒心。
        /// </summary>
        public GiftResult GiveGift(string itemId, int day)
        {
            var result = new GiftResult { ItemId = itemId ?? string.Empty };
            ItemInfo item = Catalog.Item(itemId);
            if (item == null || !_inventory.Contains(itemId))
            {
                result.Outcome = GiftOutcome.NotGiven;
                return result;
            }
            result.Fit = GiftFit(itemId);
            if (Her.stage < item.MinStage)
            {
                result.Outcome = GiftOutcome.Declined;
                _gifts.Add(new GiftRecord { day = day, item = itemId, accepted = false });
                return result;
            }
            FlushPendingUses(CurrentDate);
            _inventory.Remove(itemId);
            result.Outcome = GiftOutcome.Accepted;
            // 三天之內的第二份：從上一份「有加到好感」的禮物算起（冷卻中收下的那一份不會讓冷卻一直延長）
            int lastGift = -1;
            foreach (GiftRecord g in _gifts)
                if (g.accepted && g.affection > 0) lastGift = Math.Max(lastGift, g.day);
            result.CoolingDown = lastGift >= 0 && day - lastGift < Rules.giftCooldownDays;
            if (!result.CoolingDown)
            {
                result.Affection = Rules.GiftAffection(result.Fit);
                if (result.Affection > 0)
                    _relationships.Apply(CharacterId, new RelationshipDelta(affection: result.Affection), ChangeSource.Gift, $"收下了禮物：{item.Name}");
                foreach (FitEntry fit in item.Fit)
                    if (fit.Score > 0 && Knows(fit.FactId))
                    {
                        UseResult use = Use(fit.FactId, day, viaGift: true);
                        if (use.Outcome == UseOutcome.Counted) result.UsedFacts.Add(fit.FactId);
                    }
            }
            if (!string.IsNullOrEmpty(item.WishFact) && Knows(item.WishFact))
            {
                string id = "gift_" + item.Id;
                if (AddGeneratedMemory(id, MemoryKind.Gift, day, CurrentDate?.VenueId ?? string.Empty, $"送了她想要的{item.Name}",
                        $"她說過想要的{item.Name}。她收下的時候，愣了一下才笑出來。")) result.Memory = id;
            }
            _gifts.Add(new GiftRecord { day = day, item = itemId, accepted = true, affection = result.Affection });
            if (CurrentDate != null && CurrentDate.Day == day && !CurrentDate.HasGift)
            {
                CurrentDate.GiftItem = itemId;
                CurrentDate.GiftFit = result.Fit;
            }
            return result;
        }

        // =====================================================================
        // 回憶
        // =====================================================================

        public IReadOnlyList<MemoryRecord> Memories => _memories;
        public int MemoryCount => _memories.Count;

        /// <summary>里程碑的「回憶幾筆」算的筆數：照片算不算照 <see cref="StoryRules.photosCountForMilestones"/>（第八批 W4-H）。</summary>
        public int MilestoneMemoryCount => Rules.photosCountForMilestones ? _memories.Count : _memories.Count - CountMemories(MemoryKind.Photo);

        public bool HasMemory(string memoryId)
        {
            foreach (MemoryRecord m in _memories)
                if (m.id == memoryId) return true;
            return false;
        }

        public int CountMemories(MemoryKind kind)
        {
            string name = kind.ToString();
            int count = 0;
            foreach (MemoryRecord m in _memories)
                if (m.kind == name) count++;
            return count;
        }

        /// <summary>
        /// 留下這一筆回憶（對話的 <c>&lt;&lt;memory&gt;&gt;</c>、約會的第一次和難忘）。資料裡要有這一筆（標題、那一句話）；重複呼叫沒關係。
        /// 回傳有沒有新增。
        /// </summary>
        public bool AddMemory(string memoryId, int day)
        {
            MemoryInfo info = Catalog.Memory(memoryId);
            if (info == null || HasMemory(memoryId)) return false;
            _memories.Add(new MemoryRecord
            {
                id = memoryId,
                day = day,
                kind = info.Kind.ToString(),
                venue = info.Venue,
                title = info.Title,
                text = info.Text,
            });
            return true;
        }

        /// <summary>
        /// 程式自己產生的回憶（照片、送了她想要的東西）：標題和那一句話由程式給。id 重複時不加。
        /// 拍照的人用這個（kind 是 Photo，id 例如 photo_d12_1）。
        /// </summary>
        public bool AddGeneratedMemory(string memoryId, MemoryKind kind, int day, string venue, string title, string text)
        {
            if (string.IsNullOrEmpty(memoryId) || HasMemory(memoryId)) return false;
            _memories.Add(new MemoryRecord
            {
                id = memoryId,
                day = day,
                kind = kind.ToString(),
                venue = venue ?? string.Empty,
                title = title ?? string.Empty,
                text = text ?? string.Empty,
            });
            return true;
        }

        // =====================================================================
        // 日曆、星期六
        // =====================================================================

        public static bool IsSaturday(int day) => GameClock.WeekdayOf(day) == Weekday.Saturday;

        /// <summary>第幾週（從 1 算）。</summary>
        public static int WeekOf(int day) => day / 7 + 1;

        /// <summary>這一天日曆上的日子（生日、特展、上映）。</summary>
        public List<CalendarDayInfo> CalendarOn(int day)
        {
            var list = new List<CalendarDayInfo>();
            foreach (CalendarDayInfo d in Catalog.Days)
                if (d.DayIndex == day) list.Add(d);
            return list;
        }

        /// <summary>玩家知不知道有這回事（要先知道的那件事知道了；沒有要先知道的事＝大家都知道）。</summary>
        public bool KnowsAbout(CalendarDayInfo day) => day != null && (string.IsNullOrEmpty(day.RevealFact) || Knows(day.RevealFact));

        /// <summary>星期六的約（哪一天；沒有約是 -1）。</summary>
        public int SaturdayPlanDay => _saturdayDay;
        public string SaturdayPlanVenue => _saturdayVenue;

        /// <summary>這個星期六有沒有約好。</summary>
        public bool HasSaturdayPlan(int saturday) => _saturdayDay >= 0 && _saturdayDay == saturday;

        /// <summary>
        /// 約好星期六一起出門（要先在平日約好，她答應才成立）：只接受一個被接受的同意結果（R4），日子要是之後的星期六。
        /// 不合格時回傳 false，什麼都不改。
        /// </summary>
        public bool PlanSaturday(ConsentResolution accepted, int saturday, string venueId, int today)
        {
            if (accepted == null || !accepted.IsAccepted || accepted.CharacterId != CharacterId) return false;
            if (!IsSaturday(saturday) || saturday <= today || string.IsNullOrEmpty(venueId)) return false;
            _saturdayDay = saturday;
            _saturdayVenue = venueId;
            _saturdayAgreedDay = today;
            return true;
        }

        public void ClearSaturdayPlan()
        {
            _saturdayDay = -1;
            _saturdayVenue = string.Empty;
            _saturdayAgreedDay = -1;
        }

        /// <summary>約星期六的同意請求的 id（第八批第三波，Content/ConsentRequests/SaturdayDate.asset）。</summary>
        public const string SaturdayRequestId = "saturday_date";

        /// <summary>星期六的約是哪一天約好的（沒有約是 -1）。</summary>
        public int SaturdayPlanAgreedDay => _saturdayAgreedDay;

        /// <summary>這一天（平日）的「這個星期六」是第幾天；星期六、星期日回傳下一個星期六。</summary>
        public static int ComingSaturday(int day)
        {
            int weekday = (int)GameClock.WeekdayOf(day);
            int ahead = (int)Weekday.Saturday - weekday;
            return day + (ahead > 0 ? ahead : ahead + 7);
        }

        /// <summary>
        /// 星期六和她出門（第八批第三波）：這一天有約、去處在資料裡，才把約好的那件事變成今天的同行（<see cref="Company"/>：
        /// 綁那個去處、這一天；R11）。同行只代表她在場，到了那裡要做的事另外問。沒有約、日子不對、去處不在資料裡時回傳 null，什麼都不改。
        /// 約只能由被接受的同意建立（<see cref="PlanSaturday"/>），所以這裡沒有任何繞過同意的路。用掉之後約就清掉（一個約只出門一次）。
        /// </summary>
        public CompanionPlan BeginSaturdayOuting(Company company, int day)
        {
            if (company == null) throw new ArgumentNullException(nameof(company));
            if (!HasSaturdayPlan(day) || !IsSaturday(day) || Catalog.Venue(_saturdayVenue) == null) return null;
            CompanionPlan plan = company.GrantPlanned(CharacterId, SaturdayRequestId, _saturdayVenue, day);
            ClearSaturdayPlan();
            return plan;
        }

        /// <summary>
        /// 星期六約好了卻沒有去（放她鴿子；或那個星期六已經過了還留著的約）：約取消，信任減 <see cref="StoryRules.saturdayNoShowTrust"/>
        /// （不做懲罰的玩法：她晚上傳一則訊息就算了）。這一天沒有約時什麼都不做、回傳 false。
        /// </summary>
        public bool MissSaturday(int day)
        {
            if (!HasSaturdayPlan(day)) return false;
            ClearSaturdayPlan();
            if (Rules.saturdayNoShowTrust > 0)
                _relationships.Apply(CharacterId, new RelationshipDelta(trust: -Rules.saturdayNoShowTrust), ChangeSource.Event, "星期六約好了，你卻沒有去");
            return true;
        }

        /// <summary>
        /// 不用付錢就拿到的東西（第八批第三波：電玩場所夾娃娃機夾到的獎品，items.json 的 shop 是 arcade）。放進包包；
        /// 資料裡沒有這樣東西時回傳 false。要花的錢（投幣）在對話裡另外 <c>&lt;&lt;spend&gt;&gt;</c>。
        /// </summary>
        public bool ReceiveItem(string itemId)
        {
            if (Catalog.Item(itemId) == null) return false;
            _inventory.Add(itemId);
            return true;
        }

        // =====================================================================
        // 里程碑的條件（只決定能不能開口，R4）
        // =====================================================================

        /// <summary>這一層有沒有在作用（資料裡有「她的事」）。沒有的時候里程碑多出來的條件一律不算。</summary>
        public bool RequirementsActive => Catalog.HasStoryLayer;

        /// <summary>
        /// 這個請求現在還缺什麼才能開口（facts、memories、affection、trust；照這個順序找第一個缺的），都不缺、或這個請求沒有多出來的條件時是空字串。
        /// 只決定「能不能開口」和「她會不會提出」：她答不答應照舊只由同意閘門決定（R4、R9）。
        /// 每一項的數量不會超過資料裡有的（資料只寫了一部分時，條件跟著縮小，遊戲不會卡死；檢查器會另外警告）。
        /// </summary>
        public string MissingFor(string requestId)
        {
            if (!RequirementsActive) return string.Empty;
            MilestoneRequirement req = Rules.Requirement(requestId);
            if (req == null) return string.Empty;
            int deepInCatalog = 0;
            foreach (FactInfo f in Catalog.Facts)
                if (f.IsDeep) deepInCatalog++;
            if (KnownCount < Math.Min(req.facts, Catalog.Facts.Count) || KnownDeepCount < Math.Min(req.deepFacts, deepInCatalog)) return MissingFacts;
            int memoriesInCatalog = Catalog.Memories.Count;
            int unforgettableInCatalog = Catalog.CountMemories(MemoryKind.Unforgettable);
            if (MilestoneMemoryCount < Math.Min(req.memories, memoriesInCatalog)
                || CountMemories(MemoryKind.Unforgettable) < Math.Min(req.unforgettable, unforgettableInCatalog)) return MissingMemories;
            RelationshipState her = Her;
            if (her.affection < req.affection) return MissingAffection;
            if (her.trust < req.trust) return MissingTrust;
            return string.Empty;
        }

        /// <summary>
        /// 這個里程碑缺的是回憶、而且缺的只是「難忘的那幾天」（回憶的筆數已經夠了）。對話挑提示用：
        /// 和 <see cref="MissingFor"/> 一樣只是提示，不是她回答的理由（R4）。
        /// </summary>
        public bool MissingOnlyUnforgettable(string requestId)
        {
            if (MissingFor(requestId) != MissingMemories) return false;
            MilestoneRequirement req = Rules.Requirement(requestId);
            return req != null && MilestoneMemoryCount >= Math.Min(req.memories, Catalog.Memories.Count);
        }

        // =====================================================================
        // 日常（第八批 W4-A daily；規則在 DailyLife，數字在 StoryRules）
        // =====================================================================

        int _dailyBonusDay = -1;
        int _dailyBonusUsed;
        int _nightDay = -1;
        string _nightKind = string.Empty;
        int _replyDay = -1;
        string _replyKind = string.Empty;
        string _replyId = string.Empty;
        bool _replyHeard;

        /// <summary>她晚上的訊息：收到之後幾天內還能回（之後就算了）。</summary>
        public const int ReplyWindowDays = 3;
        /// <summary>你回了訊息之後，幾天內遇到她時她會接一句（之後就不提了）。</summary>
        public const int FollowupWindowDays = 3;

        /// <summary>
        /// 小事件的加分（叫醒睡著的她、安靜地陪她、誤點時聊幾句、共撐一把傘）：照每天的上限（<see cref="StoryRules.dailyBonusCap"/>，熟悉度＋信任合計）裁掉，
        /// 回傳實際加了多少。不碰好感、戒心、階段。日常是讓每天不一樣，不是用來刷數值的。
        /// </summary>
        public int DailyBonus(int day, int familiarity, int trust, string reason)
        {
            if (_dailyBonusDay != day)
            {
                _dailyBonusDay = day;
                _dailyBonusUsed = 0;
            }
            int room = Math.Max(0, Rules.dailyBonusCap - _dailyBonusUsed);
            int f = Math.Max(0, Math.Min(familiarity, room));
            room -= f;
            int t = Math.Max(0, Math.Min(trust, room));
            _dailyBonusUsed += f + t;
            if (f + t > 0)
                _relationships.Apply(CharacterId, new RelationshipDelta(f, 0, t), ChangeSource.Event, "日常：" + (reason ?? string.Empty));
            return f + t;
        }

        /// <summary>這一天小事件已經加了幾點（上限是 <see cref="StoryRules.dailyBonusCap"/>）。</summary>
        public int DailyBonusOn(int day) => _dailyBonusDay == day ? _dailyBonusUsed : 0;

        /// <summary>她最近一則可以回的晚上的訊息是哪一天（沒有是 -1）、哪一種（回覆的選項照這個）。</summary>
        public int NightMessageDay => _nightDay;
        public string NightMessageKind => _nightKind;

        /// <summary>她今晚傳了一則可以回的訊息（一天結束、存檔之前記下來；舊的那一則就不能回了）。</summary>
        public void RecordNightMessage(int day, string kind)
        {
            if (string.IsNullOrEmpty(kind)) return;
            _nightDay = day;
            _nightKind = kind;
        }

        /// <summary>現在能不能回她最近那一則晚上的訊息：有訊息、還沒回過、收到之後 <see cref="ReplyWindowDays"/> 天內。一則只能回一次（一天最多一次）。</summary>
        public bool CanReply(int today) =>
            _nightDay >= 0 && _nightKind.Length > 0 && _replyDay != _nightDay && today >= _nightDay && today - _nightDay <= ReplyWindowDays;

        /// <summary>回了她的訊息（replyId 是你回的那一種：對話裡選的）。不加任何數值。不能回時回傳 false、什麼都不改。</summary>
        public bool Reply(int today, string replyId)
        {
            if (!CanReply(today) || string.IsNullOrEmpty(replyId)) return false;
            _replyDay = _nightDay;
            _replyKind = _nightKind;
            _replyId = replyId;
            _replyHeard = false;
            return true;
        }

        /// <summary>你回的是哪一天的訊息（沒有是 -1）、那一則是哪一種、你回了哪一種。</summary>
        public int ReplyDay => _replyDay;
        public string ReplyKind => _replyKind;
        public string ReplyId => _replyId;

        /// <summary>隔天遇到她時，她要不要接一句你回的訊息：回過、她還沒接、是那則訊息之後的日子、<see cref="FollowupWindowDays"/> 天內。</summary>
        public bool FollowupPending(int today) =>
            _replyDay >= 0 && !_replyHeard && _replyId.Length > 0 && today > _replyDay && today - _replyDay <= FollowupWindowDays;

        /// <summary>她接過那一句了（不會再提）。</summary>
        public void MarkFollowupHeard()
        {
            if (_replyDay >= 0) _replyHeard = true;
        }

        // =====================================================================
        // 當天總結、存檔
        // =====================================================================

        public DayReport ReportFor(int day)
        {
            var report = new DayReport { Day = day, Income = IncomeOn(day), Spent = SpentOn(day), Balance = Money };
            foreach (KnownFactRecord r in _knownOrder)
                if (r.day == day)
                {
                    FactInfo f = Catalog.Fact(r.id);
                    report.NewFacts.Add(f != null && f.Note.Length > 0 ? f.Note : r.id);
                }
            foreach (MemoryRecord m in _memories)
                if (m.day == day) report.NewMemories.Add(m.title.Length > 0 ? m.title : m.id);
            foreach (DateRecord d in _dates)
                if (d.day == day) report.Dates.Add(d);
            return report;
        }

        public StorySaveData Capture()
        {
            var data = new StorySaveData
            {
                smallTalkFamiliarityDay = _smallTalkFamiliarityDay,
                money = Money,
                saturdayDay = _saturdayDay,
                saturdayVenue = _saturdayVenue,
                saturdayAgreedDay = _saturdayAgreedDay,
                nightDay = _nightDay,
                nightKind = _nightKind,
                replyDay = _replyDay,
                replyKind = _replyKind,
                replyId = _replyId,
                replyHeard = _replyHeard,
            };
            foreach (KnownFactRecord r in _knownOrder)
                data.facts.Add(new KnownFactRecord { id = r.id, day = r.day, via = r.via, uses = r.uses, lastUseDay = r.lastUseDay });
            CopyRecords(_topics, data.topics);
            CopyRecords(_smallTalk, data.smallTalk);
            CopyRecords(_callbacks, data.callbacks);
            foreach (MemoryRecord m in _memories)
                data.memories.Add(new MemoryRecord { id = m.id, day = m.day, kind = m.kind, venue = m.venue, title = m.title, text = m.text });
            foreach (MoneyRecord r in _ledger) data.ledger.Add(new MoneyRecord { day = r.day, amount = r.amount, reason = r.reason });
            foreach (DateRecord d in _dates)
                data.dates.Add(new DateRecord { day = d.day, venue = d.venue, activities = new List<string>(d.activities ?? new List<string>()), score = d.score, tier = d.tier });
            foreach (GiftRecord g in _gifts) data.gifts.Add(new GiftRecord { day = g.day, item = g.item, accepted = g.accepted, affection = g.affection });
            data.inventory.AddRange(_inventory);
            return data;
        }

        /// <summary>讀檔：以存檔內容取代目前的狀態（不加任何數值）。沒有這一段（舊存檔）時從預設值開始。</summary>
        public void Restore(StorySaveData data)
        {
            _known.Clear();
            _knownOrder.Clear();
            _topics.Clear();
            _smallTalk.Clear();
            _callbacks.Clear();
            _memories.Clear();
            _ledger.Clear();
            _dates.Clear();
            _gifts.Clear();
            _inventory.Clear();
            CurrentDate = null;
            LastDate = null;
            _dailyBonusDay = -1;
            _dailyBonusUsed = 0;
            if (data == null)
            {
                Money = Rules.startingMoney;
                _smallTalkFamiliarityDay = -1;
                ClearSaturdayPlan();
                _nightDay = -1;
                _nightKind = string.Empty;
                _replyDay = -1;
                _replyKind = string.Empty;
                _replyId = string.Empty;
                _replyHeard = false;
                return;
            }
            Money = Math.Max(0, data.money);
            _smallTalkFamiliarityDay = data.smallTalkFamiliarityDay;
            _saturdayDay = data.saturdayDay;
            _saturdayVenue = data.saturdayVenue ?? string.Empty;
            _saturdayAgreedDay = data.saturdayAgreedDay;
            _nightDay = data.nightDay;
            _nightKind = data.nightKind ?? string.Empty;
            _replyDay = data.replyDay;
            _replyKind = data.replyKind ?? string.Empty;
            _replyId = data.replyId ?? string.Empty;
            _replyHeard = data.replyHeard;
            if (data.facts != null)
                foreach (KnownFactRecord r in data.facts)
                {
                    if (r == null || string.IsNullOrEmpty(r.id) || _known.ContainsKey(r.id)) continue;
                    var copy = new KnownFactRecord { id = r.id, day = r.day, via = r.via ?? "event", uses = Math.Max(0, r.uses), lastUseDay = r.lastUseDay };
                    _known.Add(copy.id, copy);
                    _knownOrder.Add(copy);
                }
            CopyRecords(data.topics, _topics);
            CopyRecords(data.smallTalk, _smallTalk);
            CopyRecords(data.callbacks, _callbacks);
            if (data.memories != null)
                foreach (MemoryRecord m in data.memories)
                    if (m != null && !string.IsNullOrEmpty(m.id) && !HasMemory(m.id))
                        _memories.Add(new MemoryRecord { id = m.id, day = m.day, kind = m.kind ?? string.Empty, venue = m.venue ?? string.Empty, title = m.title ?? string.Empty, text = m.text ?? string.Empty });
            if (data.ledger != null)
                foreach (MoneyRecord r in data.ledger)
                    if (r != null) _ledger.Add(new MoneyRecord { day = r.day, amount = r.amount, reason = r.reason ?? string.Empty });
            if (data.dates != null)
                foreach (DateRecord d in data.dates)
                    if (d != null && !string.IsNullOrEmpty(d.venue))
                        _dates.Add(new DateRecord { day = d.day, venue = d.venue, activities = new List<string>(d.activities ?? new List<string>()), score = d.score, tier = d.tier });
            if (data.gifts != null)
                foreach (GiftRecord g in data.gifts)
                    if (g != null && !string.IsNullOrEmpty(g.item)) _gifts.Add(new GiftRecord { day = g.day, item = g.item, accepted = g.accepted, affection = g.affection });
            if (data.inventory != null)
                foreach (string item in data.inventory)
                    if (!string.IsNullOrEmpty(item)) _inventory.Add(item);
        }

        static void CopyRecords(List<TopicChatRecord> from, List<TopicChatRecord> to)
        {
            if (from == null) return;
            foreach (TopicChatRecord r in from)
                if (r != null && !string.IsNullOrEmpty(r.id)) to.Add(new TopicChatRecord { id = r.id, day = r.day });
        }
    }
}
