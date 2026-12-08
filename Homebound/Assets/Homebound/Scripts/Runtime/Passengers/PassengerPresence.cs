using UnityEngine;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Passengers
{
    /// <summary>
    /// 背景乘客的走路範圍：玩家走路時不能穿過乘客（R13 的桌面守則）。只有走路範圍，沒有「個人空間」：
    /// 坐在乘客旁邊的座位是正常的（她旁邊的座位不能坐，是女主角才有的規則）。
    /// 乘客不是可以互動的對象：準心對到乘客時不會出現任何動作（不能抓、按、遞東西給乘客，R12–R14）。
    /// </summary>
    public sealed class PassengerPresence : KeepOutZone
    {
        /// <summary>站著時的半徑（公尺）：玩家身體約 0.2 公尺加上乘客身體約 0.18 公尺。比女主角的 0.6 公尺小，擠車時才排得下。</summary>
        public const float DefaultStandingRadius = 0.38f;

        public override float StandingRadius => DefaultStandingRadius;

        /// <summary>這位乘客的身體和衣服來自哪個母版（<see cref="PassengerMasterEntry.id"/>）；人偶是 null。由乘客系統在生成時填。</summary>
        public string MasterId { get; set; }

        /// <summary>頭髮、臉各來自哪個母版，髮色、衣服配色的代號（人偶都是 null）。</summary>
        public string HairId { get; set; }
        public string FaceId { get; set; }
        public string HairColorId { get; set; }
        public string PaletteId { get; set; }

        /// <summary>「是不是同一個人」的鍵：臉、髮型、髮色、衣服（不含配色：只換顏色不算不同的人）。人偶是 null。</summary>
        public string LookKey => MasterId == null ? null : $"{FaceId}|{HairId}|{HairColorId}|{MasterId}";

        /// <summary>
        /// 這位乘客穿的是裙裝（R16）：VR 的鏡頭貼到她身上、腿邊，或趴在地上往上看時，她整個不畫
        /// （VR 組件的 VrPassengerClipGuard，標記 虛化==true）。人偶和穿褲子的是 false。
        /// </summary>
        public bool Skirt { get; set; }

        /// <summary>身高（公尺，R1–R3 的檢查用）：母版是待機站姿的最高點 × 縮放，人偶是人偶原本的身高 × 縮放。</summary>
        public float Height { get; set; }
    }
}
