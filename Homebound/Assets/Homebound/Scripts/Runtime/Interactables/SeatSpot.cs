using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Player;

namespace Homebound.Runtime.Interactables
{
    /// <summary>
    /// 長椅上的一個座位（座墊方塊）。物件的 forward 朝向走道。
    /// 玩家坐下、站起前都會確認位置不在角色的走路範圍內（R13）；角色坐下時也會佔用座位（CharacterBody）。
    /// 她坐著時，她旁邊的座位可以坐（2026-12-06 你決定，DESIGN.md §6 U16）：坐在隔壁座位本來就是電車上的正常距離，
    /// 不算侵入個人空間；走路照樣不能走進她坐著的身體（臀部到膝蓋）。
    /// </summary>
    public class SeatSpot : MonoBehaviour, ISeat
    {
        /// <summary>站起來時，往走道方向離開座位的距離（公尺）。</summary>
        [SerializeField] float standOffset = 0.45f;
        /// <summary>坐姿的臀部位置比座墊中心往後（靠背靠）多少（公尺）；沒有背靠的座位是 0。</summary>
        [SerializeField] float hipsBackOffset;
        /// <summary>
        /// 站起來時往座位的右手邊移多少（公尺；負的是左手邊）。前面有桌子的座位（咖啡廳）不能往前站，
        /// 要往旁邊的走道站起來。預設 0：照原本往前站。
        /// </summary>
        [SerializeField] float standSideOffset;

        public string InteractableName => "座位";
        public bool IsOccupied { get; private set; }

        /// <summary>車廂建造器設定站起來的距離和臀部位置（依座位尺寸）。</summary>
        public void Configure(float standOffsetMeters, float hipsBackOffsetMeters, float standSideOffsetMeters = 0f)
        {
            standOffset = standOffsetMeters;
            hipsBackOffset = hipsBackOffsetMeters;
            standSideOffset = standSideOffsetMeters;
        }

        /// <summary>玩家坐下時的位置：座墊正下方的地板。</summary>
        public Vector3 SitPosition => new Vector3(transform.position.x, 0f, transform.position.z);
        public Vector3 FacingDirection => Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        /// <summary>座位的右手邊（水平方向）。</summary>
        public Vector3 RightDirection => Vector3.Cross(Vector3.up, FacingDirection).normalized;
        /// <summary>站起來之後站的位置：往前 standOffset，再往右手邊 standSideOffset（前面有桌子的座位往旁邊站）。</summary>
        public Vector3 StandPosition => SitPosition + FacingDirection * standOffset + RightDirection * standSideOffset;
        /// <summary>座墊中心（世界座標）。</summary>
        public Vector3 SeatCenter => transform.position;
        /// <summary>角色坐下時臀部（髖關節）該在的位置（水平方向）：座墊中心往背靠方向移一點。</summary>
        public Vector3 HipsPoint => SeatCenter - FacingDirection * hipsBackOffset;
        /// <summary>座面的高度（世界座標 y）：座墊是方塊，中心往上半個厚度。</summary>
        public float SurfaceHeight => transform.position.y + transform.lossyScale.y * 0.5f;

        public bool CanSit(out string reason)
        {
            if (IsOccupied)
            {
                reason = "座位有人";
                return false;
            }
            if (!PlayerSpace.IsFree(SitPosition))
            {
                reason = "R13：這個座位在角色的範圍內";
                return false;
            }
            // 座位前面站著人（例如扶吊環的乘客）：坐下之後會站不起來，所以不讓你坐
            if (!PlayerSpace.IsFree(StandPosition))
            {
                reason = "前面有人站著";
                return false;
            }
            reason = null;
            return true;
        }

        public bool CanLeave(out string reason)
        {
            if (!PlayerSpace.IsFree(StandPosition))
            {
                reason = "R13：前面有角色，站起來會進入她的範圍";
                return false;
            }
            reason = null;
            return true;
        }

        public void OnSeated()
        {
            IsOccupied = true;
        }

        public void OnLeft()
        {
            IsOccupied = false;
        }
    }
}
