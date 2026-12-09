using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Player;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 每個地點都要通過的共通檢查（像編譯器的警告）。地點建好之後呼叫，回傳問題清單；空的就是合格。
    /// 每個地點的測試都要呼叫 <see cref="Check"/>，並另外呼叫 <see cref="FindWalkableInsideSolids"/> 確認走路範圍沒有穿過實心的東西。
    /// </summary>
    /// <summary>
    /// 共通檢查「準心對不對得到」時，這個東西要改檢查誰（選用）。例如放了東西的放置點：它自己的碰撞體關著，
    /// 準心對到的是上面那個東西，所以檢查那個東西。回傳 null 就照常檢查自己。
    /// </summary>
    public interface IAuditAimTarget
    {
        Component AuditAimTarget { get; }
    }

    public static class LocationAudit
    {
        /// <summary>站著時眼睛的高度（和桌面玩家一樣）。</summary>
        public const float EyeHeight = FirstPersonController.StandingEyeHeight;

        /// <summary>
        /// 共通檢查：
        /// <list type="bullet">
        /// <item>有可走範圍；有 <c>start</c> 出生點；每個出生點都在可走範圍內。</item>
        /// <item>定義檔合格（R17、R18）；Private 地點沒有乘客位置（R18）；沒掛乘客系統的地點也不放乘客位置。</item>
        /// <item>每個可以互動的東西都有碰撞體，而且從某個走得到的位置看得到（準心對得到）。</item>
        /// <item>每個座位站起來的位置都在可走範圍內。</item>
        /// </list>
        /// </summary>
        public static List<string> Check(LocationRoot root)
        {
            var problems = new List<string>();
            if (root == null)
            {
                problems.Add("沒有 LocationRoot");
                return problems;
            }
            if (!root.IsBuilt) problems.Add($"{root.Id}：還沒建好（先呼叫 BuildIfNeeded）");

            IWalkableArea walkable = root.Walkable;
            if (walkable == null) problems.Add($"{root.Id}：沒有可走範圍");

            if (root.FindSpawn(LocationRoot.DefaultSpawnId) == null) problems.Add($"{root.Id}：沒有 {LocationRoot.DefaultSpawnId} 出生點");
            if (walkable != null)
                foreach (LocationSpawnPoint spawn in root.Spawns)
                    if (!spawn.Id.StartsWith("heroine_") && !walkable.Contains(spawn.Position))
                        problems.Add($"{root.Id}：出生點 {spawn.Id} {spawn.Position} 不在可走範圍內");

            LocationDefinition definition = root.Definition;
            if (definition != null)
            {
                foreach (string p in definition.Validate()) problems.Add(p);
                if (definition.privacy == LocationPrivacy.Private && root.PassengerSpots.Count > 0)
                    problems.Add($"{root.Id}：Private 地點不能有乘客位置（R18）");
                else if (!definition.hasPassengers && root.PassengerSpots.Count > 0)
                    problems.Add($"{root.Id}：定義檔沒有掛乘客系統，卻放了 {root.PassengerSpots.Count} 個乘客位置");
            }

            Physics.SyncTransforms();
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!(behaviour is IInteractable interactable)) continue;
                string label = $"{root.Id}：{interactable.InteractableName}（{behaviour.transform.position:F2}）";
                if (behaviour.GetComponentInChildren<Collider>() == null)
                {
                    problems.Add(label + " 沒有碰撞體，準心對不到");
                    continue;
                }
                if (behaviour is SeatSpot seat && walkable != null && !walkable.Contains(seat.StandPosition))
                    problems.Add(label + $" 站起來的位置 {seat.StandPosition:F2} 不在可走範圍內");
                // 放了東西的放置點：準心對到的是上面那個東西，檢查它
                Component aimAt = behaviour is IAuditAimTarget stand && stand.AuditAimTarget != null ? stand.AuditAimTarget : behaviour;
                if (walkable != null && !CanAimAt(walkable, aimAt))
                    problems.Add(label + " 從走得到的位置都對不到準心（被擋住或太遠）");
            }
            return problems;
        }

        /// <summary>
        /// 從某個走得到的位置（目標周圍 0.45–1.3 公尺、16 個方向）站著看過去，準心對不對得到這個東西。
        /// 判斷方式和桌面準心一樣（<see cref="DesktopAim"/>，最遠 2 公尺）。
        /// </summary>
        public static bool CanAimAt(IWalkableArea walkable, Component target)
        {
            Collider collider = target.GetComponentInChildren<Collider>();
            if (collider == null) return false;
            Vector3 point = collider.bounds.center;
            float[] radii = { 0.45f, 0.7f, 1.0f, 1.3f };
            for (int r = 0; r < radii.Length; r++)
            {
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * Mathf.PI * 2f / 16f;
                    var stand = new Vector3(point.x + Mathf.Cos(angle) * radii[r], 0f, point.z + Mathf.Sin(angle) * radii[r]);
                    if (!walkable.Contains(stand)) continue;
                    Vector3 eye = stand + Vector3.up * EyeHeight;
                    Vector3 toTarget = point - eye;
                    if (toTarget.magnitude > DesktopAim.Reach - 0.05f) continue;
                    IInteractable aimed = DesktopAim.FindTarget(new Ray(eye, toTarget.normalized));
                    if (aimed != null && ReferenceEquals(aimed, target)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 在可走範圍裡每隔 grid 公尺取一點，檢查站在那裡的人（半徑 0.12 m、高 0.3–1.6 m）會不會插進實心的東西。
        /// 只看地點自己的東西（角色、乘客不算）；不算地板（頂端低於 0.2 m）、很細的東西（扶桿、吊環的桿子：水平方向都小於 8 公分）和拿得起來的東西。
        /// 只支援 <see cref="RectWalkableArea"/>；回傳插進去的位置和東西的名稱（最多 maxReports 筆）。
        /// </summary>
        public static List<string> FindWalkableInsideSolids(LocationRoot root, float grid = 0.25f, int maxReports = 10)
        {
            var reports = new List<string>();
            if (!(root.Walkable is RectWalkableArea area)) return reports;
            Physics.SyncTransforms();
            var hits = new Collider[16];
            foreach (Rect rect in area.Areas)
            {
                for (float x = rect.xMin; x <= rect.xMax + 1e-4f; x += grid)
                {
                    for (float z = rect.yMin; z <= rect.yMax + 1e-4f; z += grid)
                    {
                        var p = new Vector3(x, 0f, z);
                        if (!area.Contains(p)) continue;
                        int count = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.3f, p + Vector3.up * 1.6f, 0.12f, hits,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        for (int i = 0; i < count; i++)
                        {
                            Collider c = hits[i];
                            if (!c.transform.IsChildOf(root.transform)) continue; // 只看地點自己的東西（角色、乘客不算）
                            Bounds b = c.bounds;
                            if (b.max.y < 0.2f) continue;
                            if (b.size.x < 0.08f && b.size.z < 0.08f) continue;
                            if (c.GetComponentInParent<IGrabbable>() != null) continue;
                            reports.Add($"{root.Id}：可走範圍的 ({x:F2}, {z:F2}) 會插進 {c.name}");
                            if (reports.Count >= maxReports) return reports;
                            break;
                        }
                    }
                }
            }
            return reports;
        }
    }
}
