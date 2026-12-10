using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 店長的筆記本（順序指引的立牌）的形狀（第八批 bar1）：小木架（底座、靠背、前面的擋條）上立著一本攤開的筆記本（封面、左右兩頁），往後仰。
    /// 兩本：Strada 那一邊（<see cref="BaristaLayout.GuideStandStrada"/>）、Leva 和手沖那一邊（<see cref="BaristaLayout.GuideStandRight"/>）。
    /// 筆記本不會動，所以外觀併在旁邊器材的網格裡（每種材質一個 renderer；咖啡廳的繪製數量有上限）；字是 <see cref="BarGuideStand"/> 另外畫的。
    /// 吧台座標。
    /// </summary>
    public static class BarNotebookShape
    {
        public enum Part { Stand, Cover, Page }

        public static Quaternion Tilt => Quaternion.Euler(BaristaLayout.GuideStandTilt, 0f, 0f);

        /// <summary>頁面座標的原點（左下角往右半個寬的地方）：頁面在它的 XY 平面上、正面朝 −Z（往操作的人）。</summary>
        public static Vector3 PageOrigin(Vector3 slot) => slot + BaristaLayout.GuidePageOrigin;

        public static IEnumerable<(Part part, Vector3 centre, Vector3 size, Quaternion rotation)> Boxes(Vector3 slot)
        {
            float w = BaristaLayout.GuideStandWidth, h = BaristaLayout.GuideStandHeight;
            Quaternion tilt = Tilt;
            Vector3 o = PageOrigin(slot);
            yield return (Part.Stand, slot + new Vector3(0f, 0.004f, 0.018f), new Vector3(w * 0.7f, 0.008f, 0.07f), Quaternion.identity);
            yield return (Part.Stand, o + tilt * new Vector3(0f, h * 0.35f, 0.009f), new Vector3(w * 0.5f, h * 0.7f, 0.006f), tilt);
            yield return (Part.Stand, slot + new Vector3(0f, 0.012f, -0.019f), new Vector3(w * 0.7f, 0.010f, 0.008f), Quaternion.identity);
            yield return (Part.Cover, o + tilt * new Vector3(0f, h / 2f, 0.0035f), new Vector3(w + 0.008f, h + 0.008f, 0.004f), tilt);
            yield return (Part.Page, o + tilt * new Vector3(-w / 4f, h / 2f, 0f), new Vector3(w / 2f - 0.003f, h, 0.003f), tilt);
            yield return (Part.Page, o + tilt * new Vector3(w / 4f, h / 2f, 0f), new Vector3(w / 2f - 0.003f, h, 0.003f), tilt);
        }
    }
}
