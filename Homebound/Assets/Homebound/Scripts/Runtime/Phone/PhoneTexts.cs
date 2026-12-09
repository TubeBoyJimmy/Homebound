using Homebound.Core;

namespace Homebound.Runtime.Phone
{
    /// <summary>
    /// 手機訊息的文字（M5 第四批）。都是草稿，你可以全部改寫。
    /// 什麼時候傳哪一種，規則在 Core（<see cref="PhoneLog.HintFor"/>）和通勤流程（一天結束時依今天發生的事）。
    /// 訊息的文字會存進存檔，改了這裡不會影響舊存檔裡已經收到的訊息。
    /// </summary>
    public static class PhoneTexts
    {
        /// <summary>她當天傳的訊息：今天搭哪個時段（朋友）、哪一班（曖昧以上），或今天不搭。</summary>
        public static string Hint(HintKind kind, DepartureData hers, int day)
        {
            switch (kind)
            {
                case HintKind.Absent:
                    return Pick(day, "今天要去客戶那邊，結束就直接回家，不會搭那條線。", "今天請了特休。你下班路上小心。");
                case HintKind.Period:
                    if (hers == null) return string.Empty;
                    switch (hers.period)
                    {
                        case DeparturePeriod.OnTime:
                            return Pick(day, "今天應該可以準時下班。", "今天的工作不多，應該能準時走。");
                        case DeparturePeriod.Overtime:
                            return Pick(day, "今天要加班，大概九點多才走得了。", "會議拖太久了，今天又要加班……");
                        default:
                            return Pick(day, "今天大概要待到末班車。", "今天要趕東西，可能搭最後一班。");
                    }
                case HintKind.Train:
                    if (hers == null) return string.Empty;
                    string time = GameClock.Format(hers.departureMinute);
                    return Pick(day, $"我今天搭 {time} 那班。月台見？", $"今天是 {time} 的車。先到的人等一下另一個喔。");
                default:
                    return string.Empty;
            }
        }

        /// <summary>交換聯絡方式的那天晚上。</summary>
        public const string AfterContacts = "今天謝謝你。這是我的帳號，以後請多指教。";
        /// <summary>第一次一起去咖啡廳的那天晚上。</summary>
        public const string AfterFirstDate = "到家了。今天很開心，謝謝你陪我去。";
        /// <summary>她婉拒了邀約的那天晚上：拒絕不代表關係變差。</summary>
        public const string AfterInviteRefused = "今天抱歉，真的太累了。下次再約我好嗎？";
        /// <summary>告白成功的那天晚上。</summary>
        public const string AfterConfession = "……今天的事，我到現在心臟還跳得很快。明天見。";
        /// <summary>她說「還不到時候」的那天晚上。</summary>
        public const string AfterConfessionNotYet = "今天謝謝你告訴我。不是敷衍你，我會好好想的。";
        /// <summary>來你家坐過的那天晚上。</summary>
        public const string AfterVisit = "到家了。謝謝你的茶，下次換我請你。";

        /// <summary>之後每次一起去咖啡廳的那天晚上。</summary>
        public static string AfterDate(int day)
        {
            return Pick(day, "到家了。今天也謝謝你。", "今天的蛋糕很好吃。下次換我選位子。", "到家了。晚安，明天見。");
        }

        static string Pick(int day, params string[] variants)
        {
            return variants[((day % variants.Length) + variants.Length) % variants.Length];
        }
    }
}
