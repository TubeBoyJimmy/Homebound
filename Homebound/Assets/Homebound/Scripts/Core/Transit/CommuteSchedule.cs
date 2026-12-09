using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    [Serializable]
    public sealed class PeriodWeight
    {
        public DeparturePeriod period;
        public int weight;
        /// <summary>
        /// 這個時段她慣用的班次（班次 id）；空白＝沒有慣用的，同一個時段裡平均抽。
        /// 照慣例搭的比例是 <see cref="CommuteScheduleData.usualPercent"/>。
        /// </summary>
        public string usualDepartureId = string.Empty;
    }

    /// <summary>某個星期幾的通勤習慣：各時段的權重，加上「這天不搭」的權重。</summary>
    [Serializable]
    public sealed class WeekdayPlan
    {
        public Weekday weekday;
        public int absentWeight;
        public List<PeriodWeight> periods = new List<PeriodWeight>();
    }

    [Serializable]
    public sealed class CommuteScheduleData
    {
        public string characterId;
        /// <summary>
        /// 照慣例搭「慣用班次」的比例（百分比，0–100）；0＝不用慣用班次（原本的做法：同一個時段裡平均抽）。
        /// 2026-12-09 模擬之後訂 85：平均抽的時候，每天都搭 18:40 的玩家只有兩成的日子遇得到她，走到「朋友」的中位數要十週半。
        /// </summary>
        public int usualPercent;
        public List<WeekdayPlan> plans = new List<WeekdayPlan>();
    }

    /// <summary>
    /// 角色的通勤行程（DESIGN.md §2.4）：固定的星期模式加一點隨機。
    /// 隨機由存檔種子和日期決定，所以同一份存檔的同一天，結果永遠相同。
    /// 「搭不搭、哪個時段」先抽一次；同一個時段裡搭哪一班再抽：有慣用班次時大多搭那一班（你才摸得出規律），偶爾搭別班。
    /// </summary>
    public sealed class CommuteSchedule
    {
        readonly CommuteScheduleData _data;
        readonly Timetable _timetable;

        public CommuteSchedule(CommuteScheduleData data, Timetable timetable)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _timetable = timetable ?? throw new ArgumentNullException(nameof(timetable));
            if (string.IsNullOrEmpty(data.characterId))
                throw new ArgumentException("通勤行程必須指定角色 id");
            if (data.usualPercent < 0 || data.usualPercent > 100)
                throw new ArgumentException("照慣例搭的比例必須在 0–100 之間");
            foreach (var plan in data.plans)
            {
                if (plan == null || plan.periods == null) continue;
                foreach (var p in plan.periods)
                {
                    if (p == null || string.IsNullOrEmpty(p.usualDepartureId)) continue;
                    DepartureData usual = timetable.FindDeparture(p.usualDepartureId);
                    if (usual == null || usual.period != p.period)
                        throw new ArgumentException($"{plan.weekday} 的慣用班次 {p.usualDepartureId} 不在班表裡，或不是這個時段的班次");
                }
            }
        }

        public string CharacterId => _data.characterId;

        /// <summary>這一天她搭哪一班車；回傳 null 代表這天不搭這條線。</summary>
        public DepartureData DepartureOn(int seed, int day)
        {
            WeekdayPlan plan = PlanFor(GameClock.WeekdayOf(day));
            if (plan == null) return null;

            int total = Math.Max(0, plan.absentWeight);
            foreach (var p in plan.periods) total += Math.Max(0, p.weight);
            if (total <= 0) return null;

            var rng = DeterministicRandom.For(seed, day, "commute:" + _data.characterId);
            int roll = rng.NextInt(0, total);
            if (roll < Math.Max(0, plan.absentWeight)) return null;
            roll -= Math.Max(0, plan.absentWeight);

            foreach (var p in plan.periods)
            {
                int w = Math.Max(0, p.weight);
                if (roll < w)
                {
                    List<DepartureData> candidates = _timetable.DeparturesIn(p.period);
                    return candidates.Count == 0 ? null : PickWithin(candidates, p.usualDepartureId, rng);
                }
                roll -= w;
            }
            return null;
        }

        /// <summary>
        /// 同一個時段裡挑一班：沒有慣用班次（或比例是 0）時平均抽，亂數的用法和加慣用班次之前一樣；
        /// 有的話，照比例搭慣用的那一班，其餘平均分給同時段的其他班次。
        /// </summary>
        DepartureData PickWithin(List<DepartureData> candidates, string usualDepartureId, DeterministicRandom rng)
        {
            DepartureData usual = null;
            if (_data.usualPercent > 0 && !string.IsNullOrEmpty(usualDepartureId))
                foreach (DepartureData c in candidates)
                    if (c.id == usualDepartureId) usual = c;
            if (usual == null) return candidates[rng.NextInt(0, candidates.Count)];
            if (candidates.Count == 1 || rng.NextInt(0, 100) < _data.usualPercent) return usual;
            var others = new List<DepartureData>();
            foreach (DepartureData c in candidates)
                if (c != usual) others.Add(c);
            return others[rng.NextInt(0, others.Count)];
        }

        WeekdayPlan PlanFor(Weekday weekday)
        {
            foreach (var plan in _data.plans)
                if (plan.weekday == weekday) return plan;
            return null;
        }
    }
}
