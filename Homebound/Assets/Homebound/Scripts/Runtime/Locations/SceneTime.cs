using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Locations
{
    /// <summary>一天裡的哪一段：地點照它選晚上或白天的樣子（<see cref="SceneTime"/>）。</summary>
    public enum DayPhase
    {
        /// <summary>晚上（18:15–隔天 06:00）：平日下班的通勤全部在這一段；原本的地點都是照這一段做的。</summary>
        Night,
        /// <summary>早上（06:00–11:30）：星期六在住處選今天要做什麼、上午的打工。</summary>
        Morning,
        /// <summary>下午（11:30–16:30）：星期六的約會（公園、咖啡廳）。</summary>
        Afternoon,
        /// <summary>傍晚（16:30–18:15）：太陽很低、偏橘。</summary>
        Dusk,
    }

    /// <summary>
    /// 現在是一天裡的哪一段（第八批 W4-F：星期六是可以玩的一天，早期照夜晚做的地點要有白天的樣子）。
    /// <list type="bullet">
    /// <item>照遊戲的時鐘（<see cref="GameClock.MinuteOfDay"/>，從 <see cref="GameRoot.State"/> 讀）決定。地點建出來的時候讀一次；
    /// 時鐘被流程直接設定的時候（例如星期五睡覺之後時鐘跳到星期六 10:00，住處不會重建）地點自己的元件會再讀（見各地點的 *Daylight）。</item>
    /// <item>時鐘在地點建好之前就有了：GameRoot 在 Awake 建立遊戲狀態（新遊戲是第 0 天 18:40），Start 才建第一個地點；
    /// 換地點（LocationSwitcher）時時鐘一直都在。</item>
    /// <item>沒有時鐘時是晚上：編輯器裡單獨開地點（沒有 Play Mode）、EditMode 的測試、PlayMode 測試直接建地點（沒有 GameRoot）。
    /// 所以現有的測試、預覽、參觀模式（新的遊戲狀態，時鐘是 18:40）看到的都和以前一模一樣。</item>
    /// <item>可以蓋掉（<see cref="Override"/>）：測試、截圖工具用；每次進 Play Mode 都清掉。</item>
    /// </list>
    /// 平日下班的時刻表（Content/Transit/Line.asset）最早一班是 18:40 發車（月台 18:37），都在 <see cref="NightStartMinute"/> 之後。
    /// 「選下班時間」的時候時鐘是 17:30（CommuteLoop.NextDayStartMinute），那時候不會建地點（住處在睡覺前就建好了，讀檔是從月台開始）；
    /// 住處把傍晚當成晚上（<see cref="HisRoomDaylight"/>），所以時鐘跳到 17:30 時住處的樣子也不會變。
    /// </summary>
    public static class SceneTime
    {
        /// <summary>早上從 06:00 開始（交辦只說「11:30 以前」；末班車過了午夜才到家，那時候還是晚上）。</summary>
        public const int MorningStartMinute = 6 * 60;
        public const int AfternoonStartMinute = 11 * 60 + 30;
        public const int DuskStartMinute = 16 * 60 + 30;
        /// <summary>晚上從 18:15 開始：比最早的班次（18:40 發車、18:37 到月台）早。</summary>
        public const int NightStartMinute = 18 * 60 + 15;

        /// <summary>蓋掉時鐘（測試、截圖工具用）；null 時照時鐘。</summary>
        public static DayPhase? Override { get; set; }

        static GameRoot s_root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            s_root = null;
        }

        /// <summary>現在是哪一段：有 <see cref="Override"/> 用它，再來照時鐘，沒有時鐘是晚上。</summary>
        public static DayPhase Current
        {
            get
            {
                if (Override.HasValue) return Override.Value;
                return TryGetClock(out GameClock clock) ? PhaseAt(clock.MinuteOfDay) : DayPhase.Night;
            }
        }

        /// <summary>當天第幾分鐘是哪一段（超出 0–1439 的照一天 24 小時繞回來）。</summary>
        public static DayPhase PhaseAt(int minuteOfDay)
        {
            int m = ((minuteOfDay % GameClock.MinutesPerDay) + GameClock.MinutesPerDay) % GameClock.MinutesPerDay;
            if (m < MorningStartMinute) return DayPhase.Night;
            if (m < AfternoonStartMinute) return DayPhase.Morning;
            if (m < DuskStartMinute) return DayPhase.Afternoon;
            if (m < NightStartMinute) return DayPhase.Dusk;
            return DayPhase.Night;
        }

        /// <summary>早上或下午（太陽高掛的白天）。</summary>
        public static bool IsDaytime(DayPhase phase) => phase == DayPhase.Morning || phase == DayPhase.Afternoon;

        /// <summary>
        /// 遊戲的時鐘（Play Mode 裡、有 GameRoot 而且遊戲狀態建好了）。GameRoot 記下來，刪掉了（換場景、測試清場）再找一次；
        /// 地點的元件每 <see cref="PollSeconds"/> 秒才來問一次，所以沒有 GameRoot 時（測試直接建的地點）也不會每幀都找。
        /// </summary>
        public static bool TryGetClock(out GameClock clock)
        {
            clock = null;
            if (!Application.isPlaying) return false;
            if (s_root == null) s_root = Object.FindAnyObjectByType<GameRoot>();
            if (s_root == null || s_root.State == null) return false;
            clock = s_root.State.Clock;
            return clock != null;
        }

        /// <summary>地點的元件多久看一次時鐘（秒，不受時間縮放影響）。</summary>
        public const float PollSeconds = 0.25f;
    }
}
