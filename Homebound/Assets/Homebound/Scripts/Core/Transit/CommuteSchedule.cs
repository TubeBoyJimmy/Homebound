using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    [Serializable]
    public sealed class PeriodWeight
    {
        public DeparturePeriod period;
        public int weight;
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
        public List<WeekdayPlan> plans = new List<WeekdayPlan>();
    }

    /// <summary>
    /// 角色的通勤行程（DESIGN.md §2.4）：固定的星期模式加一點隨機。
    /// 隨機由存檔種子和日期決定，所以同一份存檔的同一天，結果永遠相同。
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
                    return candidates.Count == 0 ? null : candidates[rng.NextInt(0, candidates.Count)];
                }
                roll -= w;
            }
            return null;
        }

        WeekdayPlan PlanFor(Weekday weekday)
        {
            foreach (var plan in _data.plans)
                if (plan.weekday == weekday) return plan;
            return null;
        }
    }
}
