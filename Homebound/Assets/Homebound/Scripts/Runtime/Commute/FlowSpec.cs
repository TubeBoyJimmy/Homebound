using UnityEngine;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 第八批第三波（flow：把星期六、新去處、買和送、打工接進流程）的數字。規則的數字（一次約會做幾件事、打工一杯多少、放鴿子的信任）
    /// 在 Core 的 StoryRules；這裡只有流程和畫面的數字。
    /// </summary>
    public static class FlowSpec
    {
        /// <summary>星期六從幾點開始（在你的住處選「今天要做什麼」）。只是時鐘上的數字：去處的燈光照各自的地點。</summary>
        public const int SaturdayStartMinute = 10 * 60;

        /// <summary>
        /// 星期六去咖啡廳打工，最多幾張點單（推估：點單大約每一兩分鐘一張，做一杯義式或手沖要兩三分鐘，六杯大約是實際玩二十分鐘，
        /// 和平日一趟通勤差不多；做完六杯就自動收工）。
        /// </summary>
        public const int ShiftMaxOrders = 6;

        /// <summary>提示的秒數：一般、比較長的（星期六的選單、打工的說明）。</summary>
        public const float HintSeconds = 6f;
        public const float LongHintSeconds = 10f;

        // ---- 活動點的標記 ----

        /// <summary>地上的圓圈：內半徑、外半徑（公尺）、離地多高（避免和地板重疊閃爍）。</summary>
        public const float MarkerRingInner = 0.40f;
        public const float MarkerRingOuter = 0.46f;
        public const float MarkerRingLift = 0.012f;
        /// <summary>看不見的柱子（準心的目標）：寬、高（公尺）。比兩個人站的範圍小一點，不擋住旁邊的東西。</summary>
        public const float MarkerColliderWidth = 0.9f;
        public const float MarkerColliderHeight = 1.9f;
        /// <summary>圓圈的顏色：暖白（像地上的一圈燈），做過的事變暗。</summary>
        public static readonly Color MarkerColor = new Color(1.0f, 0.84f, 0.52f);
        public static readonly Color MarkerDimColor = new Color(0.35f, 0.30f, 0.22f);

        /// <summary>
        /// 兩個人就位時，玩家離她至少多遠（水平，公尺）：活動點的合約允許 0.5 公尺，但個人空間（R13）的判斷是頭離她 0.35 公尺；
        /// 放的時候再留一點，太近就沿著兩個人的連線往外移。
        /// </summary>
        public const float ActivityMinApart = 0.62f;
        /// <summary>
        /// 坐著做的那件事做完、你站起來的時候，離活動點的站位超過這麼遠（公尺）就把兩個人帶回站位
        /// （摩天輪的車廂在很遠的另一個佈景裡；攤位旁的長椅離站位一兩公尺，不用帶）。
        /// </summary>
        public const float ReturnFromSeatDistance = 4f;
    }
}
