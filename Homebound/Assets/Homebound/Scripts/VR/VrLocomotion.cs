using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;

namespace Homebound.VR
{
    /// <summary>
    /// VR 的移動範圍：和桌面共用同一套規則（<see cref="FirstPersonController.ResolveMove"/>：目前地點的可走範圍，
    /// 加上角色和乘客的走路範圍，R13）。範圍限制的是「頭」，所以用頭盔正下方的位置計算，而不是 XR Origin。
    /// </summary>
    public static class VrLocomotion
    {
        /// <summary>
        /// 搖桿想讓頭移動 <paramref name="delta"/>（世界座標，只看水平）時，實際能移動多少。
        /// 頭已經在可走範圍外（玩家在自己的房間裡走出去了）時，從範圍內最近的點開始算，
        /// 只限制「這一步」，不會把人一下子拉回範圍內（避免畫面突然跳動，§2.10）。
        /// </summary>
        public static Vector3 ResolveHeadMove(Vector3 head, Vector3 delta)
        {
            delta.y = 0f;
            if (delta.sqrMagnitude < 1e-12f) return Vector3.zero;
            Vector3 from = new Vector3(head.x, 0f, head.z);
            if (!LocationRoot.CurrentWalkable.Contains(from)) from = LocationRoot.CurrentWalkable.Clamp(from);
            Vector3 to = FirstPersonController.ResolveMove(from, delta);
            Vector3 move = to - from;
            move.y = 0f;
            return move;
        }
    }

    /// <summary>
    /// 左搖桿的短距離平移（§2.10）：XRI 的 ContinuousMoveProvider，每一步都先經過 <see cref="VrLocomotion.ResolveHeadMove"/>。
    /// 移動時 XRI 的暗角（TunnelingVignette）會跟著開。停用時一定結束移動狀態，暗角才會收掉。
    /// </summary>
    public sealed class VrMoveProvider : ContinuousMoveProvider
    {
        /// <summary>頭（鏡頭）。限制範圍用的是頭的位置。</summary>
        public Transform Head { get; set; }

        /// <summary>最近一次搖桿想移動的量和實際移動的量（測試、除錯用）。</summary>
        public Vector3 LastDesiredMove { get; private set; }
        public Vector3 LastResolvedMove { get; private set; }

        protected override Vector3 ComputeDesiredMove(Vector2 input)
        {
            Vector3 desired = base.ComputeDesiredMove(input);
            desired.y = 0f;
            LastDesiredMove = desired;
            Transform head = Head != null ? Head : mediator != null && mediator.xrOrigin != null ? mediator.xrOrigin.Camera.transform : null;
            LastResolvedMove = head == null ? Vector3.zero : VrLocomotion.ResolveHeadMove(head.position, desired);
            return LastResolvedMove;
        }

        protected override void OnDisable()
        {
            TryEndLocomotion();
            base.OnDisable();
        }
    }
}
