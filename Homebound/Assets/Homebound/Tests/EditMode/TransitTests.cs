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

        // ---- 慣用班次（M5 第四批）----

        /// <summary>每個星期幾都一樣的計畫：不搭 1、準時 4、加班 3、末班 2；withUsual 時準時慣用 on_1840。</summary>
        static CommuteScheduleData Weekly(int usualPercent, bool withUsual)
        {
            var data = new CommuteScheduleData { characterId = CharacterIds.Heroine, usualPercent = usualPercent };
            foreach (Weekday w in Enum.GetValues(typeof(Weekday)))
            {
                var plan = new WeekdayPlan { weekday = w, absentWeight = 1 };
                plan.periods.Add(new PeriodWeight { period = DeparturePeriod.OnTime, weight = 4, usualDepartureId = withUsual ? "on_1840" : "" });
                plan.periods.Add(new PeriodWeight { period = DeparturePeriod.Overtime, weight = 3, usualDepartureId = withUsual ? "ot_2215" : "" });
                plan.periods.Add(new PeriodWeight { period = DeparturePeriod.LastTrain, weight = 2 });
                data.plans.Add(plan);
            }
            return data;
        }

        [Test]
        public void Schedule_UsualDeparture_DoesNotChangeWhetherOrWhenSheRides()
        {
            var t = new Timetable(Line());
            var before = new CommuteSchedule(Weekly(0, false), t);
            var after = new CommuteSchedule(Weekly(85, true), t);
            for (int seed = 1; seed <= 20; seed++)
                for (int day = 0; day < 200; day++)
                {
                    DepartureData a = before.DepartureOn(seed, day);
                    DepartureData b = after.DepartureOn(seed, day);
                    Assert.AreEqual(a == null, b == null, $"種子 {seed} 第 {day} 天：搭不搭不能變");
                    if (a != null) Assert.AreEqual(a.period, b.period, $"種子 {seed} 第 {day} 天：時段不能變");
                }
        }

        [Test]
        public void Schedule_UsualDeparture_IsTakenMostOfTheTime()
        {
            var s = new CommuteSchedule(Weekly(85, true), new Timetable(Line()));
            int onTime = 0, usual = 0;
            for (int day = 0; day < 6000; day++)
            {
                DepartureData d = s.DepartureOn(11, day);
                if (d == null || d.period != DeparturePeriod.OnTime) continue;
                onTime++;
                if (d.id == "on_1840") usual++;
            }
            Assert.Greater(onTime, 1500);
            Assert.AreEqual(0.85, usual / (double)onTime, 0.03, "準時下班時，約 85% 搭慣用的那一班");
            Assert.Less(usual, onTime, "偶爾搭別班");
        }

        [Test]
        public void Schedule_NoUsualDeparture_PicksExactlyAsBefore()
        {
            var t = new Timetable(Line());
            var before = new CommuteSchedule(Weekly(0, false), t);
            var noIds = new CommuteSchedule(Weekly(85, false), t);
            var zeroPercent = new CommuteSchedule(Weekly(0, true), t);
            for (int day = 0; day < 300; day++)
            {
                string expected = before.DepartureOn(3, day)?.id;
                Assert.AreEqual(expected, noIds.DepartureOn(3, day)?.id, $"第 {day} 天：沒有設慣用班次時照原本平均抽");
                Assert.AreEqual(expected, zeroPercent.DepartureOn(3, day)?.id, $"第 {day} 天：比例是 0 時照原本平均抽");
            }
        }

        [Test]
        public void Schedule_RejectsBadUsualDeparture()
        {
            var t = new Timetable(Line());
            CommuteScheduleData wrongPeriod = Weekly(85, true);
            wrongPeriod.plans[0].periods[0].usualDepartureId = "ot_2215"; // 準時的慣用班次填了加班的車
            Assert.Throws<ArgumentException>(() => new CommuteSchedule(wrongPeriod, t));
            CommuteScheduleData unknown = Weekly(85, true);
            unknown.plans[0].periods[0].usualDepartureId = "no_such_train";
            Assert.Throws<ArgumentException>(() => new CommuteSchedule(unknown, t));
            Assert.Throws<ArgumentException>(() => new CommuteSchedule(Weekly(101, true), t));
            Assert.Throws<ArgumentException>(() => new CommuteSchedule(Weekly(-1, true), t));
        }

        [Test]
        public void Schedule_NoPlanForWeekday_NeverRides()
        {
            var s = new CommuteSchedule(Plan(Weekday.Monday, 0, (DeparturePeriod.OnTime, 1)), new Timetable(Line()));
            Assert.IsNull(s.DepartureOn(5, 1), "星期二沒有安排");
        }
    }
}
