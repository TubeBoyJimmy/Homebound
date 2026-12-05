using UnityEngine;

namespace Homebound.Runtime
{
    /// <summary>
    /// 舊式 UI（OnGUI）的文字以像素計算，在高 DPI 螢幕上會變得很小
    /// （例如 4K、Windows 縮放 175% 時，14 像素的字只有一般螢幕的一半大）。
    /// 依螢幕 DPI 把 OnGUI 整體放大，讓大小和 Windows 的縮放設定一致；DPI 讀不到時不放大。
    /// </summary>
    public static class UiScale
    {
        /// <summary>Windows 100% 縮放時的 DPI。</summary>
        const float BaseDpi = 96f;

        /// <summary>目前的放大倍率（1–3）。</summary>
        public static float Current
        {
            get
            {
                float dpi = Screen.dpi;
                return dpi > 0f ? Mathf.Clamp(dpi / BaseDpi, 1f, 3f) : 1f;
            }
        }

        /// <summary>
        /// 在 OnGUI 開頭呼叫：之後畫的東西都會放大。
        /// 回傳「放大前的座標」裡的畫面大小，排版要用它，不要直接用 Screen.width、Screen.height。
        /// </summary>
        public static Vector2 Apply()
        {
            float scale = Current;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            return new Vector2(Screen.width / scale, Screen.height / scale);
        }
    }
}
