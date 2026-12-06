using System.Collections.Generic;
using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Player
{
    /// <summary>玩家身上可能碰到角色的部位（R13）。</summary>
    public enum ReachPart
    {
        Head,
        LeftHand,
        RightHand,
    }

    /// <summary>
    /// 玩家身上可能碰到角色的一個點（R13 的個人空間檢查用，見 <c>Characters.PersonalSpaceMonitor</c>）。
    /// </summary>
    public struct PlayerReachPoint
    {
        public ReachPart Part;
        /// <summary>世界座標。手可以有兩個點（握把的中心、指尖），同一個 <see cref="Part"/>。</summary>
        public Vector3 Position;
        /// <summary>
        /// 在玩家自己的追蹤空間裡的位置：頭盔、手把實際移動的量。被傳送、用搖桿走路、她移動都不會改變它，
        /// 用來分辨「玩家自己伸手、探頭」和「被移動」（只有前者才算侵入，2026-12-06）。
        /// </summary>
        public Vector3 TrackedPosition;
        /// <summary>這隻手拿著的東西（頭是 null）：拿著她正在等的東西伸向她，是遞東西，不算侵入。</summary>
        public IGrabbable Held;

        public PlayerReachPoint(ReachPart part, Vector3 position, Vector3 trackedPosition, IGrabbable held = null)
        {
            Part = part;
            Position = position;
            TrackedPosition = trackedPosition;
            Held = held;
        }
    }

    /// <summary>
    /// 能提供頭和手位置的玩家（VR）。桌面玩家沒有自由移動的手，個人空間只看鏡頭。
    /// </summary>
    public interface IPlayerReach
    {
        /// <summary>把目前有追蹤的點加進 points（不清空；沒有追蹤的手不要加）。</summary>
        void GetReachPoints(List<PlayerReachPoint> points);
    }
}
