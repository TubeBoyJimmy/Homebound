using System.Runtime.CompilerServices;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 住家街道的庭木、灌木（2026-12-10 第八批 W5-B：換成共用的樹，<see cref="TreePlanting"/>）：每一戶的庭木、灌木、公寓前的灌木都加進同一組合併網格
    /// （葉叢一個材質、樹皮一個材質），全部的地塊蓋完之後（<see cref="HomeStreetHouses.Build"/> 的最後）一次變成網格，放在 HomeStreet/Static 底下。
    /// 枝葉的高度限制：可走範圍（道路、停車場、公寓前的步道）的上方 2.5 公尺以上（<see cref="TreeSpec.HeadroomOverWalkable"/>）。
    /// </summary>
    public static class HomeStreetNature
    {
        static readonly ConditionalWeakTable<HomeStreetContext, TreePlanting> s_nature = new ConditionalWeakTable<HomeStreetContext, TreePlanting>();
        static WalkableLookup s_walkable;

        public static TreePlanting For(HomeStreetContext c)
        {
            if (!s_nature.TryGetValue(c, out TreePlanting nature))
            {
                // 整條街一個區塊（葉叢、樹皮各一個 Renderer）：街道的 Renderer 上限 300 個、開工前已經 293 個；院子的樹全部只有三萬多個三角形
                nature = new TreePlanting(TreeMaterials.Create(c.Generated), Floor, 512f, new Vector3(256f, 0f, 256f))
                {
                    LowFloor = TreePlanting.WalkableIntrusion(HomeStreetSpec.CreateWalkable()),
                };
                s_nature.Add(c, nature);
            }
            return nature;
        }

        /// <summary>水平位置 p 上方枝葉最低的高度。</summary>
        public static float Floor(Vector3 p)
        {
            if (s_walkable == null) s_walkable = new WalkableLookup(HomeStreetSpec.CreateWalkable(), TreeSpec.WalkableMargin);
            return s_walkable.Contains(p.x, p.z) ? TreeSpec.HeadroomOverWalkable : float.NegativeInfinity;
        }

        /// <summary>把這一次建街道種的樹、灌木變成網格（沒有種任何東西時什麼都不做）。</summary>
        public static void Flush(HomeStreetContext c)
        {
            if (!s_nature.TryGetValue(c, out TreePlanting nature)) return;
            Transform statics = c.Root.Find("Static");
            nature.Flush(statics != null ? statics : c.Root, c.Generated);
            s_nature.Remove(c);
        }
    }
}
