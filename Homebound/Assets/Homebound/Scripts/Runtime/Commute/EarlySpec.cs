namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 一個人的回家路（第八批 early）的流程和畫面的數字：那一小段什麼時候開始。
    /// 機率、幾天不重複、熟悉度這一類遊戲規則的數字在 Core 的 StoryRules（earlySegmentChance…），每一段的花費在 Core 的 EarlyLife。
    /// </summary>
    public static class EarlySpec
    {
        /// <summary>到了公司站的月台，過幾秒（現實時間）才開始那一段（先讓你看一下月台、確定她不在；離電車進站還有十秒左右）。</summary>
        public const float PlatformDelaySeconds = 1.2f;
        /// <summary>出站走到街上，過幾秒才開始那一段（淡入之後，先看一下街上）。</summary>
        public const float StreetDelaySeconds = 1.5f;
        /// <summary>選了「直接回家」、街上還有那一段時：一到街上就開始。</summary>
        public const float FastStreetDelaySeconds = 0.4f;
    }
}
