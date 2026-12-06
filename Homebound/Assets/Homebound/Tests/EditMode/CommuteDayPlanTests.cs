using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using Homebound.Core;
using Homebound.Runtime.Content;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// M5 第二批：一天的通勤計畫（她搭不搭同一班、跨過午夜的末班車、事件時段）、只考慮指定事件的挑選，以及內容清單的班表。
    /// </summary>
    public class CommuteDayPlanTests
    {
        static TimetableData Line()
        {
            var data = new TimetableData();
            for (int i = 0; i < 4; i++) data.stations.Add(new StationData { id = "s" + i, displayName = "站" + i });
            data.segmentMinutes.AddRange(new[] { 3, 4, 5 });
            data.departures.Add(new DepartureData { id = "a", departureMinute = 18 * 60 + 40, period = DeparturePeriod.OnTime });
            data.departures.Add(new DepartureData { id = "b", departureMinute = 19 * 60, period = DeparturePeriod.OnTime });
            data.departures.Add(new DepartureData { id = "last", departureMinute = 23 * 60 + 50, period = DeparturePeriod.LastTrain });
            return data;
        }

        static CommuteSchedule AlwaysOnTime(Timetable timetable)
        {
            var data = new CommuteScheduleData { characterId = CharacterIds.Heroine };
            foreach (Weekday d in Enum.GetValues(typeof(Weekday)))
            {
                var plan = new WeekdayPlan { weekday = d, absentWeight = 0 };
                plan.periods.Add(new PeriodWeight { period = DeparturePeriod.OnTime, weight = 1 });
                data.plans.Add(plan);
            }
            return new CommuteSchedule(data, timetable);
        }

        [Test]
        public void HeroineRides_OnlyWhenWeTakeHerTrain()
        {
            var timetable = new Timetable(Line());
            CommuteSchedule schedule = AlwaysOnTime(timetable);
            string hers = new CommuteDayPlan(timetable, schedule, 7, 0, "a").HeroineDeparture.id;
            string other = hers == "a" ? "b" : "a";
            Assert.IsTrue(new CommuteDayPlan(timetable, schedule, 7, 0, hers).HeroineRides, "搭她那一班，就會遇到她");
            Assert.IsFalse(new CommuteDayPlan(timetable, schedule, 7, 0, other).HeroineRides, "別班遇不到她");
            Assert.IsFalse(new CommuteDayPlan(timetable, null, 7, 0, "a").HeroineRides, "沒有她的行程時，她不在");
        }

        [Test]
        public void LastTrain_ArrivesAfterMidnight_ButTheDayStaysTheDepartureDay()
        {
            var plan = new CommuteDayPlan(new Timetable(Line()), null, 1, 3, "last");
            Assert.AreEqual(3, plan.Day);
            Assert.AreEqual(DeparturePeriod.LastTrain, plan.Period, "時段照出發的班次，不看到站的時刻");
            int arrival = plan.ArrivalMinute(plan.HomeStation);
            Assert.AreEqual(23 * 60 + 50 + 12, arrival);
            Assert.Greater(arrival, GameClock.MinutesPerDay, "過了午夜");
            Assert.AreEqual((4, 2), plan.ToClock(arrival), "時鐘是隔天 00:02");
            Assert.AreEqual((3, 23 * 60 + 50), plan.ToClock(plan.ArrivalMinute(0)));
        }

        [Test]
        public void SegmentSlots_AreUniquePerDayTrainAndSegment()
        {
            var timetable = new Timetable(Line());
            var plan = new CommuteDayPlan(timetable, null, 1, 2, "a");
            var slots = new HashSet<string>();
            for (int s = 0; s < plan.StationCount - 1; s++) Assert.IsTrue(slots.Add(plan.SegmentSlotId(s)));
            Assert.IsTrue(slots.Add(plan.PlatformSlotId), "月台的時段和每一段都不同");
            Assert.AreNotEqual(plan.PlatformSlotId, new CommuteDayPlan(timetable, null, 1, 3, "a").PlatformSlotId, "月台：換一天不同");
            Assert.AreNotEqual(plan.PlatformSlotId, new CommuteDayPlan(timetable, null, 1, 2, "b").PlatformSlotId, "月台：換一班不同");
            Assert.AreNotEqual(plan.SegmentSlotId(0), new CommuteDayPlan(timetable, null, 1, 3, "a").SegmentSlotId(0), "換一天不同");
            Assert.AreNotEqual(plan.SegmentSlotId(0), new CommuteDayPlan(timetable, null, 1, 2, "b").SegmentSlotId(0), "換一班不同");
            Assert.Throws<ArgumentOutOfRangeException>(() => plan.SegmentSlotId(plan.StationCount - 1));
            Assert.Throws<ArgumentException>(() => new CommuteDayPlan(timetable, null, 1, 2, "no-such-train"));
        }

        [Test]
        public void FilteredSelect_SkipsOtherEvents_WithoutChangingTheRolls()
        {
            var relationships = new RelationshipService(new Signals());
            var first = new EventDefinition { id = "first", priority = 10, chance = 1.0, requiresCharacterPresent = false };
            var second = new EventDefinition { id = "second", priority = 0, chance = 1.0, requiresCharacterPresent = false };
            var director = new EventDirector(new[] { first, second }, relationships);
            var context = new EventContext { Seed = 1, Day = 0, SlotId = "x", CharacterPresent = true };
            Assert.AreEqual("first", director.Select(context).id, "沒篩選時挑優先的");
            Assert.AreEqual("second", director.Select(context, e => e.id == "second").id, "只看 second 時挑 second");
            Assert.IsNull(director.Select(context, e => false));
        }

        [Test]
        public void ContentTimetable_IsValid_WithAllThreePeriods_AndALastTrainAfterMidnight()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>("Assets/Homebound/Content/ContentLibrary.asset");
            Assert.IsNotNull(library.timetable, "內容清單要有路線與班表");
            Assert.IsNotNull(library.heroineSchedule, "內容清單要有她的通勤習慣");
            TimetableData data = library.timetable.ToData();
            CollectionAssert.IsEmpty(Timetable.Validate(data));
            var timetable = new Timetable(data);
            foreach (DeparturePeriod period in Enum.GetValues(typeof(DeparturePeriod)))
                Assert.IsNotEmpty(timetable.DeparturesIn(period), $"{period} 至少要有一班");
            DepartureData last = timetable.DeparturesIn(DeparturePeriod.LastTrain)[0];
            Assert.Greater(timetable.ArrivalMinute(last, timetable.StationCount - 1), GameClock.MinutesPerDay,
                "末班車到住家站時已經過了午夜（用來確認跨日的處理）");
            var schedule = new CommuteSchedule(library.heroineSchedule.ToData(), timetable);
            int rides = 0;
            for (int day = 0; day < 28; day++)
                if (schedule.DepartureOn(20261205, day) != null) rides++;
            Assert.Greater(rides, 10, "四週裡她大部分的平日都會搭這條線");
            Assert.IsNull(schedule.DepartureOn(20261205, 5), "星期六她不搭");
            Assert.IsNull(schedule.DepartureOn(20261205, 6), "星期日她不搭");
        }
    }
}
