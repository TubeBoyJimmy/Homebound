using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>下班時段（DESIGN.md §2.3）。</summary>
    public enum DeparturePeriod { OnTime, Overtime, LastTrain }

    [Serializable]
    public sealed class StationData
    {
        public string id;
        public string displayName;
    }

    [Serializable]
    public sealed class DepartureData
    {
        public string id;
        /// <summary>從起點站（公司站）發車的時刻：當天第幾分鐘。</summary>
        public int departureMinute;
        public DeparturePeriod period;
    }

    /// <summary>路線資料：車站依行車順序排列；segmentMinutes[i] 是第 i 站到第 i+1 站的分鐘數。</summary>
    [Serializable]
    public sealed class TimetableData
    {
        public List<StationData> stations = new List<StationData>();
        public List<int> segmentMinutes = new List<int>();
        public List<DepartureData> departures = new List<DepartureData>();
    }

    /// <summary>路線與班次（DESIGN.md §4.3）。建立時會先檢查資料。</summary>
    public sealed class Timetable
    {
        readonly TimetableData _data;

        public Timetable(TimetableData data)
        {
            var problems = Validate(data);
            if (problems.Count > 0)
                throw new ArgumentException("班表資料有誤：" + string.Join("；", problems));
            _data = data;
        }

        public int StationCount => _data.stations.Count;
        public IReadOnlyList<StationData> Stations => _data.stations;
        public IReadOnlyList<DepartureData> Departures => _data.departures;

        public List<DepartureData> DeparturesIn(DeparturePeriod period)
        {
            var list = new List<DepartureData>();
            foreach (var d in _data.departures)
                if (d.period == period) list.Add(d);
            list.Sort((a, b) => a.departureMinute.CompareTo(b.departureMinute));
            return list;
        }

        public DepartureData FindDeparture(string departureId)
        {
            foreach (var d in _data.departures)
                if (d.id == departureId) return d;
            return null;
        }

        /// <summary>
        /// 抵達第 stationIndex 站的時刻（當天第幾分鐘）。
        /// 末班車可能超過 1440，代表已經跨過午夜。
        /// </summary>
        public int ArrivalMinute(DepartureData departure, int stationIndex)
        {
            if (departure == null) throw new ArgumentNullException(nameof(departure));
            if (stationIndex < 0 || stationIndex >= StationCount)
                throw new ArgumentOutOfRangeException(nameof(stationIndex));
            int minute = departure.departureMinute;
            for (int i = 0; i < stationIndex; i++) minute += _data.segmentMinutes[i];
            return minute;
        }

        public static List<string> Validate(TimetableData data)
        {
            var problems = new List<string>();
            if (data == null)
            {
                problems.Add("沒有班表資料");
                return problems;
            }
            if (data.stations == null || data.stations.Count < 2) problems.Add("至少要有兩個車站");
            int stationCount = data.stations?.Count ?? 0;
            if (data.segmentMinutes == null || data.segmentMinutes.Count != Math.Max(0, stationCount - 1))
                problems.Add("站間分鐘數的數量必須是車站數減一");
            else
            {
                foreach (int m in data.segmentMinutes)
                {
                    if (m <= 0)
                    {
                        problems.Add("站間分鐘數必須大於 0");
                        break;
                    }
                }
            }
            var ids = new HashSet<string>();
            foreach (var d in data.departures ?? new List<DepartureData>())
            {
                if (d == null || string.IsNullOrEmpty(d.id) || !ids.Add(d.id))
                    problems.Add($"班次 id 空白或重複：{d?.id}");
                else if (d.departureMinute < 0 || d.departureMinute >= GameClock.MinutesPerDay)
                    problems.Add($"班次 {d.id} 的發車時刻超出 0–1439");
            }
            return problems;
        }
    }
}
