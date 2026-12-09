using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 地點裡「兩個人可以一起做一件事」的位置（第八批，DESIGN.md §5 M5「第八批」）：
    /// 例如水族館的大水槽前、遊樂園的摩天輪、海邊看夕陽的欄杆、電玩場所的夾娃娃機。
    /// <para>
    /// 地點的建造器用 <see cref="Create"/> 放好；之後約會的流程照 <see cref="ActivityId"/> 找到它，
    /// 把兩個人帶到各自的位置（或座位）、面向 <see cref="LookTarget"/>，再開始那件事的對話。
    /// 這個元件只是資料：不含任何玩法，也不會自己動。位置都是地點座標（地點一律建在世界原點）。
    /// </para>
    /// <para>
    /// 合約：
    /// <list type="bullet">
    /// <item><c>activityId</c> 用小寫英文、數字和底線，同一個地點裡不重複（例如 <c>big_tank</c>、<c>ferris_wheel</c>）。</item>
    /// <item>兩個人的位置都要在地點的可走範圍裡（或是有座位：填座位物件的名稱），彼此相距 0.5–1.2 公尺（並肩或斜對面，不重疊）。</item>
    /// <item><see cref="PhotoCamera"/> 是拍照時建議的鏡頭位置：離地至少 1.2 公尺、不往上仰超過 10 度（公共地點的規則，R16），
    /// 從這裡看得到女主角的上半身和她背後的景。</item>
    /// </list>
    /// </para>
    /// </summary>
    public sealed class ActivitySpot : MonoBehaviour
    {
        public const string ObjectPrefix = "Activity_";
        /// <summary>拍照的鏡頭離地至少這麼高（公尺）。</summary>
        public const float MinPhotoCameraHeight = 1.2f;

        [SerializeField] string activityId;
        [SerializeField] string displayName;
        [SerializeField] string playerSeatName;
        [SerializeField] string heroineSeatName;
        [SerializeField] Transform playerStand;
        [SerializeField] Transform heroineStand;
        [SerializeField] Transform lookTarget;
        [SerializeField] Transform photoCamera;

        public string ActivityId => activityId;
        /// <summary>給人看的名稱（台灣繁體中文，例如「大水槽」）。</summary>
        public string DisplayName => displayName;
        /// <summary>玩家站的位置和面向（坐著的活動：座位旁邊可以站的位置）。</summary>
        public Transform PlayerStand => playerStand;
        /// <summary>女主角站的位置和面向。</summary>
        public Transform HeroineStand => heroineStand;
        /// <summary>兩個人看的東西（水槽、夕陽、機台的螢幕…）。</summary>
        public Transform LookTarget => lookTarget;
        /// <summary>拍照時建議的鏡頭位置和方向。</summary>
        public Transform PhotoCamera => photoCamera;
        /// <summary>坐著的活動：玩家的座位物件名稱（SeatSpot 所在的物件）；站著的活動是空字串。</summary>
        public string PlayerSeatName => playerSeatName ?? string.Empty;
        /// <summary>坐著的活動：女主角的座位物件名稱；站著的活動是空字串。</summary>
        public string HeroineSeatName => heroineSeatName ?? string.Empty;
        public bool IsSeated => !string.IsNullOrEmpty(playerSeatName) || !string.IsNullOrEmpty(heroineSeatName);

        /// <summary>
        /// 在地點裡放一個活動點。位置是地點座標、站的位置放在地板上（y = 0）；yaw 是面向（度，0 = +Z）。
        /// photoCameraPosition 的高度低於 <see cref="MinPhotoCameraHeight"/> 時會被抬到那個高度。
        /// </summary>
        public static ActivitySpot Create(Transform locationRoot, string activityId, string displayName,
            Vector3 playerPosition, float playerYaw, Vector3 heroinePosition, float heroineYaw,
            Vector3 lookTargetPosition, Vector3 photoCameraPosition, string playerSeatName = "", string heroineSeatName = "")
        {
            var go = new GameObject(ObjectPrefix + activityId);
            go.transform.SetParent(locationRoot, false);
            var spot = go.AddComponent<ActivitySpot>();
            spot.activityId = activityId;
            spot.displayName = displayName;
            spot.playerSeatName = playerSeatName ?? string.Empty;
            spot.heroineSeatName = heroineSeatName ?? string.Empty;
            spot.playerStand = Child(go.transform, "PlayerStand", new Vector3(playerPosition.x, 0f, playerPosition.z), Quaternion.Euler(0f, playerYaw, 0f));
            spot.heroineStand = Child(go.transform, "HeroineStand", new Vector3(heroinePosition.x, 0f, heroinePosition.z), Quaternion.Euler(0f, heroineYaw, 0f));
            spot.lookTarget = Child(go.transform, "LookTarget", lookTargetPosition, Quaternion.identity);
            Vector3 camera = photoCameraPosition;
            if (camera.y < MinPhotoCameraHeight) camera.y = MinPhotoCameraHeight;
            // 鏡頭對著女主角胸口的高度（上半身入鏡）
            Vector3 aim = new Vector3(heroinePosition.x, 1.25f, heroinePosition.z) - camera;
            spot.photoCamera = Child(go.transform, "PhotoCamera", camera, aim.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(aim.normalized, Vector3.up) : Quaternion.identity);
            return spot;
        }

        static Transform Child(Transform parent, string name, Vector3 localPosition, Quaternion localRotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            return go.transform;
        }

        /// <summary>這個地點裡的某個活動點（沒有就是 null）。</summary>
        public static ActivitySpot Find(Transform locationRoot, string activityId)
        {
            if (locationRoot == null || string.IsNullOrEmpty(activityId)) return null;
            foreach (ActivitySpot spot in locationRoot.GetComponentsInChildren<ActivitySpot>(true))
                if (spot != null && spot.activityId == activityId) return spot;
            return null;
        }

        /// <summary>這個地點裡全部的活動點（照建立的順序）。</summary>
        public static List<ActivitySpot> All(Transform locationRoot)
        {
            var list = new List<ActivitySpot>();
            if (locationRoot != null) list.AddRange(locationRoot.GetComponentsInChildren<ActivitySpot>(true));
            return list;
        }

        /// <summary>
        /// 檢查這個活動點（地點的測試用）；回傳問題的清單（空的代表沒問題）：id 的格式、兩個人的距離、拍照鏡頭的高度和仰角。
        /// </summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            string who = $"活動點「{activityId}」";
            if (string.IsNullOrEmpty(activityId) || !System.Text.RegularExpressions.Regex.IsMatch(activityId, "^[a-z0-9_]+$"))
                problems.Add($"{who}：id 只能用小寫英文、數字和底線");
            if (string.IsNullOrEmpty(displayName)) problems.Add($"{who}：沒有給人看的名稱");
            if (playerStand == null || heroineStand == null || lookTarget == null || photoCamera == null)
            {
                problems.Add($"{who}：位置沒有建齊");
                return problems;
            }
            float apart = Vector3.Distance(playerStand.position, heroineStand.position);
            if (apart < 0.5f || apart > 1.2f) problems.Add($"{who}：兩個人相距 {apart:F2} 公尺（要在 0.5–1.2 之間）");
            if (photoCamera.position.y < MinPhotoCameraHeight - 1e-3f) problems.Add($"{who}：拍照的鏡頭離地 {photoCamera.position.y:F2} 公尺（至少 {MinPhotoCameraHeight}）");
            float pitchUp = Mathf.Asin(Mathf.Clamp(photoCamera.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            if (pitchUp > 10f) problems.Add($"{who}：拍照的鏡頭往上仰 {pitchUp:F0} 度（最多 10 度）");
            return problems;
        }
    }
}
