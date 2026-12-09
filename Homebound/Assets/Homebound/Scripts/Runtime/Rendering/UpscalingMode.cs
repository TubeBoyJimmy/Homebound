namespace Homebound.Runtime.Rendering
{
    /// <summary>
    /// 超解析度的模式（<see cref="UpscalingSettings"/>）：關＝原生解析度（預設，和現在一樣）；品質／平衡／效能＝算圖比例 0.77／0.67／0.5。
    /// </summary>
    public enum UpscalingMode
    {
        Off = 0,
        Quality = 1,
        Balanced = 2,
        Performance = 3,
    }
}
