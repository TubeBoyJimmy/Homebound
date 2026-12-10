using System.Collections.Generic;
using Homebound.Core;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 百貨的三個櫃位賣什麼（第八批第三波）：items.json 的 shop 是 department_store 的東西，照標籤分到三個櫃位
    /// （活動點的 id，VENUE8 和 venues.json：gift_corner 禮品區、book_corner 書店角、sweets_counter 甜點櫃）：
    /// <list type="bullet">
    /// <item>書店角：有 book 或 stationery 標籤的（書、書套、手帳、筆）。</item>
    /// <item>甜點櫃（地下樓的食品區）：吃的、喝的——有 sweet 或 tea 標籤的，或同時有 coffee 和 drink 的（濾掛咖啡；手沖的器材不是吃的）。</item>
    /// <item>禮品區：其他的（杯子、保溫杯、圍巾、小夜燈、花…）。</item>
    /// </list>
    /// 真的百貨進來之後不需要改程式：櫃位照活動點的 id 找、東西照資料分。
    /// </summary>
    public static class ShopCounters
    {
        public const string DepartmentStore = "department_store";
        public const string GiftCorner = "gift_corner";
        public const string BookCorner = "book_corner";
        public const string SweetsCounter = "sweets_counter";

        /// <summary>櫃位的選單：東西不超過這麼多時一頁放得下（加上「不買了」剛好是選單的九格）。</summary>
        public const int ItemsWithoutPaging = Homebound.Runtime.Dialogue.DialogueView.MaxOptions - 1;
        /// <summary>櫃位的選單要分頁時，一頁放幾樣東西（另外兩格是「看其他的東西」和「不買了」）。</summary>
        public const int ItemsPerPage = Homebound.Runtime.Dialogue.DialogueView.MaxOptions - 2;

        /// <summary>這個活動點是不是百貨的櫃位。</summary>
        public static bool IsCounter(string activityId) => activityId == GiftCorner || activityId == BookCorner || activityId == SweetsCounter;

        /// <summary>這樣東西在哪一個櫃位賣（不是百貨賣的回傳空字串）。</summary>
        public static string CounterOf(ItemInfo item)
        {
            if (item == null || item.Shop != DepartmentStore) return string.Empty;
            if (Has(item, "book") || Has(item, "stationery")) return BookCorner;
            if (Has(item, "sweet") || Has(item, "tea") || (Has(item, "coffee") && Has(item, "drink"))) return SweetsCounter;
            return GiftCorner;
        }

        /// <summary>這個櫃位賣的東西（照 items.json 的順序）。</summary>
        public static List<ItemInfo> ItemsAt(StoryCatalog catalog, string counterId)
        {
            var list = new List<ItemInfo>();
            if (catalog == null) return list;
            foreach (ItemInfo item in catalog.Items)
                if (CounterOf(item) == counterId) list.Add(item);
            return list;
        }

        /// <summary>櫃位給人看的名稱（活動點有名稱就用它；沒有用預設的）。</summary>
        public static string CounterName(string counterId, string spotName)
        {
            if (!string.IsNullOrEmpty(spotName)) return spotName;
            switch (counterId)
            {
                case GiftCorner: return "禮品區";
                case BookCorner: return "書店角";
                case SweetsCounter: return "甜點櫃";
                default: return counterId;
            }
        }

        static bool Has(ItemInfo item, string tag)
        {
            if (item.Tags == null) return false;
            foreach (string t in item.Tags)
                if (t == tag) return true;
            return false;
        }
    }
}
