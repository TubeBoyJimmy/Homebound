using UnityEngine;

namespace Homebound.VR
{
    /// <summary>
    /// VR 場景的設定（放在 Scenes/VR.unity）：移動暗角和模擬器用的素材，以及「沒有頭盔時用模擬器」。
    /// 素材由場景直接引用（不用 Resources.Load：沒有物件引用的資源可能在載入場景後被清掉，見 GameRoot 的說明）。
    /// 場景裡沒有這個元件時，VR 玩家照樣可以用，只是沒有移動暗角和換地點的淡出淡入。
    /// </summary>
    public sealed class VrSceneOptions : MonoBehaviour
    {
        [Tooltip("勾選：不啟動 VR 執行環境，改用 XRI 的模擬器（鍵盤滑鼠扮演頭盔和兩支手把），沒有頭盔時在 Editor 裡測試用。平常不要勾")]
        [SerializeField] bool simulateWithoutHeadset;

        [Tooltip("移動時畫面邊緣變暗、換地點時淡出淡入（XRI Starter Assets 範例的 TunnelingVignette.prefab）")]
        [SerializeField] GameObject tunnelingVignettePrefab;

        [Tooltip("XRI 的模擬器（XR Interaction Simulator 範例的 prefab），只在勾選模擬時使用")]
        [SerializeField] GameObject interactionSimulatorPrefab;

        public bool SimulateWithoutHeadset
        {
            get => simulateWithoutHeadset;
            set => simulateWithoutHeadset = value;
        }

        public GameObject TunnelingVignettePrefab => tunnelingVignettePrefab;
        public GameObject InteractionSimulatorPrefab => interactionSimulatorPrefab;

        /// <summary>設定素材（建立 VR 場景的工具、測試用）。</summary>
        public void SetPrefabs(GameObject tunnelingVignette, GameObject interactionSimulator)
        {
            tunnelingVignettePrefab = tunnelingVignette;
            interactionSimulatorPrefab = interactionSimulator;
        }
    }
}
