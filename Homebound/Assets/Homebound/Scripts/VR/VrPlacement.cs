using UnityEngine;

namespace Homebound.VR
{
    /// <summary>
    /// 把 VR 玩家放到某個位置的計算（不讀裝置、不碰場景，可以單獨測試）。
    /// VR 的「玩家站在哪」是頭盔正下方的地板，不是 XR Origin（玩家可以在自己的房間裡走動），
    /// 所以放到出生點、坐下、站起都是移動 XR Origin，讓頭盔的水平位置落在目標上。
    /// 規則（§2.10）：只轉水平方向（yaw）、只平移水平方向，不動頭盔離地的高度，也不讓畫面傾斜。
    /// </summary>
    public static class VrPlacement
    {
        /// <summary>
        /// 一個旋轉的水平朝向（度，0 = +Z、90 = +X）。只看水平分量：低頭、抬頭、歪頭都不影響。
        /// 幾乎正對上下時，改用頭頂的方向推算（低頭時頭頂朝前、抬頭時頭頂朝後）。
        /// </summary>
        public static float Yaw(Quaternion rotation)
        {
            Vector3 forward = rotation * Vector3.forward;
            Vector3 flat = new Vector3(forward.x, 0f, forward.z);
            if (flat.sqrMagnitude < 1e-6f)
            {
                Vector3 up = rotation * Vector3.up;
                flat = forward.y < 0f ? new Vector3(up.x, 0f, up.z) : new Vector3(-up.x, 0f, -up.z);
            }
            if (flat.sqrMagnitude < 1e-12f) return 0f;
            return Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// XR Origin 該放在哪裡，才能讓頭盔的水平位置落在 <paramref name="target"/>、水平朝向等於 <paramref name="facing"/>。
        /// 繞著頭盔所在的鉛直線轉，再水平平移；XR Origin 的高度設成 target 的高度（地板，所有地點的地板都是 y = 0），
        /// 所以頭盔離地的高度維持玩家實際的身高，畫面也不會傾斜。
        /// </summary>
        /// <param name="origin">XR Origin 目前的世界位置和旋轉。</param>
        /// <param name="head">頭盔目前的世界位置和旋轉。</param>
        /// <param name="target">要站的位置（地板上）。</param>
        /// <param name="facing">要面向的方向（只看水平分量）。</param>
        public static Pose OriginFor(Pose origin, Pose head, Vector3 target, Quaternion facing)
        {
            float turn = Mathf.DeltaAngle(Yaw(head.rotation), Yaw(facing));
            Quaternion yaw = Quaternion.AngleAxis(turn, Vector3.up);
            Vector3 pivot = head.position;
            Vector3 position = pivot + yaw * (origin.position - pivot);
            Quaternion rotation = yaw * origin.rotation;
            position += new Vector3(target.x - pivot.x, 0f, target.z - pivot.z);
            position.y = target.y;
            return new Pose(position, rotation);
        }

        /// <summary>只平移、不轉向：頭盔的水平位置落在 target（站起來時用，和桌面的 StandUp 一樣不改面向）。</summary>
        public static Pose OriginForPositionOnly(Pose origin, Pose head, Vector3 target)
        {
            Vector3 position = origin.position + new Vector3(target.x - head.position.x, 0f, target.z - head.position.z);
            position.y = target.y;
            return new Pose(position, origin.rotation);
        }

        /// <summary>頭盔正下方的地板位置（origin 的高度）。</summary>
        public static Vector3 FloorUnder(Vector3 head, float floorY)
        {
            return new Vector3(head.x, floorY, head.z);
        }
    }
}
