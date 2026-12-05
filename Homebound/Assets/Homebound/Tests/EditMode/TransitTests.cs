using System;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>班表與通勤行程（DESIGN.md §2.3、§2.4）。</summary>
    public class TransitTests
    {
        static TimetableData Line()
        {
            var data = new TimetableData();
            foreach (string id in new[] { "office", "s2", "s3", "s4", "home" })
                data.stations.Add(new StationData { id = id, displayName = id });
            data.segmentMinutes.AddRange(new[] { 3, 4, 2, 5 });
            data.departures.Add(new DepartureData { id = "on_1910", departureMinute = 19 * 60 + 10, period = DeparturePeriod.OnTime });
            data.departures.Add(new DepartureData { id = "on_1840", departureMinute = 18 * 60 + 40, period = DeparturePeriod.OnTime });
            data.departures.Add(new DepartureData { id = "ot_2215", departureMinute = 22 * 60 + 15, period = DeparturePeriod.Overtime });
            data.departures.Add(new DepartureData { id = "last_2350", departureMinute = 23 * 60 + 50, period = DeparturePeriod.LastTrain });
            return data;
        }

        static CommuteScheduleData Plan(Weekday weekday, int absentWeight, params (DeparturePeriod period, int weight)[] periods)
        {
            var plan = new WeekdayPlan { weekday = weekday, absentWeight = absentWeight };
            foreach (var p in periods) plan.periods.Add(new PeriodWeight { period = p.period, weight = p.weight });
            var data = new CommuteScheduleData { characterId = CharacterIds.Heroine };
            data.plans.Add(plan);
            return data;
        }

        [Test]
        public void Timetable_ArrivalMinute_AddsSegments()
        {
            var t = new Timetable(Line());
            DepartureData d = t.FindDeparture("on_1840");
            Assert.AreEqual(18 * 60 + 40, t.ArrivalMinute(d, 0));
            Assert.AreEqual(18 * 60 + 40 + 14, t.ArrivalMinute(d, 4));
        }

        [Test]
        public void Timetable_LastTrain_CanCrossMidnight()
        {
            var t = new Timetable(Line());
            Assert.Greater(t.ArrivalMinute(t.FindDeparture("last_2350"), 4), GameClock.MinutesPerDay);
        }

        [Test]
        public void Timetable_DeparturesIn_SortedByTime()
        {
            var t = new Timetable(Line());
            var onTime = t.DeparturesIn(DeparturePeriod.OnTime);
            Assert.AreEqual(2, onTime.Count);
            Assert.AreEqual("on_1840", onTime[0].id);
        }

        [Test]
        public void Timetable_RejectsMismatchedSegments()
        {
            TimetableData data = Line();
            data.segmentMinutes.RemoveAt(0);
            Assert.Throws<ArgumentException>(() => new Timetable(data));
        }

        [Test]
        public void Schedule_SameSeedAndDay_GiveSameDeparture()
        {
            var t = new Timetable(Line());
            var data = new CommuteScheduleData { characterId = CharacterIds.Heroine };
            foreach (Weekday w in Enum.GetValues(typeof(Weekday)))
            {
                var plan = new WeekdayPlan { weekday = w, absentWeight = 1 };
                plan.periods.Add(new PeriodWeight { period = DeparturePeriod.OnTime, weight = 3 });
                plan.periods.Add(new PeriodWeight { period = DeparturePeriod.Overtime, weight = 1 });
                data.plans.Add(plan);
            }
            var a = new CommuteSchedule(data, t);
            var b = new CommuteSchedule(data, t);
            for (int day = 0; day < 60; day++)
                Assert.AreEqual(a.DepartureOn(99, day)?.id, b.DepartureOn(99, day)?.id, $"第 {day} 天結果不同");
        }

        [Test]
        public void Schedule_AbsentOnly_NeverRides()
        {
            var s = new CommuteSchedule(Plan(Weekday.Monday, 1), new Timetable(Line()));
            for (int week = 0; week < 20; week++) Assert.IsNull(s.DepartureOn(5, week * 7));
        }

        [Test]
        public void Schedule_SinglePeriod_PicksThatPeriod()
        {
            var s = new CommuteSchedule(Plan(Weekday.Monday, 0, (DeparturePeriod.Overtime, 1)), new Timetable(Line()));
            for (int week = 0; week < 20; week++)
                Assert.AreEqual("ot_2215", s.DepartureOn(5, week * 7)?.id);
        }

        [Test]
        public void Schedule_NoPlanForWeekday_NeverRides()
        {
            var s = new CommuteSchedule(Plan(Weekday.Monday, 0, (DeparturePeriod.OnTime, 1)), new Timetable(Line()));
            Assert.IsNull(s.DepartureOn(5, 1), "星期二沒有安排");
        }
    }
}
