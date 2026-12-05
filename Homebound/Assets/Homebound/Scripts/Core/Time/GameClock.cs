using System;

namespace Homebound.Core
{
    public enum Weekday { Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday }

    /// <summary>
    /// 遊戲內時間：第幾天（從 0 開始，第 0 天是星期一）加上當天第幾分鐘。
    /// 時間只能往前走。
    /// </summary>
    public sealed class GameClock
    {
        public const int MinutesPerDay = 24 * 60;

        public int Day { get; private set; }
        public int MinuteOfDay { get; private set; }
        public Weekday Weekday => WeekdayOf(Day);

        public GameClock(int day = 0, int minuteOfDay = 0)
        {
            Set(day, minuteOfDay);
        }

        public static Weekday WeekdayOf(int day)
        {
            return (Weekday)(((day % 7) + 7) % 7);
        }

        public void Set(int day, int minuteOfDay)
        {
            if (day < 0) throw new ArgumentOutOfRangeException(nameof(day), "天數不能是負的");
            if (minuteOfDay < 0 || minuteOfDay >= MinutesPerDay)
                throw new ArgumentOutOfRangeException(nameof(minuteOfDay), "分鐘數必須在 0–1439 之間");
            Day = day;
            MinuteOfDay = minuteOfDay;
        }

        /// <summary>往後推進若干分鐘；跨過午夜會進到下一天。</summary>
        public void Advance(int minutes)
        {
            if (minutes < 0) throw new ArgumentOutOfRangeException(nameof(minutes), "時間不能倒退");
            int total = MinuteOfDay + minutes;
            Day += total / MinutesPerDay;
            MinuteOfDay = total % MinutesPerDay;
        }

        /// <summary>把「當天第幾分鐘」格式化成 HH:mm。超過 24 小時（跨日的末班車）照樣累加。</summary>
        public static string Format(int minuteOfDay)
        {
            return $"{minuteOfDay / 60:00}:{minuteOfDay % 60:00}";
        }

        public override string ToString()
        {
            return $"Day {Day} ({Weekday}) {Format(MinuteOfDay)}";
        }
    }
}
