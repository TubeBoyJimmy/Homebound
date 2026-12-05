using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Player;

namespace Homebound.Runtime.Interactables
{
    /// <summary>
    /// 長椅上的一個座位。物件的 forward 朝向走道。
    /// 坐下、站起前都會確認玩家的位置不在角色的範圍內（R13）。
    /// </summary>
    public class SeatSpot : MonoBehaviour, ISeat
    {
        const float StandOffset = 0.45f; // 站起來時，往走道方向離開座位的距離（公尺）

        public string InteractableName => "座位";
        public bool IsOccupied { get; private set; }

        public Vector3 SitPosition => new Vector3(transform.position.x, 0f, transform.position.z);
        public Vector3 FacingDirection => Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        public Vector3 StandPosition => SitPosition + FacingDirection * StandOffset;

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
