using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 玩家（頭）可以走的範圍：水平面上的形狀，y 一律當成 0。每個地點提供一個（<see cref="LocationRoot.Walkable"/>）。
    /// 地點一律建在世界原點、同一時間只有一個地點，所以這裡用的都是世界座標。
    /// 範圍只管「地點本身」（牆、座位、月台邊緣）；角色周圍的範圍（R13）另外由 <c>PlayerSpace</c> 檢查。
    /// </summary>
    public interface IWalkableArea
    {
        /// <summary>把一個位置夾到範圍內最近的地方（y 設成 0）。</summary>
        Vector3 Clamp(Vector3 position);

        /// <summary>
        /// 從 from 走向 to 時實際能走到哪裡（y 設成 0）：碰到邊界時沿著邊界滑動，不會穿過去。
        /// from 不在範圍內時，先把 from 夾回範圍內。
        /// </summary>
        Vector3 Clamp(Vector3 from, Vector3 to);

        /// <summary>這個位置是否在範圍內。</summary>
        bool Contains(Vector3 position, float tolerance = 1e-4f);
    }
}
