using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 收藏的資料（collect1）：keepsakes.json（收藏品）和 eventbook.json（事件簿）。純 C#：讀 JSON 在 Runtime（CollectionContent），
    /// 這裡只整理、查詢、檢查。資料決定有哪幾樣、哪幾條，程式裡沒有任何具名的空位——之後要加一樣，加一筆資料就好。
    /// </summary>
    public sealed class CollectionCatalog
    {
        /// <summary>沒有資料（測試預設、讀不到檔）：收藏頁照樣開，什麼都沒有。</summary>
        public static readonly CollectionCatalog Empty = new CollectionCatalog(null, null);

        readonly List<KeepsakeData> _keepsakes = new List<KeepsakeData>();
        readonly Dictionary<string, KeepsakeData> _byId = new Dictionary<string, KeepsakeData>();
        readonly List<EventBookData> _entries = new List<EventBookData>();

        /// <summary>事件簿的組（顯示的順序）和名字。</summary>
        public static readonly (string id, string name)[] Groups =
        {
            ("chapter", "你們之間"), ("daily", "日常"), ("place", "一起去的地方"), ("night", "夜晚"), ("day", "日子"),
        };

        /// <summary>「日子」那一組（生日、特展、上映）自動列出，不算在事件簿的「幾／幾」裡。</summary>
        public const string UncountedGroup = "day";

        public CollectionCatalog(KeepsakesFile keepsakes, EventBookFile eventBook)
        {
            if (keepsakes?.keepsakes != null)
                foreach (KeepsakeData k in keepsakes.keepsakes)
                {
                    if (k == null || string.IsNullOrEmpty(k.id) || _byId.ContainsKey(k.id)) continue;
                    Normalize(k);
                    _keepsakes.Add(k);
                    _byId.Add(k.id, k);
                }
            _keepsakes.Sort((a, b) => a.order.CompareTo(b.order));
            if (eventBook?.entries != null)
                foreach (EventBookData e in eventBook.entries)
                {
                    if (e == null || string.IsNullOrEmpty(e.id)) continue;
                    Normalize(e);
                    _entries.Add(e);
                }
            _entries.Sort((a, b) => GroupIndex(a.group) != GroupIndex(b.group) ? GroupIndex(a.group).CompareTo(GroupIndex(b.group)) : a.order.CompareTo(b.order));
        }

        public IReadOnlyList<KeepsakeData> Keepsakes => _keepsakes;
        public IReadOnlyList<EventBookData> EventBook => _entries;
        public bool HasContent => _keepsakes.Count > 0 || _entries.Count > 0;

        public KeepsakeData Keepsake(string id) => id != null && _byId.TryGetValue(id, out KeepsakeData k) ? k : null;

        public List<KeepsakeData> OfKind(KeepsakeKind kind)
        {
            var list = new List<KeepsakeData>();
            foreach (KeepsakeData k in _keepsakes)
                if (k.Kind == kind) list.Add(k);
            return list;
        }

        /// <summary>送出、她收下了這樣東西（items.json 的 id）時算拿到的那一樣（例：mustard_scarf → gift_mustard_scarf）；沒有是 null。</summary>
        public KeepsakeData ForGiftItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            foreach (KeepsakeData k in _keepsakes)
                if (k.giftItems.Contains(itemId)) return k;
            return null;
        }

        public EventBookData Entry(string id)
        {
            foreach (EventBookData e in _entries)
                if (e.id == id) return e;
            return null;
        }

        public static int GroupIndex(string group)
        {
            for (int i = 0; i < Groups.Length; i++)
                if (Groups[i].id == group) return i;
            return Groups.Length;
        }

        public static string GroupName(string group)
        {
            foreach ((string id, string name) in Groups)
                if (id == group) return name;
            return group ?? string.Empty;
        }

        /// <summary>
        /// 檢查資料（有問題的那幾筆照樣讀，畫面上只是少了它）：id 重複、種類不認得、名稱或那一句是空的、
        /// 她送你的沒有提示、事件簿的組不認得、沒有寫從哪裡來（回憶或事件）。nodeExists：對話專案裡有沒有這個節點（沒給就不查）。
        /// </summary>
        public static List<string> Validate(KeepsakesFile keepsakes, EventBookFile eventBook, Func<string, bool> nodeExists = null)
        {
            var problems = new List<string>();
            var ids = new HashSet<string>();
            if (keepsakes?.keepsakes != null)
                foreach (KeepsakeData k in keepsakes.keepsakes)
                {
                    if (k == null || string.IsNullOrEmpty(k.id))
                    {
                        problems.Add("keepsakes.json：有一筆沒有 id");
                        continue;
                    }
                    if (!ids.Add(k.id)) problems.Add($"keepsakes.json：id 重複：{k.id}");
                    if (!Enum.TryParse(k.kind, out KeepsakeKind _)) problems.Add($"keepsakes.json：{k.id} 的 kind 不認得：{k.kind}");
                    if (string.IsNullOrEmpty(k.name) || string.IsNullOrEmpty(k.line)) problems.Add($"keepsakes.json：{k.id} 沒有名稱或那一句");
                    if (k.kind == nameof(KeepsakeKind.FromHer) && string.IsNullOrEmpty(k.hint)) problems.Add($"keepsakes.json：{k.id} 是她送的，要有還沒拿到時的提示");
                    if (nodeExists != null && !string.IsNullOrEmpty(k.talkNode) && !nodeExists(k.talkNode)) problems.Add($"keepsakes.json：{k.id} 的 talkNode 不在對話專案裡：{k.talkNode}");
                    if (nodeExists != null && !string.IsNullOrEmpty(k.giftNode) && !nodeExists(k.giftNode)) problems.Add($"keepsakes.json：{k.id} 的 giftNode 不在對話專案裡：{k.giftNode}");
                }
            var entryIds = new HashSet<string>();
            if (eventBook?.entries != null)
                foreach (EventBookData e in eventBook.entries)
                {
                    if (e == null || string.IsNullOrEmpty(e.id))
                    {
                        problems.Add("eventbook.json：有一筆沒有 id");
                        continue;
                    }
                    if (!entryIds.Add(e.id)) problems.Add($"eventbook.json：id 重複：{e.id}");
                    if (GroupIndex(e.group) >= Groups.Length) problems.Add($"eventbook.json：{e.id} 的 group 不認得：{e.group}");
                    if (string.IsNullOrEmpty(e.memory) && (e.eventIds == null || e.eventIds.Count == 0)) problems.Add($"eventbook.json：{e.id} 沒有寫從哪裡來（memory 或 eventIds）");
                    if (string.IsNullOrEmpty(e.title) || string.IsNullOrEmpty(e.line) || string.IsNullOrEmpty(e.hint)) problems.Add($"eventbook.json：{e.id} 的標題、那一句、提示要寫");
                    if (nodeExists != null && !string.IsNullOrEmpty(e.talkNode) && !nodeExists(e.talkNode)) problems.Add($"eventbook.json：{e.id} 的 talkNode 不在對話專案裡：{e.talkNode}");
                }
            return problems;
        }

        static void Normalize(KeepsakeData k)
        {
            k.kind ??= string.Empty;
            k.name ??= string.Empty;
            k.line ??= string.Empty;
            k.toast ??= string.Empty;
            k.hint ??= string.Empty;
            k.venue ??= string.Empty;
            k.room ??= string.Empty;
            k.shop ??= string.Empty;
            k.requiresFact ??= string.Empty;
            k.talkNode ??= string.Empty;
            k.giftNode ??= string.Empty;
            k.giftItems ??= new List<string>();
            k.talkFact ??= string.Empty;
            k.covers ??= string.Empty;
        }

        static void Normalize(EventBookData e)
        {
            e.eventIds ??= new List<string>();
            e.memory ??= string.Empty;
            e.flag ??= string.Empty;
            e.group ??= string.Empty;
            e.title ??= string.Empty;
            e.line ??= string.Empty;
            e.lineWithoutFlag ??= string.Empty;
            e.hint ??= string.Empty;
            e.talkNode ??= string.Empty;
        }
    }
}
