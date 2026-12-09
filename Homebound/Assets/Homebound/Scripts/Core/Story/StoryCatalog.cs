using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>她的事的六類（STORY-DATA.md §3）。</summary>
    public enum FactCategory { Like, Dislike, Daily, Past, Wish, AboutYou }

    /// <summary>一件事可以怎麼知道（可以有好幾種）。</summary>
    [Flags]
    public enum LearnWays
    {
        None = 0,
        /// <summary>聊天時問到（話題）。</summary>
        Topic = 1,
        /// <summary>觀察到。</summary>
        Observe = 2,
        /// <summary>事件裡她自己說。</summary>
        Event = 4,
        /// <summary>帶她去做了才知道（約會的活動、去處合不合）。</summary>
        Date = 8,
    }

    /// <summary>回憶的種類。Photo、Gift 是程式自己產生的（不寫在 memories.json）。</summary>
    public enum MemoryKind { FirstVisit, Unforgettable, Event, Day, Photo, Gift }

    /// <summary>日曆上的日子的種類。</summary>
    public enum CalendarKind { Birthday, Exhibit, Premiere }

    /// <summary>一件她的事（讀進來、整理過的版本）。</summary>
    public sealed class FactInfo
    {
        public string Id;
        public FactCategory Category;
        /// <summary>1 淺、2 中、3 深。</summary>
        public int Depth;
        public RelationshipStage MinStage;
        public string Note;
        public IReadOnlyList<string> Tags;
        public LearnWays Learn;

        /// <summary>深的事（她心裡的事）：只能聊出來，或在事件裡聽到。</summary>
        public bool IsDeep => Depth >= 3;
        public bool CanLearnBy(LearnWays way) => (Learn & way) != 0;
    }

    public sealed class TopicInfo
    {
        public string Id;
        public string Prompt;
        public string FactId;
        public RelationshipStage MinStage;
        public IReadOnlyList<string> Where;
        public IReadOnlyList<string> Requires;
        public string Node;
    }

    public sealed class SmallTalkInfo
    {
        public string Id;
        public RelationshipStage MinStage;
        public IReadOnlyList<string> Where;
        public string Node;
    }

    /// <summary>「合不合她」的一條。</summary>
    public readonly struct FitEntry
    {
        public readonly string FactId;
        public readonly int Score;

        public FitEntry(string factId, int score)
        {
            FactId = factId;
            Score = score;
        }
    }

    public sealed class ActivityInfo
    {
        public string Id;
        public string VenueId;
        public string Name;
        public int Cost;
        public IReadOnlyList<FitEntry> Fit;
        public string Reveals;
        public string Node;
    }

    public sealed class VenueInfo
    {
        public string Id;
        public string Name;
        public int Cost;
        public bool AfterWork;
        public bool Saturday;
        public IReadOnlyList<FitEntry> Fit;
        /// <summary>心情 → 加減分（沒有寫的心情是 0）。</summary>
        public IReadOnlyDictionary<Mood, int> MoodFit;
        public IReadOnlyList<ActivityInfo> Activities;

        public ActivityInfo Activity(string activityId)
        {
            foreach (ActivityInfo a in Activities)
                if (a.Id == activityId) return a;
            return null;
        }

        public int MoodScore(Mood mood) => MoodFit.TryGetValue(mood, out int score) ? score : 0;
    }

    public sealed class ItemInfo
    {
        public string Id;
        public string Name;
        public int Price;
        public string Shop;
        public IReadOnlyList<string> Tags;
        public IReadOnlyList<FitEntry> Fit;
        public RelationshipStage MinStage;
        public string WishFact;
    }

    public sealed class MemoryInfo
    {
        public string Id;
        public MemoryKind Kind;
        public string Venue;
        public string Title;
        public string Text;
        public string CallbackNode;
    }

    public sealed class CalendarDayInfo
    {
        public string Id;
        public CalendarKind Kind;
        /// <summary>第幾週（1–12）。</summary>
        public int Week;
        /// <summary>1 星期一 … 6 星期六。</summary>
        public int Weekday;
        public string Venue;
        public string RevealFact;
        public string Memory;
        public string Node;

        /// <summary>這一天是遊戲的第幾天（從 0 算，第 0 天是第 1 週的星期一）。</summary>
        public int DayIndex => (Week - 1) * 7 + (Weekday - 1);
    }

    /// <summary>
    /// 「她的事」整套資料（讀進來、整理過的版本，唯讀）：事、話題、隨便聊聊、去處和活動、禮物、回憶、日曆。
    /// 只收 id 有寫、不重複、列舉認得的項目；其他的問題（互相引用找不到、分數超出範圍…）由 <see cref="StoryValidator"/> 列出來，
    /// 用的時候照樣小心（找不到的引用當成沒有）。資料缺的時候是空的（<see cref="Empty"/>）：遊戲照樣開，只是沒有這一層的內容。
    /// </summary>
    public sealed class StoryCatalog
    {
        /// <summary>去處的 id（STORY-DATA.md §2）：現有的五個在前面。</summary>
        public static readonly IReadOnlyList<string> KnownVenueIds = new[]
        {
            "cafe", "park", "aquarium", "restaurant", "cinema",
            "department_store", "arcade", "beach", "hill_trail", "amusement_park",
        };

        /// <summary>每個去處的活動 id（STORY-DATA.md §9：地點的幫手照這張表放活動點）。</summary>
        public static readonly IReadOnlyDictionary<string, string[]> KnownActivityIds = new Dictionary<string, string[]>
        {
            { "cafe", new[] { "order_for_her", "barista_for_her" } },
            { "park", new[] { "stroll", "bench" } },
            { "aquarium", new[] { "big_tank", "jelly_hall" } },
            { "restaurant", new[] { "choose_dishes" } },
            { "cinema", new[] { "pick_film" } },
            { "department_store", new[] { "gift_corner", "book_corner", "sweets_counter" } },
            { "arcade", new[] { "crane_game", "rhythm_game", "photo_booth" } },
            { "beach", new[] { "boardwalk", "sunset", "shells" } },
            { "hill_trail", new[] { "trail", "lookout", "pavilion" } },
            { "amusement_park", new[] { "ferris_wheel", "shooting_stall", "crepe_stand" } },
        };

        /// <summary>話題、隨便聊聊可以出現的地方（另外還有 date:&lt;去處 id&gt;）。</summary>
        public const string Platform = "platform";
        public const string Overtime = "overtime";
        public const string Train = "train";
        public const string Date = "date";
        public const string DatePrefix = "date:";

        public static StoryCatalog Empty { get; } = new StoryCatalog(null);

        readonly Dictionary<string, FactInfo> _facts = new Dictionary<string, FactInfo>();
        readonly Dictionary<string, TopicInfo> _topics = new Dictionary<string, TopicInfo>();
        readonly Dictionary<string, SmallTalkInfo> _smallTalk = new Dictionary<string, SmallTalkInfo>();
        readonly Dictionary<string, VenueInfo> _venues = new Dictionary<string, VenueInfo>();
        readonly Dictionary<string, ItemInfo> _items = new Dictionary<string, ItemInfo>();
        readonly Dictionary<string, MemoryInfo> _memories = new Dictionary<string, MemoryInfo>();
        readonly Dictionary<string, CalendarDayInfo> _days = new Dictionary<string, CalendarDayInfo>();
        readonly List<FactInfo> _factList = new List<FactInfo>();
        readonly List<TopicInfo> _topicList = new List<TopicInfo>();
        readonly List<SmallTalkInfo> _smallTalkList = new List<SmallTalkInfo>();
        readonly List<VenueInfo> _venueList = new List<VenueInfo>();
        readonly List<ItemInfo> _itemList = new List<ItemInfo>();
        readonly List<MemoryInfo> _memoryList = new List<MemoryInfo>();
        readonly List<CalendarDayInfo> _dayList = new List<CalendarDayInfo>();

        public StoryCatalog(StoryContentData data)
        {
            if (data == null) return;
            if (data.facts?.facts != null)
                foreach (FactData f in data.facts.facts)
                {
                    if (f == null || string.IsNullOrEmpty(f.id) || _facts.ContainsKey(f.id)) continue;
                    if (!TryParse(f.category, out FactCategory category)) continue;
                    var info = new FactInfo
                    {
                        Id = f.id,
                        Category = category,
                        Depth = Clamp(f.depth, 1, 3),
                        MinStage = Stage(f.minStage),
                        Note = f.note ?? string.Empty,
                        Tags = Copy(f.tags),
                        Learn = ParseLearn(f.learn),
                    };
                    _facts.Add(info.Id, info);
                    _factList.Add(info);
                }
            if (data.topics?.topics != null)
                foreach (TopicData t in data.topics.topics)
                {
                    if (t == null || string.IsNullOrEmpty(t.id) || _topics.ContainsKey(t.id)) continue;
                    var info = new TopicInfo
                    {
                        Id = t.id,
                        Prompt = t.prompt ?? string.Empty,
                        FactId = t.fact ?? string.Empty,
                        MinStage = Stage(t.minStage),
                        Where = Copy(t.where),
                        Requires = Copy(t.requires),
                        Node = t.node ?? string.Empty,
                    };
                    _topics.Add(info.Id, info);
                    _topicList.Add(info);
                }
            if (data.smallTalk?.lines != null)
                foreach (SmallTalkData s in data.smallTalk.lines)
                {
                    if (s == null || string.IsNullOrEmpty(s.id) || _smallTalk.ContainsKey(s.id)) continue;
                    var info = new SmallTalkInfo { Id = s.id, MinStage = Stage(s.minStage), Where = Copy(s.where), Node = s.node ?? string.Empty };
                    _smallTalk.Add(info.Id, info);
                    _smallTalkList.Add(info);
                }
            if (data.venues?.venues != null)
                foreach (VenueData v in data.venues.venues)
                {
                    if (v == null || string.IsNullOrEmpty(v.id) || _venues.ContainsKey(v.id)) continue;
                    var moodFit = new Dictionary<Mood, int>();
                    if (v.moodFit != null)
                        foreach (MoodFitData m in v.moodFit)
                            if (m != null && TryParse(m.mood, out Mood mood) && !moodFit.ContainsKey(mood)) moodFit.Add(mood, m.score);
                    var activities = new List<ActivityInfo>();
                    var activityIds = new HashSet<string>();
                    if (v.activities != null)
                        foreach (ActivityData a in v.activities)
                        {
                            if (a == null || string.IsNullOrEmpty(a.id) || !activityIds.Add(a.id)) continue;
                            activities.Add(new ActivityInfo
                            {
                                Id = a.id,
                                VenueId = v.id,
                                Name = a.name ?? string.Empty,
                                Cost = Math.Max(0, a.cost),
                                Fit = Fits(a.fit),
                                Reveals = a.reveals ?? string.Empty,
                                Node = a.node ?? string.Empty,
                            });
                        }
                    var info = new VenueInfo
                    {
                        Id = v.id,
                        Name = v.name ?? v.id,
                        Cost = Math.Max(0, v.cost),
                        AfterWork = v.afterWork,
                        Saturday = v.saturday,
                        Fit = Fits(v.fit),
                        MoodFit = moodFit,
                        Activities = activities.AsReadOnly(),
                    };
                    _venues.Add(info.Id, info);
                    _venueList.Add(info);
                }
            if (data.items?.items != null)
                foreach (ItemData i in data.items.items)
                {
                    if (i == null || string.IsNullOrEmpty(i.id) || _items.ContainsKey(i.id)) continue;
                    var info = new ItemInfo
                    {
                        Id = i.id,
                        Name = i.name ?? i.id,
                        Price = Math.Max(0, i.price),
                        Shop = i.shop ?? string.Empty,
                        Tags = Copy(i.tags),
                        Fit = Fits(i.fit),
                        MinStage = Stage(i.minStage),
                        WishFact = i.wishFact ?? string.Empty,
                    };
                    _items.Add(info.Id, info);
                    _itemList.Add(info);
                }
            if (data.memories?.memories != null)
                foreach (MemoryData m in data.memories.memories)
                {
                    if (m == null || string.IsNullOrEmpty(m.id) || _memories.ContainsKey(m.id)) continue;
                    if (!TryParse(m.kind, out MemoryKind kind)) continue;
                    var info = new MemoryInfo
                    {
                        Id = m.id,
                        Kind = kind,
                        Venue = m.venue ?? string.Empty,
                        Title = m.title ?? string.Empty,
                        Text = m.text ?? string.Empty,
                        CallbackNode = m.callbackNode ?? string.Empty,
                    };
                    _memories.Add(info.Id, info);
                    _memoryList.Add(info);
                }
            if (data.calendar?.days != null)
                foreach (CalendarDayData d in data.calendar.days)
                {
                    if (d == null || string.IsNullOrEmpty(d.id) || _days.ContainsKey(d.id)) continue;
                    if (!TryParse(d.kind, out CalendarKind kind)) continue;
                    if (d.week < 1 || d.weekday < 1 || d.weekday > 6) continue;
                    var info = new CalendarDayInfo
                    {
                        Id = d.id,
                        Kind = kind,
                        Week = d.week,
                        Weekday = d.weekday,
                        Venue = d.venue ?? string.Empty,
                        RevealFact = d.revealFact ?? string.Empty,
                        Memory = d.memory ?? string.Empty,
                        Node = d.node ?? string.Empty,
                    };
                    _days.Add(info.Id, info);
                    _dayList.Add(info);
                }
        }

        public IReadOnlyList<FactInfo> Facts => _factList;
        public IReadOnlyList<TopicInfo> Topics => _topicList;
        public IReadOnlyList<SmallTalkInfo> SmallTalk => _smallTalkList;
        public IReadOnlyList<VenueInfo> Venues => _venueList;
        public IReadOnlyList<ItemInfo> Items => _itemList;
        public IReadOnlyList<MemoryInfo> Memories => _memoryList;
        public IReadOnlyList<CalendarDayInfo> Days => _dayList;

        /// <summary>有沒有「她的事」這一層（facts.json 有內容）。沒有的時候，里程碑多出來的條件一律不算（遊戲照第七批的規則走）。</summary>
        public bool HasStoryLayer => _factList.Count > 0;

        /// <summary>七個檔都沒有內容。</summary>
        public bool IsEmpty => _factList.Count == 0 && _topicList.Count == 0 && _smallTalkList.Count == 0 && _venueList.Count == 0
            && _itemList.Count == 0 && _memoryList.Count == 0 && _dayList.Count == 0;

        public FactInfo Fact(string id) => Find(_facts, id);
        public TopicInfo Topic(string id) => Find(_topics, id);
        public SmallTalkInfo SmallTalkLine(string id) => Find(_smallTalk, id);
        public VenueInfo Venue(string id) => Find(_venues, id);
        public ItemInfo Item(string id) => Find(_items, id);
        public MemoryInfo Memory(string id) => Find(_memories, id);
        public CalendarDayInfo Day(string id) => Find(_days, id);

        /// <summary>這件事在不在資料裡、而且是深的。</summary>
        public bool IsDeep(string factId) => Fact(factId)?.IsDeep == true;

        /// <summary>某一類有幾件事。</summary>
        public int CountIn(FactCategory category)
        {
            int count = 0;
            foreach (FactInfo f in _factList)
                if (f.Category == category) count++;
            return count;
        }

        /// <summary>某一種回憶有幾筆（資料裡寫的）。</summary>
        public int CountMemories(MemoryKind kind)
        {
            int count = 0;
            foreach (MemoryInfo m in _memoryList)
                if (m.Kind == kind) count++;
            return count;
        }

        /// <summary>這個話題能不能在這個地方聊（date 也接受 date:&lt;去處&gt; 的話題；date:&lt;去處&gt; 只在那個去處）。</summary>
        public static bool PlaceMatches(IReadOnlyList<string> where, string place, string venueId)
        {
            if (where == null || string.IsNullOrEmpty(place)) return false;
            foreach (string w in where)
            {
                if (w == place) return true;
                if (place == Date && !string.IsNullOrEmpty(venueId) && w == DatePrefix + venueId) return true;
            }
            return false;
        }

        static T Find<T>(Dictionary<string, T> map, string id) where T : class
        {
            return id != null && map.TryGetValue(id, out T value) ? value : null;
        }

        static RelationshipStage Stage(int value) => (RelationshipStage)Clamp(value, 0, (int)RelationshipStage.Lovers);

        static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

        static IReadOnlyList<string> Copy(List<string> list)
        {
            var copy = new List<string>();
            if (list != null)
                foreach (string s in list)
                    if (!string.IsNullOrEmpty(s)) copy.Add(s);
            return copy.AsReadOnly();
        }

        static IReadOnlyList<FitEntry> Fits(List<FitData> list)
        {
            var fits = new List<FitEntry>();
            if (list != null)
                foreach (FitData f in list)
                    if (f != null && !string.IsNullOrEmpty(f.fact)) fits.Add(new FitEntry(f.fact, f.score));
            return fits.AsReadOnly();
        }

        internal static LearnWays ParseLearn(List<string> learn)
        {
            LearnWays ways = LearnWays.None;
            if (learn == null) return ways;
            foreach (string l in learn)
            {
                switch (l)
                {
                    case "topic": ways |= LearnWays.Topic; break;
                    case "observe": ways |= LearnWays.Observe; break;
                    case "event": ways |= LearnWays.Event; break;
                    case "date": ways |= LearnWays.Date; break;
                }
            }
            return ways;
        }

        /// <summary>照名稱轉成列舉（大小寫要一樣，不接受數字）。</summary>
        internal static bool TryParse<T>(string text, out T value) where T : struct
        {
            value = default;
            if (string.IsNullOrEmpty(text) || char.IsDigit(text[0]) || text[0] == '-') return false;
            return Enum.TryParse(text, false, out value) && Enum.IsDefined(typeof(T), value);
        }
    }
}
