namespace Homebound.Runtime.Rendering
{
    /// <summary>
    /// 超解析度的模式（<see cref="UpscalingSettings"/>）：關＝原生解析度（預設，和現在一樣）；品質／平衡／效能＝算圖比例 0.77／0.67／0.5；
    /// 原生抗鋸齒＝算圖比例 1.0、不放大，只用時間累積的方法當抗鋸齒。
    /// 數值不能改（除錯面板、存下來的設定靠它）；新的檔位往後加。
    /// </summary>
    public enum UpscalingMode
    {
        Off = 0,
        Quality = 1,
        Balanced = 2,
        Performance = 3,
        /// <summary>
        /// 原生解析度的抗鋸齒：算圖比例 1.0、關 MSAA，用時間累積的方法（DLSS 的 DLAA → STP → FSR2；對照用的 URP TAA 要指定）代替 MSAA 4×。
        /// FSR 1.0 在 100% 只有銳化、沒有抗鋸齒，這一檔不用它。
        /// </summary>
        NativeAA = 4,
        /// <summary>
        /// 自動（設定的預設值，2026-12-10 使用者的決定）：這台電腦支援 DLSS 時＝<see cref="Quality"/>＋DLSS；不支援時＝<see cref="NativeAA"/>（STP）。
        /// 理由（使用者原話）：「大部分人硬體不像我這麼好，自動預設若支援DLSS的話應該改成DLSS (品質)，電腦好的自己再去改原生解析度」。
        /// 只是設定裡的一個選項：<see cref="UpscalingSettings.Current"/> 永遠是實際套用的那一檔，不會是 Auto。
        /// </summary>
        Auto = 5,
    }
}
