using System.Collections.Generic;
using System.Linq;
using System.Text;
using Homebound.Core;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 【自動測試】第八批 W4-H（balance）：<see cref="RouteSim"/> 補上對話裡的東西（<see cref="World.Dialogue"/> 打開、流程 <see cref="World.Flow"/> 也打開時才有；
    /// 沒有打開時這裡什麼都不做，現有的測試照舊）。照 .yarn 的寫法（2026-12-10 的版本）：
    /// <list type="bullet">
    /// <item><b>事件留下的回憶和知道的事</b>：E1 撿到員工證（badge_returned）、E10／E4 第一次聊開（first_talk、知道 noticed_you_early）、
    /// E8 交換聯絡方式（exchanged_contacts、知道 neighborhood_cat）、E12 第一次約會（first_date）、E13 來你家（she_visited；茶）、
    /// E14 一日店長（bar_shift；手沖）、E9 告白（confession）。</item>
    /// <item><b>約會的事件（E12、E15–E18）裡「記得」的選項和她自己說出來的事</b>：照第幾次來（前三次各一段、之後照心情）用上、知道哪一件
    /// （<see cref="LegacyDateLines"/>）。每個選單的「記得」選項都排在第一個，所以每個選單選第一個的玩家也會選到。</item>
    /// <item><b>活動的節點裡「記得」的選項</b>：一個節點用上一件（<see cref="ActivityLines"/>）；拍貼機會自己拍一張（那次約會的照片回憶）。</item>
    /// <item><b>日曆上的日子</b>：水母特展（第 6 週，和她在水族館）、那部電影上映（第 10 週星期六，在電影院；要先知道）、她的生日
    /// （第 8 週星期三；要先知道；手上有禮物 → 遞給她、留下回憶；不知道 → 隔天她淡淡地提一句，你就知道了）。</item>
    /// <item><b>拍照</b>（<see cref="Bot.Photos"/>）：每次約會都問她（她累、壓力大時說不要 → 好好接受）、只有她提議時答應、從不拍。
    /// 一次約會的照片合成一筆回憶（<c>photo_d天_去處</c>）。</item>
    /// <item><b>想做的事錢不夠</b>（<see cref="Shortfalls"/>）：機器人想去的去處、想買的禮物、想做的活動錢不夠，或到了去處付不出來（她請客）。
    /// 只記下來，不改變任何結果。</item>
    /// </list>
    /// 對話改了，這裡的表也要跟著改（和 <see cref="DateRelate"/> 那些常數一樣）。
    /// </summary>
    public sealed partial class RouteSim
    {
        /// <summary>想做的事錢不夠：哪一天、什麼事。</summary>
        public readonly List<(int day, string what)> Shortfalls = new List<(int day, string what)>();
        /// <summary>照片的回憶幾筆、問了幾次、她說不要幾次；日曆上的日子留下幾筆回憶；對話裡的「記得」用上了幾次（有算到的）。</summary>
        public int PhotoMemories;
        public int PhotoAsks;
        public int PhotoRefused;
        public int CalendarMemories;
        public int DialogueUses;

        static readonly EventDefinition PhotoEvent = new EventDefinition { id = "E_photo_request", minimumStage = RelationshipStage.Recognized };

        bool Talking => W.Dialogue && W.Flow && Story.Catalog.HasStoryLayer;

        /// <summary>機器人記下一件「想做、但錢不夠」的事（World.Dialogue 打開時才記）。</summary>
        public void NoteShortfall(int day, string what)
        {
            if (W.Dialogue) Shortfalls.Add((day, what ?? string.Empty));
        }

        /// <summary>有幾個星期碰過「想做的事錢不夠」。</summary>
        public int ShortfallWeeks => Shortfalls.Select(s => s.day / 7 + 1).Distinct().Count();

        /// <summary>去處的選單：機器人不管錢、最想去的那一個付不起，就記一筆。</summary>
        void NoteVenueShortfall(List<string> wanted, List<string> affordable, int day)
        {
            if (!W.Dialogue || wanted.Count == 0 || wanted.All(affordable.Contains)) return;
            string choice = Player.ChooseVenue(this, wanted);
            if (!string.IsNullOrEmpty(choice) && !affordable.Contains(choice)) NoteShortfall(day, "去處：" + choice);
        }

        void NoteSaturdayShortfall(List<string> wanted, List<string> affordable, int day)
        {
            if (!W.Dialogue || wanted.Count == 0 || wanted.All(affordable.Contains)) return;
            string choice = Player.ChooseSaturdayVenue(this, wanted);
            if (!string.IsNullOrEmpty(choice) && !affordable.Contains(choice)) NoteShortfall(day, "星期六：" + choice);
        }

        // ---- 事件（.yarn 裡的 <<memory>>、<<learn>>、<<use>>）----

        void Remember(string fact, int day)
        {
            if (Story.Knows(fact) && Story.Use(fact, day).Outcome == UseOutcome.Counted) DialogueUses++;
        }

        void Hear(string fact, int day) => Story.Learn(fact, day, LearnWays.Event);

        /// <summary>E10／E4 第一次聊開：「其實我早就發現了」→ noticed_you_early；回憶 first_talk。</summary>
        void DialogueFirstTalk(int day)
        {
            if (!Talking) return;
            Hear("noticed_you_early", day);
            Story.AddMemory("first_talk", day);
        }

        /// <summary>E1 撿到員工證：回憶 badge_returned。</summary>
        void DialogueBadge(int day)
        {
            if (Talking) Story.AddMemory("badge_returned", day);
        }

        /// <summary>E8 交換聯絡方式：大頭貼是巷口的橘貓（neighborhood_cat）；回憶 exchanged_contacts。</summary>
        void DialogueContacts(int day)
        {
            if (!Talking) return;
            Hear("neighborhood_cat", day);
            Story.AddMemory("exchanged_contacts", day);
        }

        /// <summary>E13 來你家：知道她家種茶就「記得」，不知道她自己說；回憶 she_visited。</summary>
        void DialogueVisit(int day)
        {
            if (!Talking) return;
            if (Story.Knows("hometown_tea")) Remember("hometown_tea", day);
            else Hear("hometown_tea", day);
            Story.AddMemory("she_visited", day);
        }

        /// <summary>E14 一日店長（煮了至少一杯）：回憶 bar_shift；知道她想學手沖就「記得」，會多問一句的玩家問了就知道。</summary>
        void DialogueBarShift(int day)
        {
            if (!Talking) return;
            Story.AddMemory("bar_shift", day);
            if (Story.Knows("wants_pour_over")) Remember("wants_pour_over", day);
            else if (Player.AsksFollowUps) Hear("wants_pour_over", day);
        }

        void DialogueConfessed(int day)
        {
            if (Talking) Story.AddMemory("confession", day);
        }

        // ---- 約會的事件（E12、E15–E18）：照第幾次來 ----

        /// <summary>
        /// 約會的事件裡的那一段（坐下、聊完話題之後）：照這是第幾次來這個去處（前三次各一段，之後照心情），用上「記得」的那一件、或她自己說出來的事。
        /// 照 E12_CafeDate、E15_ParkDate（沒買飲料的那條路）、E16_AquariumDate、E17_RestaurantDate、E18_CinemaDate 的寫法。
        /// </summary>
        void DialogueLegacyDate(string venue, int day)
        {
            if (!Talking) return;
            int visit = 1 + Story.Dates.Count(d => d.venue == venue);
            Mood mood = Her.mood;
            bool low = mood == Mood.Tired || mood == Mood.Stressed;
            bool saturday = StoryState.IsSaturday(day);
            switch (venue)
            {
                case "cafe":
                    if (visit == 1)
                    {
                        Story.AddMemory("first_date", day);
                        Remember("noticed_you_early", day);
                    }
                    else if (visit == 2)
                    {
                        if (Story.Knows("project_rejected")) Remember("project_rejected", day);
                        else
                        {
                            Hear("project_rejected", day);
                            Remember("works_product_planning", day);
                        }
                    }
                    else if (visit == 3) Remember("likes_window_seat", day);
                    else Remember(low ? "cocoa_first_winter" : "coffee_videos", day);
                    break;
                case "park":
                    Remember("cocoa_first_winter", day); // 沒買飲料：她提起那台販賣機
                    if (visit == 1) { if (!saturday) Remember("likes_lit_windows", day); }
                    else if (visit == 2) Remember("dislikes_noisy_crowds", day);
                    else if (visit == 3) Remember("counts_stations", day);
                    else if (low) Remember("easy_silence", day);
                    else if (!saturday) Remember("likes_lit_windows", day);
                    break;
                case "aquarium":
                    Remember(visit <= 2 ? "shark_keychain" : visit == 3 ? "wants_jelly_exhibit" : "likes_aquarium", day);
                    break;
                case "restaurant":
                    if (visit == 1) Remember("bad_at_cooking", day);
                    else if (visit == 2)
                    {
                        if (Story.Knows("bad_at_cooking")) Remember("bad_at_cooking", day);
                        else Hear("bad_at_cooking", day);
                    }
                    else if (visit == 3)
                    {
                        Hear("likes_napolitan", day);
                        if (Story.Knows("napolitan_old_shop")) Remember("napolitan_old_shop", day);
                        else Hear("napolitan_old_shop", day);
                    }
                    else if (Story.Knows("napolitan_old_shop")) Remember("napolitan_old_shop", day);
                    else if (low) Remember("dislikes_noisy_crowds", day);
                    break;
                case "cinema":
                    if (visit == 1)
                    {
                        Remember("afraid_of_small_spaces", day);
                        Hear("likes_gentle_films", day);
                    }
                    else if (visit == 2) Remember("project_rejected", day);
                    else if (visit == 3)
                    {
                        if (Story.Knows("favorite_sweater")) Remember("favorite_sweater", day);
                        else Hear("favorite_sweater", day);
                    }
                    else Remember("sensitive_to_cold", day);
                    break;
            }
        }

        /// <summary>
        /// 活動的節點（Activities.yarn）裡「記得」的選項：一件一個選單（早期的幾個節點有兩個選單、各有一個「記得」；百貨以後的節點一個節點一個）。
        /// 知道的就用上（「記得」的選項排在第一個）。
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string[]> ActivityLines = new Dictionary<string, string[]>
        {
            { "order_for_her", new[] { "likes_hot_cocoa", "moved_alone" } },
            { "barista_for_her", new[] { "likes_bright_coffee", "coffee_videos" } },
            { "stroll", new[] { "likes_lit_windows" } },
            { "bench", new[] { "sensitive_to_cold", "easy_silence" } },
            { "big_tank", new[] { "likes_aquarium", "easy_silence" } },
            { "jelly_hall", new[] { "wants_jelly_exhibit", "wants_jelly_nightlight" } },
            { "choose_dishes", new[] { "likes_napolitan" } },
            { "pick_film", new[] { "likes_gentle_films" } },
            { "gift_corner", new[] { "first_product_shelf" } },
            { "book_corner", new[] { "likes_bookstore_corner" } },
            { "sweets_counter", new[] { "friday_pudding" } },
            { "crane_game", new[] { "shark_keychain" } },
            { "rhythm_game", new[] { "dislikes_noisy_crowds" } },
            { "photo_booth", new[] { "afraid_of_small_spaces" } },
            { "boardwalk", new[] { "hometown_tea" } },
            { "sunset", new[] { "wants_sunset_sea" } },
            { "shells", new[] { "likes_window_seat" } },
            { "trail", new[] { "never_a_bother" } },
            { "lookout", new[] { "wish_place_to_return" } },
            { "pavilion", new[] { "bad_at_cooking" } },
            { "ferris_wheel", new[] { "likes_dusk_ferris_wheel" } },
            { "shooting_stall", new[] { "dislikes_thrill_rides" } },
            { "crepe_stand", new[] { "sensitive_to_cold" } },
        };

        /// <summary>做了這件事：節點裡「記得」的選項（知道的都用上）；拍貼機自己拍一張（這次約會的照片回憶）。</summary>
        void DialogueActivity(string venue, string activityId, int day)
        {
            if (!Talking || activityId == null) return;
            if (ActivityLines.TryGetValue(activityId, out string[] facts))
            {
                bool firstVisit = !Story.Visited(venue);
                foreach (string fact in facts)
                {
                    if (fact == "moved_alone" && firstVisit) continue; // 「你在這個城市，也有常去的店了」第二次以後才有
                    if (!Story.Knows(fact)) continue;
                    // 「星期五的布丁——今天買升級版的？」要多付 450（can_afford 擋住）
                    if (fact == "friday_pudding" && !Story.TrySpend(day, 450, "甜點櫃：升級版的布丁")) continue;
                    Remember(fact, day);
                }
            }
            if (activityId == "photo_booth") AddPhoto(venue, day, null);
        }

        // ---- 日曆上的日子 ----

        static string PlayedFlag(string node) => "flow_day_" + node;

        bool HerFlag(string flag) => State.Relationships.HasFlag(CharacterIds.Heroine, flag);

        void SetHerFlag(string flag) => State.Relationships.SetFlag(CharacterIds.Heroine, flag);

        /// <summary>約會的去處：今天是那個去處的日子（特展、上映），而且你知道有這回事 → 那一段（用上、留下回憶；一輪只跑一次）。</summary>
        void DialogueCalendarAtDate(string venue, int day, List<string> events)
        {
            if (!Talking) return;
            foreach (CalendarDayInfo d in Story.CalendarOn(day))
            {
                if (d.Kind == CalendarKind.Birthday || d.Venue != venue || !Story.KnowsAbout(d) || HerFlag(PlayedFlag(d.Node))) continue;
                SetHerFlag(PlayedFlag(d.Node));
                if (d.Kind == CalendarKind.Exhibit) Remember("wants_jelly_exhibit", day);
                else if (d.Kind == CalendarKind.Premiere) Remember("wants_dusk_film", day);
                if (Story.AddMemory(d.Memory, day))
                {
                    CalendarMemories++;
                    events.Add("日子 " + d.Id);
                }
            }
        }

        /// <summary>
        /// 她的生日（CommuteLoop.Calendar）：你知道、那天遇到她 → 機器人準備的禮物（<see cref="Bot.BirthdayGift"/>）遞給她、留下回憶；
        /// 沒準備就只說生日快樂。你不知道 → 那天什麼都沒有，隔天遇到她時她淡淡地提一句（你就知道了）。
        /// </summary>
        void DialogueBirthday(int day, bool present, List<string> events)
        {
            if (!Talking || !present) return;
            foreach (CalendarDayInfo d in Story.Catalog.Days)
            {
                if (d.Kind != CalendarKind.Birthday) continue;
                if (d.DayIndex == day && Story.KnowsAbout(d) && !HerFlag(PlayedFlag(d.Node)))
                {
                    SetHerFlag(PlayedFlag(d.Node));
                    string want = Player.BirthdayGift(this);
                    if (!string.IsNullOrEmpty(want) && Story.HeldGift.Length == 0 && !Story.Buy(want, day)) NoteShortfall(day, "生日的禮物：" + want);
                    Remember("birthday", day);
                    string held = Story.HeldGift;
                    if (held.Length == 0) continue;
                    // Day_her_birthday_gift：她說過想要的那三樣各有一段「記得」
                    if (held == "mustard_scarf") Remember("wants_matching_scarf", day);
                    else if (held == "jelly_nightlight") Remember("wants_jelly_nightlight", day);
                    else if (held == "pour_over_kit") Remember("wants_pour_over", day);
                    if (Story.AddMemory(d.Memory, day))
                    {
                        CalendarMemories++;
                        events.Add("她的生日");
                    }
                    if (Story.GiveGift(held, day).Outcome == GiftOutcome.Accepted) GiftsGiven++;
                }
                else if (d.DayIndex + 1 == day && !Story.KnowsAbout(d) && !HerFlag(PlayedFlag("Day_her_birthday_after")))
                {
                    SetHerFlag(PlayedFlag("Day_her_birthday_after"));
                    if (!string.IsNullOrEmpty(d.RevealFact)) Hear(d.RevealFact, day);
                }
            }
        }

        // ---- 拍照 ----

        public static string PhotoMemoryId(int day, string venue) => $"photo_d{day}_{venue}";

        bool VenuePhotographed(string venue)
        {
            foreach (MemoryRecord m in Story.Memories)
                if (m.kind == MemoryKind.Photo.ToString() && m.venue == venue) return true;
            return false;
        }

        void AddPhoto(string venue, int day, List<string> events)
        {
            if (Story.AddGeneratedMemory(PhotoMemoryId(day, venue), MemoryKind.Photo, day, venue, $"在{venue}拍的照片", "【自動測試】"))
            {
                PhotoMemories++;
                events?.Add("拍照");
            }
        }

        /// <summary>
        /// 約會結束之前拍照（PhotoMode）：每次都問的玩家問她（朋友以上才問得出口；她答應的門檻照同意請求 take_photo；被拒絕就好好接受）；
        /// 只在她提議時答應的玩家——她心情好、曖昧以上、這個去處還沒拍過，而且是約會的事件（舊的五個去處）剛結束時她才提。
        /// </summary>
        void DialoguePhoto(string venue, int day, bool afterDateEvent, List<string> events)
        {
            if (!Talking || Story.HasMemory(PhotoMemoryId(day, venue))) return;
            PhotoHabit habit = Player.Photos;
            if (habit == PhotoHabit.Never) return;
            RelationshipState her = Her;
            if (habit == PhotoHabit.WhenSheOffers && (!afterDateEvent || her.mood != Mood.Happy || her.stage < RelationshipStage.Dating || VenuePhotographed(venue))) return;
            bool granted = false;
            EventSession s = State.BeginEvent(PhotoEvent, day);
            if (habit == PhotoHabit.EveryDate)
            {
                if (s.CanAsk("take_photo"))
                {
                    PhotoAsks++;
                    if (s.Ask("take_photo").IsAccepted) granted = true;
                    else
                    {
                        PhotoRefused++;
                        s.RespectLastRefusal();
                    }
                }
            }
            else
            {
                ConsentOffer offer = s.Offer("take_photo");
                if (offer != null) granted = s.Answer(offer, true).IsAccepted;
            }
            s.End();
            if (granted) AddPhoto(venue, day, events);
        }

        // ---- 結果 ----

        /// <summary>一天結束時的樣子（調數字時拿來算「條件訂成多少，會在第幾週到」）。</summary>
        public struct DaySnapshot
        {
            public int Day, Stage, Familiarity, Affection, GiftAffection, Trust, Known, Deep, Memories, MilestoneMemories, Photos, Unforgettable, Venues, Dates, Money;
            public Mood Mood;
            /// <summary>今天有約會（約會之後會送她到路口：告白只在那裡）。</summary>
            public bool DateToday;
        }

        /// <summary>每一天結束時的樣子（World.Dialogue 打開時才記）。</summary>
        public readonly List<DaySnapshot> Snapshots = new List<DaySnapshot>();

        void DialogueEndOfDay(int day)
        {
            if (!Talking) return;
            RelationshipState her = Her;
            Snapshots.Add(new DaySnapshot
            {
                Day = day,
                Stage = (int)her.stage,
                Familiarity = her.familiarity,
                Affection = her.affection,
                GiftAffection = her.giftAffection,
                Trust = her.trust,
                Mood = her.mood,
                Known = Story.KnownCount,
                Deep = Story.KnownDeepCount,
                Memories = Story.MemoryCount,
                MilestoneMemories = Story.MilestoneMemoryCount,
                Photos = Story.CountMemories(MemoryKind.Photo),
                Unforgettable = Story.CountMemories(MemoryKind.Unforgettable),
                Venues = Story.VenuesVisited,
                Dates = DatesHad,
                Money = Story.Money,
                DateToday = Story.Dates.Any(d => d.day == day),
            });
        }

        /// <summary>每個星期的收入和支出（從收支的紀錄算；第 1 週在索引 1）。</summary>
        public (int income, int spent)[] Weekly(int weeks = 12)
        {
            var table = new (int income, int spent)[weeks + 1];
            foreach (MoneyRecord r in Story.Ledger)
            {
                int w = r.day / 7 + 1;
                if (w < 1 || w > weeks) continue;
                if (r.amount > 0) table[w].income += r.amount;
                else table[w].spent -= r.amount;
            }
            return table;
        }

        string DialogueSummary()
        {
            var sb = new StringBuilder();
            sb.Append($"第八批 W4-H：對話裡用上 {DialogueUses} 次；照片的回憶 {PhotoMemories} 筆（問了 {PhotoAsks} 次、她說不要 {PhotoRefused} 次）；日子的回憶 {CalendarMemories} 筆；");
            sb.Append($"想做的事錢不夠 {Shortfalls.Count} 次、{ShortfallWeeks} 個星期");
            if (Shortfalls.Count > 0) sb.Append("（" + string.Join("、", Shortfalls.Take(8).Select(s => $"第 {s.day + 1} 天 {s.what}")) + (Shortfalls.Count > 8 ? "…" : "") + "）");
            return sb.ToString();
        }
    }
}
