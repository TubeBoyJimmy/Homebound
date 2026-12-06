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
    }
}
