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

        // ---- 星期六的時刻（2026-12-10）----
        // 星期六早上在家是早上十點；出門之後時鐘往後調到那個去處的時刻。地點照時鐘選白天或晚上的樣子（Locations/SceneTime）：
        // 以前時鐘一整天停在十點，但海邊是夕陽、公園是深夜——時鐘和畫面對不上。

        /// <summary>星期六去咖啡廳打工是幾點到；一個人去百貨（或出門前先去百貨）是幾點到。</summary>
        public const int SaturdayShiftMinute = 10 * 60 + 30;
        public const int SaturdayShoppingMinute = 11 * 60;
        /// <summary>
        /// 星期六回到街上（送她到路口、打工收工、逛完百貨回家）最早是幾點：天已經黑了——街道和你的住處回來時是晚上的樣子。
        /// </summary>
        public const int SaturdayEveningMinute = 19 * 60 + 30;
        /// <summary>沒有列在 <see cref="SaturdayVenueMinute"/> 裡的去處，星期六幾點到。</summary>
        public const int SaturdayDefaultVenueMinute = 14 * 60;

        /// <summary>
        /// 星期六和她出門，幾點到那個去處：照那個地點做成的時刻（山上、水族館、公園是下午；海邊是夕陽；遊樂園是傍晚亮燈的時候；
        /// 餐廳是晚餐）。時鐘只會往後調，不會倒退（先去百貨再去找她，到的時間不會比離開百貨早）。
        /// </summary>
        public static int SaturdayVenueMinute(string venueId)
        {
            switch (venueId)
            {
                case "hill_trail": return 13 * 60 + 30;
                case "aquarium": return 13 * 60 + 30;
                case "park": return 14 * 60;
                case "department_store": return 14 * 60;
                case "cafe": return 15 * 60;
                case "arcade": return 15 * 60;
                case "cinema": return 15 * 60 + 30;
                case "beach": return 17 * 60;
                case "amusement_park": return 17 * 60 + 45;
                case "restaurant": return 18 * 60 + 30;
                default: return SaturdayDefaultVenueMinute;
            }
        }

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
