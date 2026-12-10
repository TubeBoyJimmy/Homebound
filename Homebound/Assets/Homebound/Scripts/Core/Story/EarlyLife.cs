using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>一個人的回家路上，那一小段在哪裡發生。</summary>
    public enum EarlyPlace { Platform, Train, Street }

    /// <summary>這一段「連到」哪裡（給讀本、量尺、測試分類用；遊戲不照這個做事）。</summary>
    public enum EarlyKind
    {
        /// <summary>話題的種子：看到她提過的東西，下次遇到她時有話可以說。</summary>
        Seed,
        /// <summary>替下次準備：買一樣小東西，下次問她要不要（她可以說不要）。</summary>
        Prepare,
        /// <summary>你自己的生活：今晚做什麼（之後聊天時「你」說得出口的事）。</summary>
        OwnLife,
        /// <summary>期待：還沒到的日子、之後會花錢的地方。</summary>
        Anticipation,
    }

    /// <summary>這一段要在什麼樣的日子才會出現（可以疊在一起）。</summary>
    [Flags]
    public enum EarlyWhen
    {
        Any = 0,
        /// <summary>今天下雨（日常的雨天，DailyLife.IsRainy）。</summary>
        Rainy = 1,
        /// <summary>車上有位子坐（不是準時下班的尖峰）。</summary>
        Seated = 2,
        /// <summary>準時下班的那幾班（傍晚的天色）。</summary>
        OnTime = 4,
        /// <summary>月台上貼著水母特展的海報（DailyLife.PosterUp）。</summary>
        JellyPoster = 8,
        /// <summary>她今天整天都沒有搭這條線（不是搭別班）。</summary>
        SheIsOff = 16,
    }

    /// <summary>一段裡的一個選項會留下什麼（錢、旗標、下次的話、帶給她的東西）。對話的 <c>&lt;&lt;early_choose "id"&gt;&gt;</c> 照這一筆做。</summary>
    public sealed class EarlyOption
    {
        /// <summary>「段落 id.選項」，例如 bakery.two。</summary>
        public string Id = string.Empty;
        /// <summary>要花多少錢（圓）；0 是不用錢。</summary>
        public int Cost;
        /// <summary>買給她的小東西（<see cref="EarlyLife.Items"/> 的 id）；沒有是空字串。手上已經有一樣時這個選項不出現。</summary>
        public string Item = string.Empty;
        /// <summary>下次遇到她時有話可以說（她會回一兩句；Early_Tell_段落 id）。</summary>
        public bool Seed;
        /// <summary>你自己的生活：存檔的旗標（之後的台詞照這個換說法）；沒有是空字串。</summary>
        public string Flag = string.Empty;
        /// <summary>當天總結「今天：」那一行的一小句。</summary>
        public string Note = string.Empty;
    }

    /// <summary>一個人的回家路上的一小段（對話節點 Early_段落 id；她不在場：沒有任何對她的詢問、沒有接觸）。</summary>
    public sealed class EarlySegment
    {
        public string Id = string.Empty;
        public EarlyPlace Place;
        public EarlyKind Kind;
        public RelationshipStage MinStage = RelationshipStage.Recognized;
        public RelationshipStage MaxStage = RelationshipStage.Lovers;
        /// <summary>第幾週到第幾週（從 1 算；季節感：不寫死月份，照週數）。</summary>
        public int MinWeek = 1, MaxWeek = 12;
        /// <summary>要先知道的她的事（「連到她」的那幾段）。</summary>
        public IReadOnlyList<string> Facts = Array.Empty<string>();
        /// <summary>要先有的旗標（你自己的生活接著往下走）；沒有是空字串。</summary>
        public string Flag = string.Empty;
        /// <summary>只在這幾個星期幾（空的＝平日都可以）。</summary>
        public IReadOnlyList<Weekday> Days = Array.Empty<Weekday>();
        public EarlyWhen When = EarlyWhen.Any;
        /// <summary>挑的時候的權重（知道她的事才有的那幾段比較重：同一天能挑時，先挑連到她的）。</summary>
        public int Weight = 2;
        public List<EarlyOption> Options = new List<EarlyOption>();

        /// <summary>這一段的對話節點。</summary>
        public string Node => "Early_" + Id;
        /// <summary>下次遇到她時，你說起這件事的節點（有任何一個選項留下「下次的話」時才有）。</summary>
        public string TellNode => "Early_Tell_" + Id;
        /// <summary>這一段的事件 id（每一段一個：發生紀錄記著它上一次是哪一天，兩個禮拜內不重複）。</summary>
        public string EventId => EarlyLife.EventPrefix + Id;
        public bool HasSeed
        {
            get
            {
                foreach (EarlyOption o in Options)
                    if (o.Seed) return true;
                return false;
            }
        }
    }

    /// <summary>替下次準備的小東西（不是禮物：不進包包、不算禮物的好感和冷卻；問她要不要走同意請求 offer_snack）。</summary>
    public sealed class EarlyItem
    {
        public string Id = string.Empty;
        public string Name = string.Empty;
        /// <summary>買了之後幾天內還能拿給她（可頌放不久：隔天）。過了就是你自己吃掉、用掉了。</summary>
        public int KeepDays;
    }

    /// <summary>挑「今天這一段」要看的東西（Runtime 和機器人玩家的模擬各自填）。</summary>
    public sealed class EarlyDayContext
    {
        public int Seed;
        public int Day;
        public RelationshipStage Stage;
        public StoryState Story;
        public RelationshipService Relationships;
        /// <summary>事件的發生紀錄（每一段上一次是哪一天）。</summary>
        public IReadOnlyList<EventFireRecord> History = Array.Empty<EventFireRecord>();
        public bool Rainy;
        public DeparturePeriod Period;
        /// <summary>她今天有沒有搭這條線（搭別班也算）。</summary>
        public bool SheRidesToday;
    }

    /// <summary>
    /// 第八批（early）：第一次約會之前的那幾個禮拜，<b>她沒搭同一班車的那一天</b>，回家路上有一小段只有你的事（月台、車上、出站後的街上）。
    /// 規則都在這裡（純 C#），數字在 <see cref="StoryRules"/>（earlySegmentChance、earlyRepeatDays、earlyTellDays、earlyFamiliarity），
    /// 每一段的選項和花費在 <see cref="Segments"/>；台詞在 Dialogue/Early/*.yarn。
    /// <list type="bullet">
    /// <item><b>每一段都連到她或連到明天</b>：話題的種子（下次遇到她時，你說「前幾天看到你說的那個…」、她回一兩句）、替下次準備（小東西，下次問她要不要）、
    /// 你自己的生活（今晚做什麼；說給她聽時，現有的旗標也跟著設，例如 you_cook_dinner）、期待（特展的海報、咖啡廳的價目）。</item>
    /// <item><b>不多給「知道的事」</b>：這裡沒有 learn、沒有回憶、沒有好感和信任。說給她聽、她收下你帶的東西，只有熟悉度 +1，
    /// 而且照日常每天的上限（<see cref="StoryState.DailyBonus"/>）。熟悉度不是任何里程碑和同意請求的條件。</item>
    /// <item><b>不是例行公事</b>：她不在的平日照機率有一段（earlySegmentChance）；同一段兩個禮拜內不重複（發生紀錄）；每一段都可以選不做。</item>
    /// <item><b>她不在場</b>：這些段落沒有任何對她的詢問、沒有接觸、不寫「四下無人」；其他人只是背景。拿東西給她是下次遇到她、在她面前問（offer_snack），她可以說不要。</item>
    /// </list>
    /// 存檔不加新的欄位：段落上一次出現的日子看事件的發生紀錄（每一段一個事件 id），還沒說的話、還沒給的東西、你自己的生活都是她的旗標。
    /// </summary>
    public static class EarlyLife
    {
        /// <summary>一個人的那一段的事件 id 開頭（後面接段落 id）。量尺照這個分「一個人的日子有事做」。</summary>
        public const string EventPrefix = "E41_early_";
        /// <summary>沒有月台、車上那一段的日子，月台上那一句（她今天不在這一班）＋要不要直接回家。</summary>
        public const string HomeEventId = "E42_early_home";
        public const string HomeNode = "Early_Home";
        /// <summary>要不要直接回家（接在月台或車上的那一段後面）。</summary>
        public const string AskHomeNode = "Early_GoHomeAsk";
        /// <summary>遇到她、聊天的開場（Daily_Followup 的最後一行 detour 過來）：說起前幾天看到的事，或問她要不要你帶的東西。</summary>
        public const string FollowupNode = "Early_Followup";
        public const string OfferNode = "Early_Offer";
        /// <summary>問她要不要你帶的小東西（Content/ConsentRequests/OfferSnack.asset：她壓力大的日子會說今天先不要）。</summary>
        public const string OfferRequestId = "offer_snack";

        public const string SeedFlagPrefix = "early_seed:";
        public const string ItemFlagPrefix = "early_item:";

        /// <summary>遇到她時，聊天的開場要說什麼（Early_Followup）。</summary>
        public const string FollowupOffer = "offer";
        public const string FollowupSeed = "seed";

        // =====================================================================
        // 小東西、段落（順序就是對話裡選項的順序）
        // =====================================================================

        public static readonly IReadOnlyList<EarlyItem> Items = new[]
        {
            new EarlyItem { Id = "warmer_pack", Name = "拋棄式的暖暖包", KeepDays = 14 },
            new EarlyItem { Id = "croissant", Name = "可頌", KeepDays = 1 },
            new EarlyItem { Id = "throat_candy", Name = "蜂蜜喉糖", KeepDays = 14 },
        };

        static EarlyOption O(string id, string note, int cost = 0, bool seed = false, string item = "", string flag = "") =>
            new EarlyOption { Id = id, Note = note, Cost = cost, Seed = seed, Item = item, Flag = flag };

        static readonly Weekday[] Wednesday = { Weekday.Wednesday };
        static readonly Weekday[] LateWeek = { Weekday.Thursday, Weekday.Friday };

        public static readonly IReadOnlyList<EarlySegment> Segments = new[]
        {
            // ---- 公司站的月台 ----
            new EarlySegment
            {
                Id = "door", Place = EarlyPlace.Platform, Kind = EarlyKind.Seed, MinStage = RelationshipStage.Acquaintance,
                Options =
                {
                    O("door.stand", "站到她常站的那扇門旁邊等車", seed: true),
                    O("door.usual", "看了一眼她常站的那扇門"),
                },
            },
            new EarlySegment
            {
                Id = "vending", Place = EarlyPlace.Platform, Kind = EarlyKind.Anticipation, MinWeek = 3, Weight = 3,
                Options =
                {
                    O("vending.look", "月台的販賣機開始賣熱的了", seed: true),
                    O("vending.pass", "看了一眼月台的販賣機"),
                    O("vending.buy", "在月台的販賣機買了一罐熱的", cost: 150, seed: true),
                },
            },
            new EarlySegment
            {
                Id = "poster", Place = EarlyPlace.Platform, Kind = EarlyKind.Anticipation, MinStage = RelationshipStage.Chatting, When = EarlyWhen.JellyPoster,
                Options =
                {
                    O("poster.photo", "拍下了水母特展的日期", seed: true),
                    O("poster.look", "看了一下水母特展的海報"),
                },
            },
            new EarlySegment
            {
                Id = "bookstore", Place = EarlyPlace.Platform, Kind = EarlyKind.Seed, Weight = 3,
                Options =
                {
                    O("bookstore.note", "記下了一句書腰", seed: true),
                    O("bookstore.pass", "在剪票口旁邊的書店停了一下"),
                    O("bookstore.buy", "在剪票口旁邊的書店買了一本文庫本", cost: 980, seed: true, flag: "early_you_book"),
                },
            },
            new EarlySegment
            {
                Id = "warmer", Place = EarlyPlace.Platform, Kind = EarlyKind.Prepare, MinStage = RelationshipStage.Chatting, MinWeek = 3,
                Options =
                {
                    O("warmer.no", "看了一眼剪票口旁邊的暖暖包"),
                    O("warmer.later", "想著等真的冷了再買暖暖包"),
                    O("warmer.one", "買了一個暖暖包自己用", cost: 120),
                    O("warmer.two", "買了兩個暖暖包，一個留給她", cost: 240, item: "warmer_pack"),
                },
            },
            new EarlySegment
            {
                Id = "notebook", Place = EarlyPlace.Platform, Kind = EarlyKind.Anticipation, MaxStage = RelationshipStage.Chatting, Weight = 1,
                Options =
                {
                    O("notebook.write", "在通勤筆記寫下：今天沒遇到"),
                    O("notebook.close", "看了一下通勤筆記"),
                },
            },
            new EarlySegment
            {
                Id = "wednesday", Place = EarlyPlace.Platform, Kind = EarlyKind.Seed, MinStage = RelationshipStage.Chatting, Days = Wednesday,
                When = EarlyWhen.SheIsOff, Weight = 4,
                Options =
                {
                    O("wednesday.leave", "星期三，她不在", seed: true),
                    O("wednesday.late", "星期三，她不在", seed: true),
                },
            },
            new EarlySegment
            {
                Id = "sky", Place = EarlyPlace.Platform, Kind = EarlyKind.Seed, MaxWeek = 3, When = EarlyWhen.OnTime,
                Options =
                {
                    O("sky.watch", "看著月台盡頭的天空暗下來", seed: true),
                    O("sky.photo", "拍下了月台盡頭的天空", seed: true),
                },
            },

            // ---- 車上 ----
            new EarlySegment
            {
                Id = "windows", Place = EarlyPlace.Train, Kind = EarlyKind.Seed, Facts = new[] { "likes_lit_windows" }, Weight = 3,
                Options =
                {
                    O("windows.guess", "照她的方法猜了窗裡的晚餐", seed: true),
                    O("windows.watch", "看著窗外的燈往後跑"),
                },
            },
            new EarlySegment
            {
                Id = "count", Place = EarlyPlace.Train, Kind = EarlyKind.Seed, Facts = new[] { "counts_stations" }, Weight = 3,
                Options =
                {
                    O("count.seven", "在心裡數站，數到了七", seed: true),
                    O("count.lost", "在心裡數站，數到一半忘了", seed: true),
                },
            },
            new EarlySegment
            {
                Id = "window_spot", Place = EarlyPlace.Train, Kind = EarlyKind.Seed, Facts = new[] { "likes_window_seat" }, Weight = 3,
                Options =
                {
                    O("window_spot.look", "站在靠窗的那一邊看外面", seed: true),
                    O("window_spot.rest", "靠著門閉了一下眼睛"),
                },
            },
            new EarlySegment
            {
                Id = "headphones", Place = EarlyPlace.Train, Kind = EarlyKind.OwnLife,
                Options =
                {
                    O("headphones.quiet", "戴上耳機，什麼都沒放"),
                    O("headphones.music", "戴上耳機，聽了很久沒聽的那張專輯", seed: true, flag: "early_you_music"),
                },
            },
            new EarlySegment
            {
                Id = "doze", Place = EarlyPlace.Train, Kind = EarlyKind.OwnLife, When = EarlyWhen.Seated,
                Options =
                {
                    O("doze.awake", "撐著沒有睡"),
                    O("doze.sleep", "在車上睡著，差一點坐過站", seed: true),
                },
            },
            new EarlySegment
            {
                Id = "rain", Place = EarlyPlace.Train, Kind = EarlyKind.OwnLife, When = EarlyWhen.Rainy, Weight = 4,
                Options =
                {
                    O("rain.run", "下雨，沒帶傘，用跑的回家", seed: true),
                    O("rain.wait", "在車站等雨小一點才走"),
                    O("rain.umbrella", "下雨，在便利商店買了一把透明傘", cost: 600, seed: true, flag: "early_you_umbrella"),
                },
            },
            new EarlySegment
            {
                Id = "reading", Place = EarlyPlace.Train, Kind = EarlyKind.OwnLife, Flag = "early_you_book", Weight = 3,
                Options =
                {
                    O("reading.read", "在車上看那本文庫本，一站兩頁", seed: true),
                    O("reading.window", "把書闔上，看窗外"),
                },
            },

            // ---- 住家站，出站之後的街上 ----
            new EarlySegment
            {
                Id = "bakery", Place = EarlyPlace.Street, Kind = EarlyKind.Prepare, MinStage = RelationshipStage.Chatting, Weight = 3,
                Options =
                {
                    O("bakery.tell", "車站旁邊那家麵包店，晚上竟然還有可頌", seed: true),
                    O("bakery.pass", "看了一眼車站旁邊那家麵包店"),
                    O("bakery.one", "在車站旁邊的麵包店買到了可頌", cost: 150, seed: true),
                    O("bakery.two", "在車站旁邊的麵包店買了兩個可頌，一個留給她", cost: 300, item: "croissant"),
                },
            },
            new EarlySegment
            {
                Id = "cafe", Place = EarlyPlace.Street, Kind = EarlyKind.Anticipation, MinStage = RelationshipStage.Acquaintance, MinWeek = 2, Weight = 3,
                Options =
                {
                    O("cafe.note", "把站前那家咖啡廳的價錢記在手機裡", seed: true, flag: "early_saw_cafe_price"),
                    O("cafe.look", "隔著窗子看了一下站前那家咖啡廳", seed: true),
                    O("cafe.pass", "經過站前那家咖啡廳"),
                    O("cafe.takeout", "在站前那家咖啡廳外帶了一杯淺焙的", cost: 550, seed: true),
                },
            },
            new EarlySegment
            {
                Id = "cat", Place = EarlyPlace.Street, Kind = EarlyKind.Seed, MinStage = RelationshipStage.Acquaintance,
                Options =
                {
                    O("cat.nod", "跟一隻橘貓點了頭", seed: true),
                    O("cat.pass", "看到一隻橘貓"),
                },
            },
            new EarlySegment
            {
                Id = "dinner", Place = EarlyPlace.Street, Kind = EarlyKind.OwnLife, Weight = 3,
                Options =
                {
                    O("dinner.noodle", "晚餐是家裡的泡麵", seed: true),
                    O("dinner.skip", "今天不太餓，晚餐回家再說"),
                    O("dinner.bento", "晚餐是便利商店的便當", cost: 580, seed: true),
                    O("dinner.cook", "買了菜，回家自己煮", cost: 950, seed: true, flag: "early_you_cook"),
                },
            },
            new EarlySegment
            {
                Id = "brew", Place = EarlyPlace.Street, Kind = EarlyKind.OwnLife, Weight = 3, MinWeek = 2,
                Options =
                {
                    O("brew.skip", "今天沒有練習手沖"),
                    O("brew.home", "回家用剩下的豆子練習手沖", seed: true, flag: "early_you_brew"),
                    O("brew.beans", "買了一包淺焙的豆子，回家練習手沖", cost: 2000, seed: true, flag: "early_you_brew"),
                },
            },
            new EarlySegment
            {
                Id = "pudding", Place = EarlyPlace.Street, Kind = EarlyKind.Seed, Facts = new[] { "friday_pudding" }, Days = LateWeek, Weight = 3,
                Options =
                {
                    O("pudding.look", "便利商店的布丁出了新口味", seed: true),
                    O("pudding.pass", "經過便利商店的冷藏櫃"),
                    O("pudding.buy", "買了便利商店新口味的布丁", cost: 220, seed: true),
                },
            },
            new EarlySegment
            {
                Id = "tea", Place = EarlyPlace.Street, Kind = EarlyKind.Seed, Facts = new[] { "hometown_tea" }, Weight = 3,
                Options =
                {
                    O("tea.look", "便利商店出了一款畫著山的茶", seed: true),
                    O("tea.pass", "經過便利商店的飲料櫃"),
                    O("tea.buy", "買了一瓶標籤上畫著山的茶", cost: 180, seed: true),
                },
            },
            new EarlySegment
            {
                Id = "candy", Place = EarlyPlace.Street, Kind = EarlyKind.Prepare, MinStage = RelationshipStage.Chatting, MinWeek = 2,
                Options =
                {
                    O("candy.pass", "看了一眼收銀台旁邊的喉糖"),
                    O("candy.look", "拿起一盒喉糖看了看，又放回去"),
                    O("candy.self", "買了一盒喉糖自己吃", cost: 200),
                    O("candy.buy", "買了一盒蜂蜜喉糖，留給她", cost: 200, item: "throat_candy"),
                },
            },
            new EarlySegment
            {
                Id = "home_window", Place = EarlyPlace.Street, Kind = EarlyKind.OwnLife, Weight = 3,
                Options =
                {
                    O("home_window.light", "回家先開燈，再開音樂", seed: true),
                    O("home_window.kettle", "回家煮了一壺熱水"),
                    O("home_window.flowers", "買了一小把花，放在窗邊", cost: 800, seed: true, flag: "early_you_flowers"),
                },
            },
            new EarlySegment
            {
                Id = "mom", Place = EarlyPlace.Street, Kind = EarlyKind.OwnLife, Weight = 3, MinWeek = 2,
                Options =
                {
                    O("mom.text", "回了家裡的訊息"),
                    O("mom.call", "打了電話回家", seed: true),
                    O("mom.parcel", "買了一盒點心，週末寄回家", cost: 2400, seed: true),
                },
            },
        };

        // =====================================================================
        // 查表
        // =====================================================================

        public static EarlySegment Segment(string id)
        {
            foreach (EarlySegment s in Segments)
                if (s.Id == id) return s;
            return null;
        }

        public static EarlyOption Option(string optionId)
        {
            EarlySegment s = SegmentOfOption(optionId);
            if (s == null) return null;
            foreach (EarlyOption o in s.Options)
                if (o.Id == optionId) return o;
            return null;
        }

        /// <summary>這個選項屬於哪一段（選項 id 的開頭是段落 id）。</summary>
        public static EarlySegment SegmentOfOption(string optionId)
        {
            if (string.IsNullOrEmpty(optionId)) return null;
            int dot = optionId.IndexOf('.');
            return dot > 0 ? Segment(optionId.Substring(0, dot)) : null;
        }

        public static EarlyItem Item(string id)
        {
            foreach (EarlyItem i in Items)
                if (i.Id == id) return i;
            return null;
        }

        /// <summary>這一段（或「今天不在這一班」那一句）的事件定義：她不在場（不需要她在這個地點）、哪裡都可以；不會照機率自己發生。</summary>
        public static EventDefinition Definition(string eventId) => new EventDefinition
        {
            id = eventId,
            characterId = CharacterIds.Heroine,
            requiredPrivacy = PrivacyRequirement.Any,
            requiresCharacterPresent = false,
        };

        /// <summary>這個事件是不是一個人的回家路上的那一段（不算「今天不在這一班」那一句）。</summary>
        public static bool IsSegmentEvent(string eventId) => eventId != null && eventId.StartsWith(EventPrefix, StringComparison.Ordinal);

        /// <summary>這一段上一次出現是哪一天（沒有是 -1）。</summary>
        public static int LastSeen(string segmentId, IEnumerable<EventFireRecord> history)
        {
            int last = -1;
            if (history == null) return last;
            string id = EventPrefix + segmentId;
            foreach (EventFireRecord r in history)
                if (r != null && r.eventId == id && r.day > last) last = r.day;
            return last;
        }

        // =====================================================================
        // 今天演哪一段
        // =====================================================================

        /// <summary>這一段今天能不能出現；不能時 why 是原因（測試、除錯看）。不看機率。</summary>
        public static bool Eligible(EarlySegment s, EarlyDayContext c, StoryRules rules, out string why)
        {
            why = null;
            rules = rules ?? new StoryRules();
            if (s == null || c == null || c.Story == null) why = "沒有資料";
            else if (!DailyLife.IsWeekday(c.Day)) why = "不是平日";
            else if (c.Stage < s.MinStage || c.Stage > s.MaxStage) why = "階段不合";
            else if (StoryState.WeekOf(c.Day) < s.MinWeek || StoryState.WeekOf(c.Day) > s.MaxWeek) why = "週數不合";
            else if (s.Days.Count > 0 && !Contains(s.Days, GameClock.WeekdayOf(c.Day))) why = "星期幾不合";
            else if ((s.When & EarlyWhen.Rainy) != 0 && !c.Rainy) why = "今天沒下雨";
            else if ((s.When & EarlyWhen.Seated) != 0 && c.Period == DeparturePeriod.OnTime) why = "準時下班的尖峰沒有位子";
            else if ((s.When & EarlyWhen.OnTime) != 0 && c.Period != DeparturePeriod.OnTime) why = "不是傍晚的那幾班";
            else if ((s.When & EarlyWhen.JellyPoster) != 0 && !DailyLife.PosterUp(DailyLife.PosterJelly, c.Day, c.Story.Catalog)) why = "海報還沒貼";
            else if ((s.When & EarlyWhen.SheIsOff) != 0 && c.SheRidesToday) why = "她今天有搭這條線";
            else if (s.Flag.Length > 0 && (c.Relationships == null || !c.Relationships.HasFlag(CharacterIds.Heroine, s.Flag))) why = "還沒有旗標 " + s.Flag;
            else
            {
                foreach (string fact in s.Facts)
                    if (!c.Story.Knows(fact))
                    {
                        why = "還不知道 " + fact;
                        break;
                    }
            }
            if (why == null)
            {
                int last = LastSeen(s.Id, c.History);
                if (last >= 0 && c.Day - last < Math.Max(0, rules.earlyRepeatDays)) why = $"第 {last + 1} 天才出現過";
            }
            return why == null;
        }

        static bool Contains(IReadOnlyList<Weekday> days, Weekday day)
        {
            foreach (Weekday d in days)
                if (d == day) return true;
            return false;
        }

        /// <summary>
        /// 今天（她不在這一班的平日）演哪一段：先照機率決定今天有沒有（earlySegmentChance），再從現在能出現的段落裡照權重挑一段。
        /// 照存檔種子和日期固定（同一天重來一樣）。沒有「她的事」的資料、不是平日、今天沒有、或沒有能出現的段落時回傳 null。
        /// </summary>
        public static EarlySegment SegmentToday(EarlyDayContext c, StoryRules rules)
        {
            rules = rules ?? new StoryRules();
            if (c == null || c.Story == null || !c.Story.Catalog.HasStoryLayer || !DailyLife.IsWeekday(c.Day)) return null;
            if (!DeterministicRandom.For(c.Seed, c.Day, "early:chance").Chance(rules.earlySegmentChance)) return null;
            var pool = new List<EarlySegment>();
            int total = 0;
            foreach (EarlySegment s in Segments)
            {
                if (!Eligible(s, c, rules, out _)) continue;
                pool.Add(s);
                total += Math.Max(1, s.Weight);
            }
            if (pool.Count == 0) return null;
            int roll = DeterministicRandom.For(c.Seed, c.Day, "early:pick").NextInt(0, total);
            foreach (EarlySegment s in pool)
            {
                roll -= Math.Max(1, s.Weight);
                if (roll < 0) return s;
            }
            return pool[pool.Count - 1];
        }

        // =====================================================================
        // 選了一個選項
        // =====================================================================

        /// <summary>這個選項現在選不選得了（錢夠；要買給她的東西時，手上還沒有別的）。不能時 why 是原因。</summary>
        public static bool CanChoose(StoryState story, RelationshipService relationships, int day, string optionId, out string why)
        {
            why = null;
            EarlyOption o = Option(optionId);
            if (o == null) why = "沒有這個選項";
            else if (story == null || relationships == null) why = "沒有遊戲狀態";
            else if (!story.CanAfford(o.Cost)) why = $"錢不夠（要 {o.Cost} 圓）";
            else if (o.Item.Length > 0 && HeldItem(relationships, day) != null) why = "手上已經有一樣要給她的東西";
            return why == null;
        }

        /// <summary>
        /// 選了這個選項（對話的 <c>&lt;&lt;early_choose "id"&gt;&gt;</c>；機器人玩家的模擬也呼叫這裡）：付錢、記下「下次的話」或「帶給她的東西」、
        /// 你自己的生活的旗標。<b>不碰她的任何數值</b>（她不在場）。不能選時什麼都不做、回傳 false。
        /// </summary>
        public static bool Choose(StoryState story, RelationshipService relationships, int day, string optionId)
        {
            if (!CanChoose(story, relationships, day, optionId, out _)) return false;
            EarlyOption o = Option(optionId);
            if (o.Cost > 0 && !story.TrySpend(day, o.Cost, o.Note)) return false;
            if (o.Item.Length > 0)
            {
                ClearPrefix(relationships, ItemFlagPrefix);
                relationships.SetFlag(CharacterIds.Heroine, ItemFlagPrefix + o.Item + ":" + day);
            }
            if (o.Seed)
            {
                // 一次只記最近的那一件（前幾天的還沒說，就算了：她不會考你）
                ClearPrefix(relationships, SeedFlagPrefix);
                relationships.SetFlag(CharacterIds.Heroine, SeedFlagPrefix + o.Id + ":" + day);
            }
            if (o.Flag.Length > 0) relationships.SetFlag(CharacterIds.Heroine, o.Flag);
            return true;
        }

        // =====================================================================
        // 遇到她的時候（Early_Followup）
        // =====================================================================

        /// <summary>還沒說的「下次的話」：哪一個選項、哪一天。沒有、或已經超過 earlyTellDays 天時回傳 null。</summary>
        public static (string optionId, int day)? PendingSeed(RelationshipService relationships, int today, StoryRules rules)
        {
            rules = rules ?? new StoryRules();
            (string id, int day)? found = Read(relationships, SeedFlagPrefix);
            if (found == null || Option(found.Value.id) == null) return null;
            int ago = today - found.Value.day;
            if (ago <= 0 || ago > Math.Max(0, rules.earlyTellDays)) return null;
            return found;
        }

        /// <summary>手上那一樣要給她的東西：哪一樣、哪一天買的。沒有、或放太久了（可頌只放到隔天）時回傳 null。</summary>
        public static (string itemId, int day)? HeldItem(RelationshipService relationships, int today)
        {
            (string id, int day)? found = Read(relationships, ItemFlagPrefix);
            if (found == null) return null;
            EarlyItem item = Item(found.Value.id);
            if (item == null || today - found.Value.day > item.KeepDays || today < found.Value.day) return null;
            return found;
        }

        /// <summary>
        /// 這一次遇到她（聊天的開場）要說什麼：手上有要給她的東西、而且能開口問 → offer；有還沒說的話 → seed；都沒有是空字串。
        /// 一天最多一次（todayDone）；聊得來以前不說（還沒有聊天的開場）。canAskOffer 是 offer_snack 現在能不能開口（Runtime 照事件問同意閘門）。
        /// </summary>
        public static string FollowupKind(RelationshipService relationships, int today, RelationshipStage stage, bool todayDone, bool canAskOffer, StoryRules rules)
        {
            if (relationships == null || todayDone || stage < RelationshipStage.Chatting) return string.Empty;
            if (canAskOffer && HeldItem(relationships, today) != null) return FollowupOffer;
            if (PendingSeed(relationships, today, rules) != null) return FollowupSeed;
            return string.Empty;
        }

        /// <summary>說完了那件事（<c>&lt;&lt;early_told&gt;&gt;</c>）：不再提；熟悉度照日常每天的上限 +earlyFamiliarity。回傳實際加了多少。</summary>
        public static int Told(StoryState story, RelationshipService relationships, int day)
        {
            if (relationships == null || story == null) return 0;
            ClearPrefix(relationships, SeedFlagPrefix);
            return story.DailyBonus(day, Math.Max(0, story.Rules.earlyFamiliarity), 0, "說起前幾天看到的事");
        }

        /// <summary>她收下了（<c>&lt;&lt;early_give&gt;&gt;</c>，只在她答應 offer_snack 之後）：東西從手上拿掉；熟悉度照日常每天的上限 +earlyFamiliarity。</summary>
        public static int Gave(StoryState story, RelationshipService relationships, int day)
        {
            if (relationships == null || story == null) return 0;
            ClearPrefix(relationships, ItemFlagPrefix);
            return story.DailyBonus(day, Math.Max(0, story.Rules.earlyFamiliarity), 0, "她收下了你帶的小東西");
        }

        /// <summary>她說今天先不要（<c>&lt;&lt;early_keep&gt;&gt;</c>）：放不久的（可頌）就是你自己吃掉了；其他的留著，改天再問。不加任何數值。</summary>
        public static void Kept(RelationshipService relationships, int today)
        {
            (string id, int day)? held = Read(relationships, ItemFlagPrefix);
            if (held == null) return;
            EarlyItem item = Item(held.Value.id);
            if (item == null || item.KeepDays <= 1) ClearPrefix(relationships, ItemFlagPrefix);
        }

        /// <summary>
        /// 一天開始時收掉過期的（說不出口的話、放太久的東西），回傳要寫進當天總結的一句（沒有是空字串）。
        /// 不加、不扣任何數值：沒說、沒給都不是錯。
        /// </summary>
        public static string Expire(RelationshipService relationships, int today, StoryRules rules)
        {
            string note = string.Empty;
            (string id, int day)? seed = Read(relationships, SeedFlagPrefix);
            if (seed != null && PendingSeed(relationships, today, rules) == null && today - seed.Value.day > 0) ClearPrefix(relationships, SeedFlagPrefix);
            (string id, int day)? item = Read(relationships, ItemFlagPrefix);
            if (item != null && HeldItem(relationships, today) == null)
            {
                EarlyItem info = Item(item.Value.id);
                ClearPrefix(relationships, ItemFlagPrefix);
                if (info != null) note = info.KeepDays <= 1 ? $"留給她的{info.Name}放到隔天就不酥了，你自己吃掉了" : $"留給她的{info.Name}一直沒拿出來，你自己用掉了";
            }
            return note;
        }

        /// <summary>那一天離今天多遠，說起來的樣子：昨天、前天、上星期五、前幾天。</summary>
        public static string When(int day, int today)
        {
            int ago = today - day;
            if (ago <= 1) return "昨天";
            if (ago == 2) return "前天";
            if (GameClock.WeekdayOf(day) == Weekday.Friday && ago <= 4) return "上星期五";
            return "前幾天";
        }

        static (string id, int day)? Read(RelationshipService relationships, string prefix)
        {
            if (relationships == null) return null;
            (string id, int day)? latest = null;
            foreach (string flag in relationships.Get(CharacterIds.Heroine).flags)
            {
                if (flag == null || !flag.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string rest = flag.Substring(prefix.Length);
                int colon = rest.LastIndexOf(':');
                if (colon <= 0 || !int.TryParse(rest.Substring(colon + 1), out int day)) continue;
                if (latest == null || day >= latest.Value.day) latest = (rest.Substring(0, colon), day);
            }
            return latest;
        }

        static void ClearPrefix(RelationshipService relationships, string prefix)
        {
            foreach (string flag in relationships.Get(CharacterIds.Heroine).flags)
                if (flag != null && flag.StartsWith(prefix, StringComparison.Ordinal)) relationships.ClearFlag(CharacterIds.Heroine, flag);
        }

        /// <summary>資料本身的檢查（測試用）：id 不重複、選項 id 的開頭是段落 id、小東西都在表裡、至少兩個不用錢的選項（花錢、買給她的在對話裡有條件）。</summary>
        public static List<string> Validate()
        {
            var problems = new List<string>();
            var ids = new HashSet<string>();
            var options = new HashSet<string>();
            foreach (EarlySegment s in Segments)
            {
                if (string.IsNullOrEmpty(s.Id) || !ids.Add(s.Id)) problems.Add($"段落 id 空白或重複：{s.Id}");
                if (s.MinStage > s.MaxStage || s.MinWeek > s.MaxWeek) problems.Add($"{s.Id}：階段或週數的範圍反了");
                if (s.Options.Count < 2) problems.Add($"{s.Id}：至少兩個選項");
                int free = 0;
                foreach (EarlyOption o in s.Options)
                {
                    if (!options.Add(o.Id)) problems.Add($"選項 id 重複：{o.Id}");
                    if (!o.Id.StartsWith(s.Id + ".", StringComparison.Ordinal)) problems.Add($"{o.Id}：選項 id 要用段落 id 開頭");
                    if (o.Cost < 0) problems.Add($"{o.Id}：錢不能是負的");
                    if (o.Item.Length > 0 && Item(o.Item) == null) problems.Add($"{o.Id}：沒有這樣小東西 {o.Item}");
                    if (o.Note.Length == 0) problems.Add($"{o.Id}：要有當天總結的那一句");
                    if (o.Cost == 0 && o.Item.Length == 0) free++;
                }
                // 對話裡要花錢、要買給她的選項有條件（early_can）：不用錢的至少兩個（每個選單至少兩個沒有條件的選項；玩家可以選不做）
                if (free < 2) problems.Add($"{s.Id}：至少兩個不用錢的選項（玩家可以選不做）");
            }
            return problems;
        }
    }
}
