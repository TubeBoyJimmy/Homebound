using System;

namespace Homebound.Core
{
    /// <summary>
    /// 一天的通勤計畫（M5 第二批）：玩家選了哪一班車、她今天搭不搭同一班、每一站幾點到。
    /// <list type="bullet">
    /// <item>「今天是哪一天」固定在出發那天（<see cref="Day"/>）：末班車過了午夜才到站，乘客、她的行程、事件用的都還是出發那天。</item>
    /// <item>時段照出發的班次（<see cref="Period"/>），不看到站時的時刻（過了午夜的 00:05 不能算成「準時下班」）。</item>
    /// <item>時刻用「出發那天的第幾分鐘」表示，過了午夜就會超過 1440；要設定時鐘時用 <see cref="ToClock"/> 換算。</item>
    /// </list>
    /// 路線是單向的：第 0 站是公司站，最後一站是住家站。
    /// </summary>
    public sealed class CommuteDayPlan
    {
        readonly Timetable _timetable;

        public int Seed { get; }
        public int Day { get; }
        public DepartureData Departure { get; }
        public DeparturePeriod Period => Departure.period;
        /// <summary>她今天搭的班次；這天她不搭時是 null。</summary>
        public DepartureData HeroineDeparture { get; }
        /// <summary>她今天搭的是不是同一班車（同一班才會在月台和車廂遇到她）。</summary>
        public bool HeroineRides => HeroineDeparture != null && HeroineDeparture.id == Departure.id;

        public int OriginStation => 0;
        public int HomeStation => _timetable.StationCount - 1;
        public int StationCount => _timetable.StationCount;

        public CommuteDayPlan(Timetable timetable, CommuteSchedule heroine, int seed, int day, string departureId)
        {
            _timetable = timetable ?? throw new ArgumentNullException(nameof(timetable));
            if (day < 0) throw new ArgumentOutOfRangeException(nameof(day), "天數不能是負的");
            Departure = timetable.FindDeparture(departureId) ?? throw new ArgumentException($"班表裡沒有班次 {departureId}", nameof(departureId));
            if (timetable.StationCount < 2) throw new ArgumentException("路線至少要有兩站", nameof(timetable));
            Seed = seed;
            Day = day;
            HeroineDeparture = heroine?.DepartureOn(seed, day);
        }

        /// <summary>這班車到第 stationIndex 站的時刻（出發那天的第幾分鐘，可能超過 1440）。第 0 站是發車時刻。</summary>
        public int ArrivalMinute(int stationIndex)
        {
            if (stationIndex < 0 || stationIndex >= StationCount) throw new ArgumentOutOfRangeException(nameof(stationIndex));
            return _timetable.ArrivalMinute(Departure, stationIndex);
        }

        public string StationName(int stationIndex)
        {
            if (stationIndex < 0 || stationIndex >= StationCount) throw new ArgumentOutOfRangeException(nameof(stationIndex));
            return _timetable.Stations[stationIndex].displayName;
        }

        /// <summary>把「出發那天的第幾分鐘」換成時鐘的（第幾天、當天第幾分鐘）；過了午夜就是隔天。</summary>
        public (int day, int minuteOfDay) ToClock(int minuteOfCommuteDay)
        {
            if (minuteOfCommuteDay < 0) throw new ArgumentOutOfRangeException(nameof(minuteOfCommuteDay));
            return (Day + minuteOfCommuteDay / GameClock.MinutesPerDay, minuteOfCommuteDay % GameClock.MinutesPerDay);
        }

        /// <summary>出發的月台（等車時）的事件時段 id：同一天、同一班車才相同，和每一段的 id 不重複。</summary>
        public string PlatformSlotId => $"d{Day}:{Departure.id}:platform";

        /// <summary>第 segment 段（第 segment 站到下一站之間）的事件時段 id：同一天、同一班車、同一段才相同。</summary>
        public string SegmentSlotId(int segment)
        {
            if (segment < 0 || segment >= StationCount - 1) throw new ArgumentOutOfRangeException(nameof(segment));
            return $"d{Day}:{Departure.id}:s{segment}";
        }
    }
}
