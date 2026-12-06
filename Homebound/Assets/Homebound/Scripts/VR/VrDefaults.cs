using UnityEngine;

namespace Homebound.VR
{
    /// <summary>
    /// VR 玩家的預設素材：場景裡沒有 <see cref="VrSceneOptions"/> 時用（例如在通勤場景按 F12 切到 VR）。
    /// 放在 Content/VR/Resources/VrDefaults.asset，建立 VR 玩家時才載入（不放在靜態欄位裡，換場景時不會被清掉）。
    /// </summary>
    public sealed class VrDefaults : ScriptableObject
    {
        public const string ResourcePath = "VrDefaults";

        [Tooltip("移動時畫面邊緣變暗、換地點時淡出淡入（XRI Starter Assets 範例的 TunnelingVignette.prefab）")]
        [SerializeField] GameObject tunnelingVignettePrefab;

        public GameObject TunnelingVignettePrefab => tunnelingVignettePrefab;

        /// <summary>設定素材（建立預設檔的工具用）。</summary>
        public void SetPrefabs(GameObject tunnelingVignette)
        {
            tunnelingVignettePrefab = tunnelingVignette;
        }

        public static VrDefaults Load() => Resources.Load<VrDefaults>(ResourcePath);
    }
}
