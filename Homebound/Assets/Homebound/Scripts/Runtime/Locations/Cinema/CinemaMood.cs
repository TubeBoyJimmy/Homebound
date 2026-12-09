namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 銀幕上現在這一段的氣氛（<see cref="CinemaScreen.Mood"/>）。之後的事件照這個讓她小聲說話。
    /// </summary>
    public enum CinemaMood
    {
        /// <summary>平靜：藍綠色、很慢。</summary>
        Calm,
        /// <summary>明亮：暖色、活潑一點。</summary>
        Bright,
        /// <summary>緊張：暗，偶爾有紅色或白色的光慢慢亮起來。</summary>
        Tense,
    }
}
