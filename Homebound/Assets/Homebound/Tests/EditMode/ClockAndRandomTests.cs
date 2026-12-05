using System;
using System.Linq;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>遊戲內時間與可重現的亂數。</summary>
    public class ClockAndRandomTests
    {
        [Test]
        public void Clock_AdvanceAcrossMidnight_MovesToNextDay()
        {
            var clock = new GameClock(0, 23 * 60 + 50);
            clock.Advance(20);
            Assert.AreEqual(1, clock.Day);
            Assert.AreEqual(10, clock.MinuteOfDay);
        }

        [Test]
        public void Clock_Day0IsMonday_Day7IsMondayAgain()
        {
            Assert.AreEqual(Weekday.Monday, GameClock.WeekdayOf(0));
            Assert.AreEqual(Weekday.Sunday, GameClock.WeekdayOf(6));
            Assert.AreEqual(Weekday.Monday, GameClock.WeekdayOf(7));
        }

        [Test]
        public void Clock_CannotGoBackwardsOrOutOfRange()
        {
            var clock = new GameClock();
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Set(0, GameClock.MinutesPerDay));
        }

        [Test]
        public void Clock_FormatPadsDigits()
        {
            Assert.AreEqual("07:05", GameClock.Format(7 * 60 + 5));
            Assert.AreEqual("23:50", GameClock.Format(23 * 60 + 50));
        }

        [Test]
        public void Random_SameSeedDayPurpose_SameSequence()
        {
            var a = DeterministicRandom.For(1, 2, "x");
            var b = DeterministicRandom.For(1, 2, "x");
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.NextUInt64(), b.NextUInt64());
        }

        [Test]
        public void Random_DifferentPurpose_DifferentSequence()
        {
            var a = DeterministicRandom.For(1, 2, "x");
            var b = DeterministicRandom.For(1, 2, "y");
            Assert.IsFalse(Enumerable.Range(0, 10).All(_ => a.NextUInt64() == b.NextUInt64()));
        }

        [Test]
        public void Random_NextIntStaysInRange_AndChanceExtremesHold()
        {
            var r = DeterministicRandom.For(3, 4, "range");
            for (int i = 0; i < 1000; i++) Assert.That(r.NextInt(-3, 4), Is.InRange(-3, 3));
            Assert.IsFalse(r.Chance(0));
            Assert.IsTrue(r.Chance(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => r.NextInt(5, 5));
        }
    }
}
