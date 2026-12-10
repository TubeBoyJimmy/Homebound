using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>她每天在做的那一件小事在哪裡看得到。</summary>
    public enum DailyPlace { Platform, Train }

    /// <summary>她在做的小事的樣子（Runtime 照這個擺小道具、讓她看向某個地方）。</summary>
    public enum HabitPose
    {
        /// <summary>兩隻手捧著一罐熱可可。</summary>
        HoldCan,
        /// <summary>兩隻手在胸前搓著（沒有拿東西）。</summary>
        RubHands,
        /// <summary>拿出鑰匙看了一眼（褪色的小鯊魚鑰匙圈）。</summary>
        Keys,
        /// <summary>看著月台上的一張海報。</summary>
        Poster,
        /// <summary>看著車窗外。</summary>
        Window,
        /// <summary>看著車門上方的路線圖，嘴唇輕輕在動。</summary>
        RouteMap,
        /// <summary>兩隻手拿著一本文庫本，低頭在看。</summary>
        Book,
    }

    /// <summary>她的一件「小事」：觀察到會知道哪一件她的事、在哪裡、什麼樣子、要先知道什麼。</summary>
    public sealed class HabitInfo
    {
        /// <summary>觀察到會知道的那件事（facts.json 的 id，learn 要有 observe）。</summary>
        public string FactId;
        public DailyPlace Place;
        public HabitPose Pose;
        /// <summary>她看的那一張海報（<see cref="DailyLife.PosterJelly"/>…）；不是看海報是空字串。</summary>
        public string Poster = string.Empty;
        /// <summary>要先知道哪些事，這件小事才看得懂（例如圍巾要先知道那件毛衣）。</summary>
        public IReadOnlyList<string> Requires = Array.Empty<string>();
    }

    /// <summary>
    /// 日常的小事（第八批 W4-A daily；DESIGN「第八批」第三節第 6 點）：讓沒有約會的那四十幾天每天不一樣。規則都在這裡（純 C#），數字在 <see cref="StoryRules"/>。
    /// <list type="bullet">
    /// <item><b>她每天在做的一件小事</b>（<see cref="HabitToday"/>）：從還不知道、這個階段看得懂、現在合理（海報貼著）的裡面照種子和日期挑一件；
    /// 都知道了就從知道的裡面挑（只是讓每天不一樣，不再知道新的事）。只有資料裡標了 observe、而且不是深的事才會被觀察到。</item>
    /// <item><b>日子</b>：雨天（每兩週一到兩天）、列車誤點（每兩週一天）——都是平日、照種子固定；開頭兩天沒有。
    /// 她會不會睡著（累、坐著的日子）、她今天很糟會不會表現在月台上（壓力大的日子）、平常的晚上她會不會傳訊息，也照種子和日期固定（同一天重來一樣）。</item>
    /// <item><b>海報</b>：水母特展的海報在特展前三週貼出來、到特展結束；那部電影的海報在上映前三週；冬裝的圍巾廣告從第 8 週到期限。照日曆的資料算（沒有日曆就沒有特展和電影的海報）。</item>
    /// </list>
    /// 沒有「她的事」的資料時，Runtime 一律不用這裡的東西（行為和以前完全一樣）。
    /// </summary>
    public static class DailyLife
    {
        /// <summary>海報：水母特展、她在等的那部電影、冬裝的圍巾廣告。</summary>
        public const string PosterJelly = "jelly_exhibit";
        public const string PosterDuskFilm = "dusk_film";
        public const string PosterScarf = "winter_scarf";

        /// <summary>她在車上偶爾在看的文庫本（第 6 點）：觀察到會知道的那件事。</summary>
        public const string BookFact = "reads_paperbacks";

        /// <summary>海報在特展（上映）前幾天就貼出來。</summary>
        public const int PosterLeadDays = 21;
        /// <summary>冬裝廣告從第幾週開始貼（到期限）。小傳：第 8 週是第一個要穿毛衣的禮拜。</summary>
        public const int ScarfAdFromWeek = 8;
        /// <summary>開頭幾天沒有雨、沒有誤點（第一天在學怎麼玩）。</summary>
        public const int FirstSpecialDay = 2;

        /// <summary>她的小事（觀察得到的九件她的事＋她在看的書）。順序沒有意思：每天照種子挑。</summary>
        public static readonly IReadOnlyList<HabitInfo> Habits = new[]
        {
            new HabitInfo { FactId = "likes_hot_cocoa", Place = DailyPlace.Platform, Pose = HabitPose.HoldCan },
            new HabitInfo { FactId = "sensitive_to_cold", Place = DailyPlace.Platform, Pose = HabitPose.RubHands },
            new HabitInfo { FactId = "shark_keychain", Place = DailyPlace.Platform, Pose = HabitPose.Keys },
            new HabitInfo { FactId = "wants_jelly_exhibit", Place = DailyPlace.Platform, Pose = HabitPose.Poster, Poster = PosterJelly },
            new HabitInfo { FactId = "wants_dusk_film", Place = DailyPlace.Platform, Pose = HabitPose.Poster, Poster = PosterDuskFilm },
            new HabitInfo { FactId = "wants_matching_scarf", Place = DailyPlace.Platform, Pose = HabitPose.Poster, Poster = PosterScarf, Requires = new[] { "favorite_sweater" } },
            new HabitInfo { FactId = "likes_window_seat", Place = DailyPlace.Train, Pose = HabitPose.Window },
            new HabitInfo { FactId = "likes_lit_windows", Place = DailyPlace.Train, Pose = HabitPose.Window },
            new HabitInfo { FactId = "counts_stations", Place = DailyPlace.Train, Pose = HabitPose.RouteMap },
            new HabitInfo { FactId = BookFact, Place = DailyPlace.Train, Pose = HabitPose.Book },
        };

        public static HabitInfo Habit(string factId)
        {
            foreach (HabitInfo h in Habits)
                if (h.FactId == factId) return h;
            return null;
        }

        public static bool IsWeekday(int day) => day >= 0 && GameClock.WeekdayOf(day) < Weekday.Saturday;

        // ---- 她今天在做的小事 ----

        /// <summary>
        /// 這一件小事現在看不看得到：資料裡有那件事、可以觀察（observe、不是深的事）、關係到了那件事的階段、要先知道的都知道、海報（有的話）貼著。
        /// 不看知不知道（知道的照樣會做，只是不會再知道新的事）。
        /// </summary>
        public static bool Possible(HabitInfo habit, int day, StoryState story, RelationshipStage stage)
        {
            if (habit == null || story == null) return false;
            FactInfo fact = story.Catalog.Fact(habit.FactId);
            if (fact == null || !fact.CanLearnBy(LearnWays.Observe) || fact.IsDeep) return false;
            if (stage < fact.MinStage) return false;
            foreach (string required in habit.Requires)
                if (!story.Knows(required)) return false;
            return habit.Poster.Length == 0 || PosterUp(habit.Poster, day, story.Catalog);
        }

        /// <summary>
        /// 她今天在做的那一件小事（照種子和日期固定）：還不知道的優先；都知道了就從知道的裡面挑（只是讓每天不一樣）。
        /// 沒有可以做的（沒有資料、認得臉的時候）是 null。只在一天開始時算一次：同一天裡知道了別的事，也不會換成別件。
        /// </summary>
        public static HabitInfo HabitToday(int seed, int day, StoryState story, RelationshipStage stage)
        {
            if (story == null || !story.Catalog.HasStoryLayer) return null;
            var fresh = new List<HabitInfo>();
            var known = new List<HabitInfo>();
            foreach (HabitInfo h in Habits)
            {
                if (!Possible(h, day, story, stage)) continue;
                (story.Knows(h.FactId) ? known : fresh).Add(h);
            }
            var rng = DeterministicRandom.For(seed, day, "daily:habit");
            if (fresh.Count > 0) return fresh[rng.NextInt(0, fresh.Count)];
            if (known.Count > 0) return known[rng.NextInt(0, known.Count)];
            return null;
        }

        // ---- 海報 ----

        /// <summary>這一天，這張海報有沒有貼著（照日曆的資料；冬裝的圍巾廣告照週數）。</summary>
        public static bool PosterUp(string poster, int day, StoryCatalog catalog)
        {
            switch (poster)
            {
                case PosterJelly: return InWindow(catalog, CalendarKind.Exhibit, day);
                case PosterDuskFilm: return InWindow(catalog, CalendarKind.Premiere, day);
                case PosterScarf: return day >= (ScarfAdFromWeek - 1) * 7 && catalog != null && catalog.HasStoryLayer;
                default: return false;
            }
        }

        /// <summary>這一天月台上貼著哪些海報。</summary>
        public static List<string> PostersOn(int day, StoryCatalog catalog)
        {
            var list = new List<string>();
            foreach (string p in new[] { PosterJelly, PosterDuskFilm, PosterScarf })
                if (PosterUp(p, day, catalog)) list.Add(p);
            return list;
        }

        static bool InWindow(StoryCatalog catalog, CalendarKind kind, int day)
        {
            if (catalog == null) return false;
            int first = int.MaxValue, last = int.MinValue;
            foreach (CalendarDayInfo d in catalog.Days)
            {
                if (d.Kind != kind) continue;
                first = Math.Min(first, d.DayIndex);
                last = Math.Max(last, d.DayIndex);
            }
            return first != int.MaxValue && day >= first - PosterLeadDays && day <= last;
        }

        // ---- 日子：雨天、誤點 ----

        /// <summary>兩週裡的平日（從那兩週的星期一算起的第幾天）。</summary>
        static readonly int[] FortnightWeekdays = { 0, 1, 2, 3, 4, 7, 8, 9, 10, 11 };

        static List<int> PickInFortnight(int seed, int block, string purpose, int count, ICollection<int> avoid)
        {
            var days = new List<int>();
            foreach (int offset in FortnightWeekdays)
            {
                int d = block * 14 + offset;
                if (d < FirstSpecialDay || (avoid != null && avoid.Contains(d))) continue;
                days.Add(d);
            }
            var rng = DeterministicRandom.For(seed, block, "daily:" + purpose);
            var picked = new List<int>();
            for (int i = 0; i < count && days.Count > 0; i++)
            {
                int k = rng.NextInt(0, days.Count);
                picked.Add(days[k]);
                days.RemoveAt(k);
            }
            picked.Sort();
            return picked;
        }

        /// <summary>這兩週（第 block 個兩週，從第 0 天算）的雨天：每兩週 <see cref="StoryRules.rainPerFortnightMin"/>–<see cref="StoryRules.rainPerFortnightMax"/> 天，平日。</summary>
        public static List<int> RainDays(int seed, int block, StoryRules rules)
        {
            rules = rules ?? new StoryRules();
            int min = Math.Max(0, rules.rainPerFortnightMin);
            int max = Math.Max(min, rules.rainPerFortnightMax);
            int count = min + DeterministicRandom.For(seed, block, "daily:rain_count").NextInt(0, max - min + 1);
            return PickInFortnight(seed, block, "rain", count, null);
        }

        public static bool IsRainy(int seed, int day, StoryRules rules) => IsWeekday(day) && day >= 0 && RainDays(seed, day / 14, rules).Contains(day);

        /// <summary>這兩週誤點的那一天（不和雨天同一天）；沒有是 -1。</summary>
        public static int DelayDay(int seed, int block, StoryRules rules)
        {
            rules = rules ?? new StoryRules();
            if (rules.delaysPerFortnight <= 0) return -1;
            List<int> picked = PickInFortnight(seed, block, "delay", 1, RainDays(seed, block, rules));
            return picked.Count > 0 ? picked[0] : -1;
        }

        /// <summary>這一天的電車晚幾分鐘（不誤點是 0）。</summary>
        public static int DelayMinutes(int seed, int day, StoryRules rules)
        {
            rules = rules ?? new StoryRules();
            return day >= 0 && IsWeekday(day) && DelayDay(seed, day / 14, rules) == day ? Math.Max(0, rules.delayMinutes) : 0;
        }

        // ---- 這一天會不會（照種子和日期固定）----

        /// <summary>雨天：傘在她手上（你沒帶）還是在你手上。三次裡大約一次是她有傘。</summary>
        public static bool SheHasUmbrella(int seed, int day) => DeterministicRandom.For(seed, day, "daily:umbrella").Chance(1.0 / 3.0);

        /// <summary>她累、坐著的日子，會不會在車上睡著。</summary>
        public static bool Dozes(int seed, int day, StoryRules rules) => DeterministicRandom.For(seed, day, "daily:doze").Chance((rules ?? new StoryRules()).dozeChance);

        /// <summary>她壓力大的日子，「今天很糟」會不會表現在月台上。</summary>
        public static bool BadDayShows(int seed, int day, StoryRules rules) => DeterministicRandom.For(seed, day, "daily:bad_day").Chance((rules ?? new StoryRules()).badDayChance);

        /// <summary>什麼特別的事都沒有的晚上，她會不會傳一則訊息（朋友以上）。</summary>
        public static bool PlainNightMessage(int seed, int day, StoryRules rules) => DeterministicRandom.For(seed, day, "daily:night").Chance((rules ?? new StoryRules()).plainNightMessageChance);

        /// <summary>同一種東西有好幾種寫法時挑哪一種（照日子，同一天一樣）。</summary>
        public static int Variant(int seed, int day, string purpose, int count) =>
            count <= 1 ? 0 : DeterministicRandom.For(seed, day, "daily:variant:" + purpose).NextInt(0, count);
    }
}
