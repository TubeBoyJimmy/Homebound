using System.Collections.Generic;
using System.Text;
using Homebound.Core;
using Homebound.Runtime.Photo;

namespace Homebound.Runtime.Collection
{
    /// <summary>
    /// 手機「收藏」那一頁的文字（collect1，設計第 4.1 節＋說明書第 3 節的調整 1）。測試、讀本、畫面都用這一份：
    /// 合照、她送你的、紀念品、你送她的、她的照片、事件簿。
    /// <list type="bullet">
    /// <item>還沒拿到的：合照、紀念品寫「？？？」加去處（只寫一起去過的地方）；<b>她送你的也寫「N／8」和空格</b>，空格只寫很淡的去處或時機（不寫要做什麼）；
    /// 事件簿寫「？？？」加很淡的時機，整組還沒碰過的不出現；你送她的只列送過的。</item>
    /// <item>上次看過收藏頁之後拿到的，那一行後面加「新」。</item>
    /// <item>只能看：這一頁沒有任何按鍵會開始事件或對話（事件簿不能重演）。</item>
    /// </list>
    /// 畫面上「？？？」開頭的那幾行畫得很淡（<see cref="IsFaintLine"/>）。
    /// </summary>
    public static class CollectionPage
    {
        public const string NewMark = "　新";
        public const string Unknown = "？？？";

        /// <summary>這一行要畫得很淡（還沒拿到、還沒發生的）。</summary>
        public static bool IsFaintLine(string line) => line != null && (line.StartsWith("・" + Unknown) || line.StartsWith("　・" + Unknown));

        public static string Build(GameRoot root)
        {
            if (root == null || root.State == null) return string.Empty;
            return Build(root.State, id => root.Commute != null ? root.Commute.VenueName(id) : id);
        }

        /// <summary>同上（測試用：不用 GameRoot）。venueName：去處的 id → 給人看的名字。</summary>
        public static string Build(GameState state, System.Func<string, string> venueName)
        {
            if (state == null) return string.Empty;
            System.Func<string, string> name = venueName ?? (id => id);
            if (!CollectionContent.ActiveFor(state)) return "（還沒有收藏的資料）";
            CollectionCatalog catalog = CollectionContent.Catalog;
            StoryState story = state.Story;
            var sb = new StringBuilder();
            if (story.Inventory.Count > 0) sb.AppendLine($"包包裡還有 {story.Inventory.Count} 樣準備好的東西（在「包包」那一頁）");
            if (sb.Length > 0) sb.AppendLine();

            AppendOwned(sb, state, name, catalog, KeepsakeKind.Duo, "合照", DuoEmptyNote);
            sb.AppendLine();
            AppendFromHer(sb, state, catalog);
            sb.AppendLine();
            AppendOwned(sb, state, name, catalog, KeepsakeKind.Souvenir, "紀念品", null);
            sb.AppendLine();
            AppendToHer(sb, state, name, catalog);
            sb.AppendLine();
            AppendPhotos(sb, state);
            sb.AppendLine();
            AppendEventBook(sb, state, catalog);
            return sb.ToString().TrimEnd();
        }

        static string DayText(int day) => $"第 {day + 1} 天";

        /// <summary>還沒有合照時那一行。</summary>
        public const string DuoEmptyNote = "（兩個人一起拍的照片，會收在這裡。約會的時候按 C，問她要不要一起拍）";

        /// <summary>這份存檔一共有幾張合照（大頭貼也算；畫面上「【合照】」那一行後面寫，下面畫縮圖）。</summary>
        public static int DuoPhotoCount(GameState state) => DuoCollection.Entries(state).Count;

        static string VenueName(System.Func<string, string> name, string venueId) => string.IsNullOrEmpty(venueId) ? string.Empty : name(venueId);

        /// <summary>合照、紀念品：拿到的（照拿到的日子）、還沒拿到的寫「？？？」加去處（一起去過那裡才寫地方，不然只寫？？？）。</summary>
        static void AppendOwned(StringBuilder sb, GameState state, System.Func<string, string> name, CollectionCatalog catalog, KeepsakeKind kind, string title, string emptyNote)
        {
            List<KeepsakeData> all = catalog.OfKind(kind);
            var owned = new List<(KeepsakeRecord r, KeepsakeData k)>();
            foreach (KeepsakeData k in all)
            {
                KeepsakeRecord r = state.Collection.Record(k.id);
                if (r != null) owned.Add((r, k));
            }
            owned.Sort((a, b) => a.r.day.CompareTo(b.r.day));
            int duoPhotos = kind == KeepsakeKind.Duo ? DuoPhotoCount(state) : 0;
            sb.AppendLine($"【{title}】{owned.Count}／{all.Count}" + (duoPhotos > 0 ? $"　一起拍了 {duoPhotos} 張（按 [V] 看大圖）" : string.Empty));
            if (owned.Count == 0 && duoPhotos == 0 && emptyNote != null) sb.AppendLine(emptyNote);
            foreach ((KeepsakeRecord r, KeepsakeData k) in owned)
            {
                string where = VenueName(name, r.venue);
                sb.AppendLine($"・{DayText(r.day)}　{(where.Length > 0 ? where + "　" : string.Empty)}{k.name}{(state.Collection.IsNew(r) ? NewMark : string.Empty)}");
                sb.AppendLine("　" + k.line);
            }
            // 還沒拿到的：一起去過的地方寫在一行（「？？？（水族館）　？？？（海邊）」）；還沒一起去過的只寫還有幾樣（不先列出地方）
            var known = new List<string>();
            int elsewhere = 0;
            foreach (KeepsakeData k in all)
            {
                if (state.Collection.Has(k.id)) continue;
                if ((k.venue.Length == 0 || state.Story.Visited(k.venue)) && k.hint.Length > 0) known.Add($"{Unknown}（{k.hint}）");
                else elsewhere++;
            }
            if (known.Count > 0) sb.AppendLine("・" + string.Join("　", known));
            if (elsewhere > 0) sb.AppendLine($"・{Unknown}　還有 {elsewhere} 樣（在還沒一起去過的地方）");
        }

        /// <summary>她送你的：N／總數、拿到的、婉拒的（她自己留著）、還沒有的空格（很淡的去處或時機）。</summary>
        static void AppendFromHer(StringBuilder sb, GameState state, CollectionCatalog catalog)
        {
            List<KeepsakeData> all = catalog.OfKind(KeepsakeKind.FromHer);
            var owned = new List<(KeepsakeRecord r, KeepsakeData k)>();
            foreach (KeepsakeData k in all)
            {
                KeepsakeRecord r = state.Collection.Record(k.id);
                if (r != null) owned.Add((r, k));
            }
            owned.Sort((a, b) => a.r.day.CompareTo(b.r.day));
            sb.AppendLine($"【她送你的】{owned.Count}／{all.Count}");
            foreach ((KeepsakeRecord r, KeepsakeData k) in owned)
            {
                sb.AppendLine($"・{DayText(r.day)}　{k.name}{(state.Collection.IsNew(r) ? NewMark : string.Empty)}");
                sb.AppendLine("　" + k.line);
            }
            foreach (KeepsakeData k in all)
                if (state.Collection.IsDeclined(k.id)) sb.AppendLine($"・{k.name}——你說不用了。她自己留著。");
            // 還沒有的空格（調整 1）：一格一個「？？？」加很淡的去處或時機，排在同一段裡（一行一格太長）
            var blanks = new List<string>();
            foreach (KeepsakeData k in all)
                if (!state.Collection.IsSettled(k.id)) blanks.Add($"{Unknown}{(k.hint.Length > 0 ? "（" + k.hint + "）" : string.Empty)}");
            if (blanks.Count > 0) sb.AppendLine("・" + string.Join("　", blanks));
        }

        /// <summary>你送她的：送過的每一樣（禮物的紀錄）和在月台問她要不要、她收下的小東西。只列送過的（送什麼是你的選擇，不是要收集的）。</summary>
        static void AppendToHer(StringBuilder sb, GameState state, System.Func<string, string> name, CollectionCatalog catalog)
        {
            StoryState story = state.Story;
            var rows = new List<(int day, string text)>();
            int accepted = 0, held = 0;
            foreach (GiftRecord g in story.Gifts)
            {
                if (g == null) continue;
                ItemInfo item = story.Catalog.Item(g.item);
                string itemName = item != null ? item.Name : g.item;
                string where = DateVenueOn(state, name, g.day);
                string text = $"{DayText(g.day)}　{(where.Length > 0 ? where + "　" : string.Empty)}{itemName}——{GiftReaction(state, catalog, g)}";
                rows.Add((g.day, text));
                if (g.accepted) accepted++;
                else held++;
            }
            foreach (KeepsakeData k in catalog.OfKind(KeepsakeKind.ToHer))
            {
                if (k.giftItems.Count > 0) continue; // 禮物的紀錄已經列過
                KeepsakeRecord r = state.Collection.Record(k.id);
                if (r == null) continue;
                rows.Add((r.day, $"{DayText(r.day)}　{k.name}——{k.line}{(state.Collection.IsNew(r) ? NewMark : string.Empty)}"));
                accepted++;
            }
            rows.Sort((a, b) => a.day.CompareTo(b.day));
            string tally = held > 0 ? $"（她收下 {accepted} 樣、{held} 樣先放在你那裡）" : rows.Count > 0 ? $"（她都收下了）" : string.Empty;
            sb.AppendLine($"【你送她的】{rows.Count} 樣{tally}");
            if (rows.Count == 0) sb.AppendLine("（還沒有。送什麼、送不送，都是你的選擇）");
            foreach ((int _, string text) in rows) sb.AppendLine("・" + text);
        }

        /// <summary>禮物的反應（沒有存，照資料算；設計第 3.5 節）。畫面上不寫數字。</summary>
        static string GiftReaction(GameState state, CollectionCatalog catalog, GiftRecord g)
        {
            if (!g.accepted) return "她說先放在你那裡。";
            KeepsakeData special = catalog.ForGiftItem(g.item);
            if (special != null) return special.line;
            ItemInfo item = state.Story.Catalog.Item(g.item);
            if (item != null && item.WishFact.Length > 0 && state.Story.HasMemory("gift_" + g.item)) return "她說過想要的。";
            if (state.Story.GiftFit(g.item) >= 2) return "她很喜歡。";
            if (g.affection == 0) return "她說不用每次都準備。";
            return "她收下了。";
        }

        /// <summary>那一天的約會在哪裡（約會之後在路口送也是同一天）；找不到是空字串。</summary>
        static string DateVenueOn(GameState state, System.Func<string, string> name, int day)
        {
            foreach (DateRecord d in state.Story.Dates)
                if (d != null && d.day == day) return VenueName(name, d.venue);
            return string.Empty;
        }

        /// <summary>她的照片：幾張（全部在相簿）。</summary>
        static void AppendPhotos(StringBuilder sb, GameState state)
        {
            int count = PhotoCount(state);
            sb.AppendLine(count > 0 ? $"【她的照片】{count} 張（全部在相簿，按 [V] 看大圖）" : "【她的照片】還沒有");
        }

        public static int PhotoCount(GameState state)
        {
            int count = 0;
            foreach (MemoryRecord m in state.Story.Memories)
                if (m != null && m.kind == nameof(MemoryKind.Photo)) count += PhotoStore.EntriesFor(m.id).Count;
            return count;
        }

        /// <summary>事件簿：發生過幾條／幾條（日子那一組不算），一組一組列；整組還沒碰過的不出現。只能看。</summary>
        static void AppendEventBook(StringBuilder sb, GameState state, CollectionCatalog catalog)
        {
            (int have, int total) = EventBook.Count(catalog, state);
            sb.AppendLine($"【事件簿】{have}／{total}（只能看，不能重來）");
            List<EventBookGroup> groups = EventBook.Build(catalog, state);
            if (groups.Count == 0) sb.AppendLine("（還沒有。發生過的事，會記在這裡）");
            foreach (EventBookGroup group in groups)
            {
                sb.AppendLine("　" + group.Name);
                foreach (EventBookRow row in group.Rows)
                {
                    if (!row.Happened)
                    {
                        sb.AppendLine($"　・{Unknown}（{row.Entry.hint}）");
                        continue;
                    }
                    sb.AppendLine($"　・{DayText(row.Day)}　{row.Entry.title}{(row.OnlyOnce ? "（只會有一次）" : string.Empty)}");
                    sb.AppendLine("　　" + row.Line);
                }
            }
        }
    }
}
