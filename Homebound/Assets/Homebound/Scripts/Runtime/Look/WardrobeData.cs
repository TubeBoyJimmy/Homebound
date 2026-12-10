using System;
using System.Collections.Generic;
using Homebound.Core;

namespace Homebound.Runtime.Look
{
    /// <summary>衣櫃的兩個場合（照遊戲時鐘的星期幾）。</summary>
    public enum WardrobeOccasion
    {
        /// <summary>平日：星期一到五（通勤、下班後的約會、她來你家）。</summary>
        Weekday = 0,
        /// <summary>假日：星期六（星期日不玩；萬一遇到也當假日）。</summary>
        Holiday = 1,
    }

    /// <summary>一套服裝在衣櫃裡的勾選：平日穿、假日穿。outfitId 是 approved.json 的 id，空字串是原本的套裝。</summary>
    [Serializable]
    public sealed class WardrobeSlot
    {
        public string outfitId = "";
        public bool weekday;
        public bool holiday;

        public bool For(WardrobeOccasion occasion) => occasion == WardrobeOccasion.Holiday ? holiday : weekday;

        public WardrobeSlot Clone() => new WardrobeSlot { outfitId = outfitId ?? "", weekday = weekday, holiday = holiday };
    }

    /// <summary>
    /// 今天穿哪一套（固定下來的那一天）：玩家按「今天改穿這一套」（chosen），或她那一天第一次出現時照輪替固定下來（同一天從頭到尾是同一套，
    /// 中途改了勾選也不會換；改了的勾選從下一個那種日子開始算）。只在同一天、同一個存檔的種子時有用。
    /// </summary>
    [Serializable]
    public sealed class WardrobeToday
    {
        /// <summary>第幾天（-1：沒有）。通勤時是出發那天（末班車過了午夜也不變）。</summary>
        public int day = -1;
        /// <summary>那個存檔的種子（開了新遊戲、讀了別的存檔就不算）。</summary>
        public int seed;
        /// <summary>穿哪一套（approved.json 的 id；空字串是原本的套裝）。</summary>
        public string outfitId = "";
        /// <summary>true：玩家自己按了「今天改穿這一套」；false：她第一次出現時照勾選和輪替固定下來的。</summary>
        public bool chosen;

        public bool AppliesTo(int today, int saveSeed) => day >= 0 && day == today && seed == saveSeed;

        public WardrobeToday Clone() => new WardrobeToday { day = day, seed = seed, outfitId = outfitId ?? "", chosen = chosen };
    }

    /// <summary>
    /// 她的衣櫃（第八批 W4-G，2026-12-10）：每一套服裝平日穿不穿、假日穿不穿，和今天固定下來的那一套。存在造型的小檔（<see cref="LookBook.wardrobe"/>）。
    /// <para>預設（什麼都沒設定過）：只有原本的套裝，平日、假日都穿（和以前一樣）。沒有寫到的服裝＝兩個都沒勾。</para>
    /// </summary>
    [Serializable]
    public sealed class WardrobeData
    {
        /// <summary>原本的套裝（角色定義檔的模型）的 id。</summary>
        public const string Original = "";

        /// <summary>寫下來的勾選（沒有寫到的照預設：原本的套裝兩個都勾，其他兩個都不勾）。</summary>
        public List<WardrobeSlot> slots = new List<WardrobeSlot>();
        public WardrobeToday today = new WardrobeToday();

        static string Key(string outfitId) => (outfitId ?? string.Empty).Trim();

        public WardrobeSlot Find(string outfitId)
        {
            string key = Key(outfitId);
            foreach (WardrobeSlot s in slots)
                if (s != null && string.Equals(Key(s.outfitId), key, StringComparison.OrdinalIgnoreCase)) return s;
            return null;
        }

        /// <summary>這一套在這個場合穿不穿。</summary>
        public bool Wears(string outfitId, WardrobeOccasion occasion)
        {
            WardrobeSlot s = Find(outfitId);
            if (s != null) return s.For(occasion);
            return Key(outfitId).Length == 0; // 預設：只有原本的套裝，兩個場合都穿
        }

        /// <summary>勾或取消一個場合（不檢查「每個場合至少一套」：那是畫面的規則，見 <see cref="CanUncheck"/>）。</summary>
        public void Set(string outfitId, WardrobeOccasion occasion, bool on)
        {
            string key = Key(outfitId);
            WardrobeSlot s = Find(key);
            if (s == null)
            {
                s = new WardrobeSlot { outfitId = key, weekday = Wears(key, WardrobeOccasion.Weekday), holiday = Wears(key, WardrobeOccasion.Holiday) };
                slots.Add(s);
            }
            if (occasion == WardrobeOccasion.Holiday) s.holiday = on;
            else s.weekday = on;
            Tidy();
        }

        /// <summary>這個場合勾了的服裝（照 listed 的順序；listed 是畫面上列出來的：原本的套裝＋採用的每一套）。</summary>
        public List<string> Checked(WardrobeOccasion occasion, IEnumerable<string> listed)
        {
            var list = new List<string>();
            foreach (string id in listed)
                if (Wears(id, occasion) && !list.Contains(Key(id))) list.Add(Key(id));
            return list;
        }

        /// <summary>取消這一個勾之後，這個場合在 listed 裡還有沒有至少一套（最後一個勾不能取消）。</summary>
        public bool CanUncheck(string outfitId, WardrobeOccasion occasion, IEnumerable<string> listed)
        {
            string key = Key(outfitId);
            foreach (string id in listed)
                if (!string.Equals(Key(id), key, StringComparison.OrdinalIgnoreCase) && Wears(id, occasion)) return true;
            return false;
        }

        /// <summary>勾選是不是和預設一樣（只有原本的套裝，兩個場合都穿）。</summary>
        public bool SlotsAreDefault
        {
            get
            {
                foreach (WardrobeSlot s in slots)
                {
                    if (s == null) continue;
                    bool original = Key(s.outfitId).Length == 0;
                    if (s.weekday != original || s.holiday != original) return false;
                }
                return true;
            }
        }

        /// <summary>和預設一樣的那幾筆拿掉、照 id 排好（存出來的檔才穩定）。</summary>
        public void Tidy()
        {
            slots.RemoveAll(s => s == null);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var kept = new List<WardrobeSlot>();
            for (int i = slots.Count - 1; i >= 0; i--)
            {
                WardrobeSlot s = slots[i];
                s.outfitId = Key(s.outfitId);
                if (!seen.Add(s.outfitId)) continue; // 同一套寫了兩次：後面的算
                bool original = s.outfitId.Length == 0;
                if (s.weekday == original && s.holiday == original) continue;
                kept.Add(s);
            }
            kept.Sort((a, b) => string.CompareOrdinal(a.outfitId, b.outfitId));
            slots = kept;
        }

        /// <summary>只留 keep 裡的服裝（取消採用的那幾套拿掉）。原本的套裝一定留著。</summary>
        public void Prune(ICollection<string> keep)
        {
            slots.RemoveAll(s => s != null && Key(s.outfitId).Length > 0 && !Contains(keep, s.outfitId));
        }

        static bool Contains(ICollection<string> keep, string id)
        {
            foreach (string k in keep)
                if (string.Equals(Key(k), Key(id), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>讀檔之後整理：缺的補預設、壞的拿掉。</summary>
        public void Sanitize()
        {
            if (slots == null) slots = new List<WardrobeSlot>();
            if (today == null) today = new WardrobeToday();
            if (today.outfitId == null) today.outfitId = "";
            today.outfitId = Key(today.outfitId);
            if (today.day < -1) today.day = -1;
            Tidy();
        }

        public WardrobeData Clone()
        {
            var copy = new WardrobeData { today = today != null ? today.Clone() : new WardrobeToday() };
            foreach (WardrobeSlot s in slots)
                if (s != null) copy.slots.Add(s.Clone());
            return copy;
        }

        /// <summary>勾選一模一樣（不看今天的那一套）。</summary>
        public bool SameSlotsAs(WardrobeData other, IEnumerable<string> listed)
        {
            if (other == null) return false;
            foreach (string id in listed)
                foreach (WardrobeOccasion o in WardrobeRules.Occasions)
                    if (Wears(id, o) != other.Wears(id, o)) return false;
            return true;
        }
    }

    /// <summary>
    /// 衣櫃的規則（純函式，EditMode 測試）：今天是哪個場合、是那個場合的第幾天、這一天輪到哪一套。
    /// <list type="bullet">
    /// <item><b>輪替</b>：照存檔的種子和「那個場合的第幾天」決定（<see cref="DeterministicRandom"/>，不用 UnityEngine.Random）：同一個存檔、同一天，結果永遠一樣。</item>
    /// <item>做法像洗牌：每 n 天（n＝勾了幾套）是一輪，一輪裡每一套各穿一天、順序照種子洗過；下一輪的第一天如果和上一輪的最後一天同一套，就和那一輪的另一天對調。
    /// 所以有兩套以上時，相鄰兩個同場合的日子一定不一樣，而且任何連續 2n−1 天每一套都會出現。</item>
    /// <item>「同場合的第幾天」：平日照星期一到五連著數（星期五的下一個是星期一）；假日照第幾週（每個星期六一個）。</item>
    /// </list>
    /// </summary>
    public static class WardrobeRules
    {
        public static readonly WardrobeOccasion[] Occasions = { WardrobeOccasion.Weekday, WardrobeOccasion.Holiday };

        /// <summary>這一天是哪個場合：星期一到五是平日，星期六（和不玩的星期日）是假日。</summary>
        public static WardrobeOccasion OccasionOf(int day)
        {
            Weekday w = GameClock.WeekdayOf(day);
            return w == Weekday.Saturday || w == Weekday.Sunday ? WardrobeOccasion.Holiday : WardrobeOccasion.Weekday;
        }

        /// <summary>這一天是那個場合的第幾天（從 0 算）：平日是第幾個上班日，假日是第幾週。</summary>
        public static int OrdinalOf(int day)
        {
            if (day < 0) return 0;
            int week = day / 7;
            int weekday = day % 7;
            return OccasionOf(day) == WardrobeOccasion.Holiday ? week : week * 5 + weekday;
        }

        /// <summary>這一天輪到哪一套（candidates 照固定的順序：原本的套裝、再照採用的順序）。沒有候選時回傳 null。</summary>
        public static string Pick(int seed, WardrobeOccasion occasion, int ordinal, IReadOnlyList<string> candidates)
        {
            if (candidates == null || candidates.Count == 0) return null;
            int n = candidates.Count;
            if (n == 1) return candidates[0];
            if (ordinal < 0) ordinal = 0;
            int round = ordinal / n;
            int[] order = null;
            int last = -1;
            string purpose = PurposeOf(occasion);
            for (int r = 0; r <= round; r++)
            {
                order = Shuffle(n, DeterministicRandom.For(seed, r, purpose));
                if (last >= 0 && order[0] == last)
                {
                    // 和上一輪的最後一天同一套：和這一輪的另一天對調（一輪裡本來就不重複，對調之後也不會）
                    int j = DeterministicRandom.For(seed, r, purpose + "/swap").NextInt(1, n);
                    int t = order[0];
                    order[0] = order[j];
                    order[j] = t;
                }
                last = order[n - 1];
            }
            return candidates[order[ordinal % n]];
        }

        /// <summary>從 fromOrdinal 開始連續 count 個同場合的日子各穿哪一套（測試、除錯看）。</summary>
        public static List<string> Sequence(int seed, WardrobeOccasion occasion, int fromOrdinal, int count, IReadOnlyList<string> candidates)
        {
            var list = new List<string>();
            for (int i = 0; i < count; i++) list.Add(Pick(seed, occasion, fromOrdinal + i, candidates));
            return list;
        }

        static string PurposeOf(WardrobeOccasion occasion) => occasion == WardrobeOccasion.Holiday ? "wardrobe_holiday" : "wardrobe_weekday";

        static int[] Shuffle(int n, DeterministicRandom rng)
        {
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            for (int i = n - 1; i > 0; i--)
            {
                int j = rng.NextInt(0, i + 1);
                int t = order[i];
                order[i] = order[j];
                order[j] = t;
            }
            return order;
        }
    }
}
