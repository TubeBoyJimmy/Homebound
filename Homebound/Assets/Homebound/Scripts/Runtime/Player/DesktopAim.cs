using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Player
{
    /// <summary>
    /// 桌面準心：從畫面中心往前找互動對象。
    /// 先用精確的細射線；細射線沒對到可互動的東西，再用半徑 6 公分的粗射線補抓很細的東西（吊環只有 2 公分寬）。
    /// </summary>
    public static class DesktopAim
    {
        public const float Reach = 2.0f;
        public const float Radius = 0.06f;

        public static IInteractable FindTarget(Camera camera)
        {
            if (camera == null) return null;
            return FindTarget(new Ray(camera.transform.position, camera.transform.forward));
        }

        /// <summary>同上，但從任意一條視線找（地點檢查用：從走得到的位置看得到這個東西嗎）。</summary>
        public static IInteractable FindTarget(Ray ray)
        {
            if (Physics.Raycast(ray, out RaycastHit hit, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                IInteractable exact = hit.collider.GetComponentInParent<IInteractable>();
                if (exact != null) return exact;
            }

            if (Physics.SphereCast(ray, Radius, out hit, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.collider.GetComponentInParent<IInteractable>();
            return null;
        }
    }
}
