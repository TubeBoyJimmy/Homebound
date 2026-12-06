using UnityEngine;

namespace Homebound.VR
{
    /// <summary>
    /// VR 的舒適設定（2026-12-06 你試玩後的回饋）：轉向方式（每次 30 度／平滑轉向）、手腕狀態面板開不開。
    /// 存在 PlayerPrefs，下次開 VR 還記得；走路速度（左搖桿按下切換）不存，每次都從一般速度開始。
    /// </summary>
    public static class VrComfort
    {
        const string SmoothTurnKey = "Homebound.VR.SmoothTurn";
        const string WristPanelKey = "Homebound.VR.WristPanel";

        /// <summary>平滑轉向（無段式）。預設關（每次轉 30 度，比較不會暈），在 VR 選單切換。</summary>
        public static bool SmoothTurn
        {
            get => PlayerPrefs.GetInt(SmoothTurnKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(SmoothTurnKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>左手手腕上的狀態面板（除錯資訊）。預設關，在 VR 選單打開。</summary>
        public static bool WristPanel
        {
            get => PlayerPrefs.GetInt(WristPanelKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(WristPanelKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }
}
