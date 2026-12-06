using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 用程式建出一個地點（像車廂的 <see cref="TrainCarBuilder"/>）。掛在地點 prefab 的根物件上，和 <see cref="LocationRoot"/> 放在一起。
    /// <para>
    /// <see cref="Build"/> 由 <see cref="LocationRoot"/> 呼叫一次，要做完這些事：
    /// <list type="number">
    /// <item>幾何與材質：全部放在 root 底下（root 刪掉時一起消失）。地點建在世界原點，地板是 y = 0。</item>
    /// <item>燈光與環境：燈、反射探針、後製 Volume 放在 root 底下；霧、環境光這類全域設定（RenderSettings）在這裡設定，
    /// 下一個地點會自己蓋掉；鏡頭的背景色設 <see cref="LocationRoot.CameraBackground"/>。</item>
    /// <item>可以走的範圍：<see cref="LocationRoot.SetWalkable"/>（一般用 <see cref="RectWalkableArea"/>）。</item>
    /// <item>出生點：至少一個 <c>start</c>（<see cref="LocationRoot.AddSpawn"/>）。</item>
    /// <item>可以互動的東西：沿用現有的元件（座位 <c>SeatSpot</c>、按鈕 <c>PressButton</c>、抓握 <c>GrabHandle</c>），
    /// 而且要有碰撞體，準心才對得到。</item>
    /// <item>有乘客的公共地點：放 <see cref="PassengerSpot"/>（乘客會站的位置）；長椅用 <c>SeatSpot</c>，乘客也會坐。</item>
    /// </list>
    /// 不要用真實業者、店家、品牌的名稱、標誌或配色；站名之後再定，先用「（站名未定）」。
    /// </para>
    /// </summary>
    public abstract class LocationBuilder : MonoBehaviour
    {
        public abstract void Build(LocationRoot root);
    }
}
