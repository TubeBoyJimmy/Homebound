using Homebound.Core;
using Homebound.Runtime.Commute;

namespace Homebound.Runtime.Collection
{
    /// <summary>
    /// 買給自己的那一樣（collect1，設計 SV-05）：百貨禮品區的櫃位選單多一行「（給自己）有點灰的藍的布面筆記本 900 圓」——
    /// 知道她第一年做的那本筆記本還在架上（first_product_shelf）之後才出現，買過就不再出現。
    /// 花的是錢，<b>不改她的任何數值</b>（不是禮物、不進包包），只收進收藏；她之後會提起（KeepsakeTalk_blue_notebook）。
    /// 選單本身在 CommuteLoop.Activities.cs 的櫃位選單（只加了那一行和選了之後的幾行）。
    /// </summary>
    public static class KeepsakeShop
    {
        /// <summary>收藏的資料裡「買給自己」的那幾樣：shop 是「去處:櫃位」（例：department_store:gift_corner）。</summary>
        public static KeepsakeData ForCounter(GameState state, string venueId, string counterId)
        {
            if (!CollectionContent.ActiveFor(state)) return null;
            string shop = venueId + ":" + counterId;
            foreach (KeepsakeData k in CollectionContent.Catalog.Keepsakes)
            {
                if (k.shop != shop || k.price <= 0 || state.Collection.Has(k.id)) continue;
                if (k.requiresFact.Length > 0 && !state.Story.Knows(k.requiresFact)) continue;
                return k;
            }
            return null;
        }

        /// <summary>櫃位選單上的那一行（買得起：「（給自己）… 900 圓」；買不起寫差多少）。</summary>
        public static string Label(GameState state, KeepsakeData k)
        {
            if (k == null) return string.Empty;
            return state.Story.CanAfford(k.price)
                ? $"（給自己）{k.name}　{CommuteLoop.Yen(k.price)}"
                : $"（給自己）{k.name}　{CommuteLoop.Yen(k.price)}（還差 {CommuteLoop.Yen(k.price - state.Story.Money)}）";
        }

        /// <summary>買下來：付錢（錢不夠不買）、收進收藏。回傳畫面上要說的那一句（沒買成是 null）。</summary>
        public static string Buy(GameState state, KeepsakeData k, int day, string venueId)
        {
            if (k == null || state == null) return null;
            if (!state.Story.TrySpend(day, k.price, "買了給自己的" + k.name)) return null;
            if (state.Collection.Add(k.id, day, venueId)) CollectionTracker.Obtained(k.id);
            return $"買了{k.name}（{CommuteLoop.Yen(k.price)}）。這一本是給自己的。（錢包 {CommuteLoop.Yen(state.Story.Money)}）";
        }
    }
}
