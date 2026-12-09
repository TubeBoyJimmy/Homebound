using System.Collections.Generic;
using Homebound.Core;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 【自動測試】「她的事」的假資料（第八批）：照 STORY-DATA.md 的格式、大小差不多（40 件事、40 個話題、24 段隨便聊聊、10 個去處各兩三個活動、
    /// 20 樣禮物、每個去處的第一次和難忘的回憶、日曆三個日子），喜好照 DESIGN「第八批」第二節的小傳。用程式產生，不是真的內容
    /// （真的內容由寫內容的幫手寫在 Content/Story、Dialogue/Story）。對話節點用 <see cref="NodePrefix"/> 開頭的名字（PlayMode 的測試用
    /// Dialogue/Fixture_Story.yarn 裡的同名節點）；EditMode 的測試不跑對話，節點名字照合約也可以。
    /// 機器人玩家（RouteSim）和規則核心的測試共用這一份。
    /// </summary>
    public static class StoryFakeData
    {
        /// <summary>假資料的對話節點開頭（Fixture_Topic_…、Fixture_Act_…）。給空字串就照合約（Topic_…、Act_…）。</summary>
        public const string NodePrefix = "Fixture_";
        public const string Tag = "【自動測試】";

        sealed class F
        {
            public string Id;
            public string Category;
            public int Depth;
            public int Stage;
            public string Note;
            public string[] Learn;
            public string[] Where;
        }

        static readonly string[] All4 = { "platform", "overtime", "train", "date" };
        static readonly string[] Calm = { "train", "date" };
        static readonly string[] TopicOnly = { "topic" };
        static readonly string[] TopicDate = { "topic", "date" };

        static F Fact(string id, string category, int depth, int stage, string note, string[] learn = null, string[] where = null)
        {
            return new F
            {
                Id = id,
                Category = category,
                Depth = depth,
                Stage = stage,
                Note = note,
                Learn = learn ?? TopicOnly,
                Where = where ?? (depth >= 3 ? Calm : All4),
            };
        }

        /// <summary>
        /// 40 件事：階段 1、2 各 5 件，階段 3 有 12 件，階段 4 有 10 件，階段 5 有 8 件（STORY-DATA.md §4 的分配）；
        /// 淺的 16 件、中的 16 件、深的 8 件（深的在階段 3–5：她的故事的第二、三段）。每件事各有一個話題；跟去處有關的也可以從約會知道。
        /// </summary>
        static List<F> Facts()
        {
            return new List<F>
            {
                // 階段 1：她的日常（淺）
                Fact("likes_hot_cocoa", "Like", 1, 1, "最喜歡的飲料是熱可可", TopicDate),
                Fact("works_planning", "Daily", 1, 1, "在一家中型公司做企劃"),
                Fact("rides_to_rest", "Daily", 1, 1, "通勤是她恢復體力的時間"),
                Fact("likes_window_seat", "Like", 1, 1, "喜歡靠窗的位子", TopicDate),
                Fact("noticed_same_train", "AboutYou", 1, 1, "她早就發現我們搭同一班"),
                // 階段 2
                Fact("moved_two_years_ago", "Past", 1, 2, "兩年前一個人搬到這個城市"),
                Fact("likes_sour_coffee", "Like", 1, 2, "咖啡喜歡偏清爽帶一點酸的", TopicDate),
                Fact("dislikes_crowds", "Dislike", 1, 2, "怕人擠人又很吵的地方", TopicDate),
                Fact("goes_home_and_sleeps", "Daily", 2, 2, "下班就回家洗澡睡覺"),
                Fact("likes_quiet_places", "Like", 2, 2, "喜歡安靜的地方", TopicDate),
                // 階段 3（朋友）
                Fact("likes_napolitan", "Like", 1, 3, "常吃拿坡里義大利麵", TopicDate),
                Fact("bad_at_cooking", "Dislike", 1, 3, "不太會煮飯，漢堡排會散掉", TopicDate),
                Fact("likes_aquarium", "Like", 1, 3, "喜歡水族館，看魚會放空", TopicDate),
                Fact("dislikes_being_rushed", "Dislike", 1, 3, "最怕被人催"),
                Fact("project_rejected", "Daily", 2, 3, "新的案子一直被退回來"),
                Fact("likes_uplifting_movies", "Like", 2, 3, "喜歡看完覺得明天沒那麼討厭的電影", TopicDate),
                Fact("likes_sea_view", "Like", 2, 3, "喜歡看得很遠的海", TopicDate),
                Fact("sweater_color", "Like", 2, 3, "有一件很喜歡的毛衣的顏色"),
                Fact("wish_jelly_exhibit", "Wish", 2, 3, "想去看水母特展"),
                Fact("boss_doubts_her", "Past", 3, 3, "主管不看好她的企劃"),
                Fact("thought_of_quitting", "Past", 3, 3, "想過要不要辭職回老家"),
                Fact("holding_breath_at_work", "Daily", 3, 3, "在公司像在水裡憋氣"),
                // 階段 4（曖昧）
                Fact("likes_whole_tank", "Like", 1, 4, "喜歡整個水槽一起看", TopicDate),
                Fact("birthday", "Daily", 1, 4, "生日在第 8 週的星期三"),
                Fact("wish_bookstore_trip", "Wish", 2, 4, "想找時間慢慢逛書店", TopicDate),
                Fact("likes_ferris_wheel", "Like", 2, 4, "最喜歡傍晚的摩天輪", TopicDate),
                Fact("scared_of_thrills", "Dislike", 2, 4, "怕太刺激的遊樂設施", TopicDate),
                Fact("wish_new_mug", "Wish", 2, 4, "想要一個新的馬克杯"),
                Fact("good_at_crane_game", "AboutYou", 2, 4, "精神好的時候很會夾娃娃", TopicDate),
                Fact("transfer_offer", "Past", 3, 4, "公司問她要不要調去分公司"),
                Fact("deadline_week12", "Past", 3, 4, "第 12 週的星期五以前要回覆調職"),
                Fact("likes_talking_with_you", "AboutYou", 3, 4, "和你說話時回家的路變短了"),
                // 階段 5（戀人）
                Fact("weak_stamina", "Dislike", 1, 5, "體力不好，爬坡會喘", TopicDate),
                Fact("likes_summit_wind", "Like", 1, 5, "喜歡山頂的風", TopicDate),
                Fact("wish_beach_sunset", "Wish", 2, 5, "想一起看海邊的夕陽"),
                Fact("first_impression", "AboutYou", 2, 5, "第一次注意到你是因為讓座"),
                Fact("wish_scarf", "Wish", 2, 5, "想要一條柔軟的圍巾"),
                Fact("cries_at_movies", "Past", 2, 5, "看電影常常偷偷哭", TopicDate),
                Fact("reason_to_stay", "AboutYou", 3, 5, "留下來的理由是這段時間的回憶"),
                Fact("hometown_memory", "Past", 3, 5, "想起老家的海和小時候的夏天"),
            };
        }

        /// <summary>產生整套假資料。nodePrefix：對話節點的開頭（PlayMode 用 Fixture_；給空字串就照合約）。</summary>
        public static StoryContentData Build(string nodePrefix = NodePrefix)
        {
            var data = new StoryContentData
            {
                facts = new FactsFile { version = 1 },
                topics = new TopicsFile { version = 1 },
                smallTalk = new SmallTalkFile { version = 1 },
                venues = new VenuesFile { version = 1 },
                items = new ItemsFile { version = 1 },
                memories = new MemoriesFile { version = 1 },
                calendar = new CalendarFile { version = 1 },
            };
            foreach (F f in Facts())
            {
                data.facts.facts.Add(new FactData
                {
                    id = f.Id,
                    category = f.Category,
                    depth = f.Depth,
                    minStage = f.Stage,
                    note = Tag + f.Note,
                    tags = new List<string> { "test" },
                    learn = new List<string>(f.Learn),
                });
                data.topics.topics.Add(new TopicData
                {
                    id = "ask_" + f.Id,
                    prompt = Tag + "聊聊：" + f.Note,
                    fact = f.Id,
                    minStage = f.Stage,
                    where = new List<string>(f.Where),
                    requires = new List<string>(),
                    node = nodePrefix + "Topic_ask_" + f.Id,
                });
            }
            for (int i = 0; i < 24; i++)
            {
                data.smallTalk.lines.Add(new SmallTalkData
                {
                    id = "chat_" + i,
                    minStage = 1 + i % 5,
                    where = new List<string>(All4),
                    node = nodePrefix + "SmallTalk_chat_" + i,
                });
            }

            Venue(data, nodePrefix, "cafe", "咖啡廳", 1600, true, true,
                Fits(("likes_hot_cocoa", 2), ("likes_sour_coffee", 1), ("likes_window_seat", 1)),
                Moods(("Tired", 1), ("Stressed", 1)),
                Act("order_for_her", "幫她點", 0, Fits(("likes_hot_cocoa", 1)), "likes_sour_coffee"),
                Act("barista_for_her", "你沖給她", 0, Fits(("likes_sour_coffee", 2)), ""));
            Venue(data, nodePrefix, "park", "公園", 300, true, true,
                Fits(("likes_quiet_places", 2)),
                Moods(("Stressed", 1)),
                Act("stroll", "散步", 0, Fits(("likes_quiet_places", 1)), ""),
                Act("bench", "長椅", 0, Fits(("likes_quiet_places", 1)), "dislikes_crowds"));
            Venue(data, nodePrefix, "aquarium", "水族館", 4400, true, true,
                Fits(("likes_aquarium", 3)),
                Moods(("Tired", 1), ("Stressed", 2)),
                Act("big_tank", "大水槽", 0, Fits(("likes_whole_tank", 2)), "likes_whole_tank"),
                Act("jelly_hall", "水母廳", 0, Fits(("wish_jelly_exhibit", 1)), ""));
            Venue(data, nodePrefix, "restaurant", "餐廳", 3600, true, true,
                Fits(("likes_napolitan", 2), ("bad_at_cooking", 1)),
                Moods(("Happy", 1)),
                Act("choose_dishes", "點餐", 0, Fits(("likes_napolitan", 1)), "bad_at_cooking"));
            Venue(data, nodePrefix, "cinema", "電影院", 3600, true, true,
                Fits(("likes_uplifting_movies", 2)),
                Moods(("Tired", -1), ("Stressed", 1)),
                Act("pick_film", "選片", 0, Fits(("likes_uplifting_movies", 1)), "cries_at_movies"));
            Venue(data, nodePrefix, "department_store", "百貨的禮品樓層", 0, true, true,
                Fits(("wish_bookstore_trip", 1)),
                Moods(("Happy", 1), ("Tired", -1)),
                Act("gift_corner", "禮品區", 0, Fits(), ""),
                Act("book_corner", "書店角", 0, Fits(("wish_bookstore_trip", 2)), ""),
                Act("sweets_counter", "甜點櫃", 800, Fits(("likes_hot_cocoa", 1)), ""));
            Venue(data, nodePrefix, "arcade", "電玩場所", 600, true, true,
                Fits(("dislikes_crowds", -2)),
                Moods(("Happy", 2), ("Tired", -2), ("Stressed", -1)),
                Act("crane_game", "夾娃娃機", 600, Fits(("good_at_crane_game", 2)), "good_at_crane_game"),
                Act("rhythm_game", "音樂遊戲", 400, Fits(("dislikes_crowds", -1)), ""),
                Act("photo_booth", "拍貼機", 500, Fits(), ""));
            Venue(data, nodePrefix, "beach", "海邊", 1200, false, true,
                Fits(("likes_sea_view", 3)),
                Moods(("Stressed", 2)),
                Act("boardwalk", "步道散步", 0, Fits(("likes_quiet_places", 1)), ""),
                Act("sunset", "看夕陽", 0, Fits(("wish_beach_sunset", 2)), ""),
                Act("shells", "撿貝殼", 0, Fits(), ""));
            Venue(data, nodePrefix, "hill_trail", "山上的步道", 800, false, true,
                Fits(("weak_stamina", -1), ("likes_summit_wind", 1)),
                Moods(("Tired", -2)),
                Act("trail", "爬步道", 0, Fits(("weak_stamina", -1)), "weak_stamina"),
                Act("lookout", "觀景台", 0, Fits(("likes_summit_wind", 2)), "likes_summit_wind"),
                Act("pavilion", "涼亭吃便當", 0, Fits(), ""));
            Venue(data, nodePrefix, "amusement_park", "遊樂園", 9000, false, true,
                Fits(("scared_of_thrills", -1)),
                Moods(("Happy", 1), ("Tired", -1)),
                Act("ferris_wheel", "摩天輪", 0, Fits(("likes_ferris_wheel", 3)), "likes_ferris_wheel"),
                Act("shooting_stall", "射擊攤位", 300, Fits(), ""),
                Act("crepe_stand", "可麗餅攤", 400, Fits(("likes_hot_cocoa", 1)), ""));

            foreach (string venue in StoryCatalog.KnownVenueIds)
            {
                data.memories.memories.Add(new MemoryData
                {
                    id = "first_" + venue, kind = "FirstVisit", venue = venue, title = Tag + "第一次一起去" + venue,
                    text = Tag + "第一次一起去的那天。", callbackNode = venue == "cafe" || venue == "aquarium" ? "Callback_first_" + venue : "",
                });
                data.memories.memories.Add(new MemoryData
                {
                    id = "unforgettable_" + venue, kind = "Unforgettable", venue = venue, title = Tag + "難忘的" + venue,
                    text = Tag + "那天她一直在笑。", callbackNode = "",
                });
            }
            foreach (string id in new[] { "first_talk", "shared_umbrella", "stuck_elevator", "her_birthday" })
                data.memories.memories.Add(new MemoryData
                {
                    id = id, kind = id == "her_birthday" ? "Day" : "Event", venue = "", title = Tag + id, text = Tag + "一件重要的事。", callbackNode = "",
                });
            if (nodePrefix.Length > 0)
                foreach (MemoryData m in data.memories.memories)
                    if (m.callbackNode.Length > 0) m.callbackNode = nodePrefix + m.callbackNode;

            Item(data, "cocoa_tin", "罐裝的可可粉", 1200, 2, Fits(("likes_hot_cocoa", 3)), "");
            Item(data, "drip_bags", "偏酸的濾掛咖啡", 1000, 2, Fits(("likes_sour_coffee", 2)), "");
            Item(data, "window_plant", "窗邊的小盆栽", 1500, 3, Fits(("likes_window_seat", 1)), "");
            Item(data, "fish_keychain", "魚的鑰匙圈", 800, 2, Fits(("likes_aquarium", 2)), "");
            Item(data, "jelly_postcards", "水母的明信片", 600, 3, Fits(("wish_jelly_exhibit", 2)), "");
            Item(data, "new_mug", "厚的馬克杯", 2200, 4, Fits(("wish_new_mug", 3)), "wish_new_mug");
            Item(data, "soft_scarf", "柔軟的圍巾", 4800, 5, Fits(("wish_scarf", 3)), "wish_scarf");
            Item(data, "sweater_pin", "毛衣顏色的胸針", 3000, 4, Fits(("sweater_color", 3)), "");
            Item(data, "paperback", "一本小說", 900, 3, Fits(("wish_bookstore_trip", 1)), "");
            Item(data, "bookmark", "書籤", 500, 2, Fits(), "");
            Item(data, "recipe_book", "簡單的食譜", 1400, 3, Fits(("bad_at_cooking", -1)), "");
            Item(data, "pasta_set", "拿坡里麵的醬料組", 1800, 3, Fits(("likes_napolitan", 2)), "");
            Item(data, "movie_ticket_holder", "電影票夾", 700, 3, Fits(("likes_uplifting_movies", 1)), "");
            Item(data, "noise_earplugs", "安靜的耳塞", 600, 2, Fits(("dislikes_crowds", 1)), "");
            Item(data, "sea_glass", "海玻璃的小瓶子", 1300, 4, Fits(("likes_sea_view", 2)), "");
            Item(data, "crane_plush", "夾到的玩偶", 0, 3, Fits(("good_at_crane_game", 1)), "", "arcade");
            Item(data, "perfume", "香水", 6800, 5, Fits(), "");
            Item(data, "watch", "手錶", 9800, 5, Fits(("dislikes_being_rushed", -2)), "");
            Item(data, "chocolate_box", "巧克力禮盒", 2500, 2, Fits(("likes_hot_cocoa", 1)), "");
            Item(data, "stuffed_shark", "鯊魚玩偶", 2000, 3, Fits(("likes_aquarium", 1)), "");

            data.calendar.days.Add(new CalendarDayData { id = "her_birthday", kind = "Birthday", week = 8, weekday = 3, venue = "", revealFact = "birthday", memory = "her_birthday", node = nodePrefix + "Day_her_birthday" });
            data.calendar.days.Add(new CalendarDayData { id = "jelly_exhibit", kind = "Exhibit", week = 6, weekday = 6, venue = "aquarium", revealFact = "", memory = "", node = nodePrefix + "Day_jelly_exhibit" });
            data.calendar.days.Add(new CalendarDayData { id = "premiere", kind = "Premiere", week = 9, weekday = 5, venue = "cinema", revealFact = "likes_uplifting_movies", memory = "", node = nodePrefix + "Day_premiere" });
            return data;
        }

        /// <summary>整套假資料整理成 StoryCatalog。</summary>
        public static StoryCatalog Catalog(string nodePrefix = NodePrefix) => new StoryCatalog(Build(nodePrefix));

        static List<FitData> Fits(params (string fact, int score)[] fits)
        {
            var list = new List<FitData>();
            foreach (var (fact, score) in fits) list.Add(new FitData { fact = fact, score = score });
            return list;
        }

        static List<MoodFitData> Moods(params (string mood, int score)[] moods)
        {
            var list = new List<MoodFitData>();
            foreach (var (mood, score) in moods) list.Add(new MoodFitData { mood = mood, score = score });
            return list;
        }

        static ActivityData Act(string id, string name, int cost, List<FitData> fit, string reveals)
        {
            return new ActivityData { id = id, name = Tag + name, cost = cost, fit = fit, reveals = reveals, node = string.Empty };
        }

        static void Venue(StoryContentData data, string nodePrefix, string id, string name, int cost, bool afterWork, bool saturday,
            List<FitData> fit, List<MoodFitData> moodFit, params ActivityData[] activities)
        {
            var venue = new VenueData { id = id, name = Tag + name, cost = cost, afterWork = afterWork, saturday = saturday, fit = fit, moodFit = moodFit };
            foreach (ActivityData a in activities)
            {
                a.node = $"{nodePrefix}Act_{id}_{a.id}";
                venue.activities.Add(a);
            }
            data.venues.venues.Add(venue);
        }

        static void Item(StoryContentData data, string id, string name, int price, int minStage, List<FitData> fit, string wishFact, string shop = "department_store")
        {
            data.items.items.Add(new ItemData
            {
                id = id, name = Tag + name, price = price, shop = shop, tags = new List<string> { "test" }, fit = fit, minStage = minStage, wishFact = wishFact,
            });
        }
    }
}
