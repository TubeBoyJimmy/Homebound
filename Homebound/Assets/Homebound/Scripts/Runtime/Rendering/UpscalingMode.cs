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
        /// 原生解析度的抗鋸齒：算圖比例 1.0、關 MSAA，用時間累積的方法（DLSS 的 DLAA → FSR2 → STP；對照用的 URP TAA 要指定）代替 MSAA 4×。
        /// FSR 1.0 在 100% 只有銳化、沒有抗鋸齒，這一檔不用它。
        /// </summary>
        NativeAA = 4,
    }
}
