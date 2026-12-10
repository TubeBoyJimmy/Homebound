using UnityEngine;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 日常的小事（第八批 W4-A daily）在場景裡的數字：觀察的距離和角度、海報掛在哪裡、她今天很糟時站得多遠、雨的粒子有多少。
    /// 加分、機率、上限這一類遊戲規則的數字在 Core 的 StoryRules（不在這裡）。
    /// </summary>
    public static class DailySpec
    {
        // ---- 觀察 ----

        /// <summary>
        /// 太近不算（R13 的個人空間照舊）：她的走路範圍半徑是 0.6 公尺（CharacterPresence.DefaultKeepOutRadius），
        /// 再留 0.4 公尺——看著她要在 1 公尺外，不能湊上去盯著看。
        /// </summary>
        public const float ObserveMinDistance = 1.0f;
        /// <summary>太遠也不算（和她的視線系統一樣：8 公尺以外她不會注意到你）。</summary>
        public const float ObserveMaxDistance = 8f;
        /// <summary>畫面中心（VR 是頭的方向）離她的頭幾度以內算在看她（和她的視線系統一樣）。</summary>
        public const float ObserveAngleDegrees = 12f;
        /// <summary>沒有模型（膠囊）時她的頭的高度。</summary>
        public const float PlaceholderHeadHeight = 1.45f;
        /// <summary>
        /// 注意到之後（畫面下方那一句旁白讀得完），過了這麼久她才發現你在看：看回來、點個頭（熟了之後說一句）；
        /// 再過一下子那件小事就結束（收起鑰匙、闔上書、把罐子收起來）。
        /// </summary>
        public const float NoticeLineDelay = 4.5f;
        public const float HabitEndDelay = 6.5f;

        // ---- 月台的海報（公司站；掛在樓梯井 +X 那一側的外牆上，面向 2 號線那一邊的通道）----

        /// <summary>海報中心的高度（B0 直式：下緣約 0.82 公尺、上緣約 2.28 公尺）。</summary>
        public const float PosterCenterY = 1.55f;
        /// <summary>三張海報的 z（水母特展、那部電影、冬裝的廣告），從樓梯口往裡面排。</summary>
        public static readonly float[] PosterZs = { -6.9f, -5.6f, -4.3f };
        /// <summary>海報貼在牆面外 1 公分。</summary>
        public static float PosterX => StationPlatformSpec.ShaftHalfWidth + 0.01f;
        public static Vector3 PosterNormal => Vector3.right;

        /// <summary>第 i 張海報的中心（月台的座標）。</summary>
        public static Vector3 PosterCenter(int i) => new Vector3(PosterX, PosterCenterY, PosterZs[Mathf.Clamp(i, 0, PosterZs.Length - 1)]);

        // ---- 她今天很糟 ----

        /// <summary>她今天很糟的時候，站得比平常遠一點：沿著月台往遠離樓梯口的方向退開這麼多（公尺）。</summary>
        public const float BadDayStepAway = 3.0f;

        // ---- 雨 ----

        /// <summary>雨的粒子：一個區域最多幾顆（之後要在 VR 頭盔裡跑：數量有上限）、不透明度、每秒落下的速度、雨絲的長度。</summary>
        public const int RainMaxParticles = 700;
        public const float RainRatePerSquareMeter = 2.2f;
        public const float RainAlpha = 0.22f;
        public const float RainFallSpeed = 8.5f;
        public const float RainStreakLength = 0.35f;
        /// <summary>街上的雨：跟著玩家的一個盒子（寬、深、高）。</summary>
        public static readonly Vector3 StreetRainBox = new Vector3(22f, 0.5f, 22f);
        public const float StreetRainHeight = 7f;
        /// <summary>電車上：車窗外兩側的雨（離車身多遠、範圍）。</summary>
        public const float TrainRainOutside = 0.35f;
        public const float TrainRainDepth = 2.5f;
        /// <summary>車在跑的時候雨絲往後斜（每秒往後幾公尺）。</summary>
        public const float TrainRainSlant = 7f;
        /// <summary>雨從第幾站開始下（出發的那一站是 0）。</summary>
        public const int RainStartsAfterStations = 2;
        /// <summary>路面的濕：一層很淡、很亮的面（反光）的不透明度和光滑度。</summary>
        public const float WetAlpha = 0.28f;
        public const float WetSmoothness = 0.92f;
    }
}
