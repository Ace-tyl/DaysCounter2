using System;

namespace DaysCounter2.Utils.UmmAlQura
{
    /// <summary>
    /// An inferred Umm al-Qura civil date and a clock time in a fixed UTC offset.
    /// Year 0 represents the year before 1 AH. Civil dates change at midnight.
    /// </summary>
    internal sealed class UmmAlQuraDateTime : IFormattable
    {
        private const int SecondsPerDay = 86_400;
        private const int SecondsBeforeJulianNoon = SecondsPerDay / 2;

        private readonly long monthStart;

        public int Year { get; }
        public int Month { get; }
        public int Day { get; }
        public int Hour { get; }
        public int Minute { get; }
        public int Second { get; }
        public int TimeZoneDelta { get; }

        public override string ToString() => ToString(null, null);
        public string ToString(string? format) => ToString(format, null);
        public string ToString(IFormatProvider? provider) => ToString(null, provider);
        public string ToString(string? format, IFormatProvider? provider) =>
            CalendarDateFormatter.For(provider, DisplayCalendarTypes.UmmAlQura)
                .Format(new CalendarDate(Year, Month, Day, GetJulianSecond(), TimeZoneDelta), format);

        public UmmAlQuraDateTime(int year, int month, int day, int hour = 0, int minute = 0, int second = 0,
            int? timeZoneDelta = null)
        {
            long lunation = UmmAlQuraCalendar.ToLunation(year, month);
            monthStart = UmmAlQuraCalendar.GetMonthStart(lunation);
            int monthLength = MonthLength(lunation, monthStart);
            ArgumentOutOfRangeException.ThrowIfLessThan(day, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(day, monthLength);
            ArgumentOutOfRangeException.ThrowIfNegative(hour);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(hour, 23);
            ArgumentOutOfRangeException.ThrowIfNegative(minute);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(minute, 59);
            ArgumentOutOfRangeException.ThrowIfNegative(second);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(second, 59);

            Year = year;
            Month = month;
            Day = day;
            Hour = hour;
            Minute = minute;
            Second = second;
            TimeZoneDelta = timeZoneDelta ?? (int)TimeZoneInfo.Local.BaseUtcOffset.TotalMinutes;
        }

        public static long GetMonthStartJulianDayNumber(int year, int month)
        {
            return UmmAlQuraCalendar.GetMonthStart(UmmAlQuraCalendar.ToLunation(year, month));
        }

        public static int GetDayCountOfMonth(int year, int month)
        {
            long lunation = UmmAlQuraCalendar.ToLunation(year, month);
            return MonthLength(lunation, UmmAlQuraCalendar.GetMonthStart(lunation));
        }

        public static int GetDayCountOfYear(int year)
        {
            long firstMonth = UmmAlQuraCalendar.ToLunation(year, 1);
            return (int)(UmmAlQuraCalendar.GetMonthStart(firstMonth + 12) - UmmAlQuraCalendar.GetMonthStart(firstMonth));
        }

        public long GetJulianSecond()
        {
            long civilDay = monthStart + Day - 1;
            return civilDay * SecondsPerDay - SecondsBeforeJulianNoon
                + Hour * 3600L + (Minute - (long)TimeZoneDelta) * 60 + Second;
        }

        public double GetJulianDay()
        {
            // Preserve the project's convention of using the midpoint of the second.
            return (GetJulianSecond() + 0.5) / SecondsPerDay;
        }

        public static UmmAlQuraDateTime FromJulianSecond(long julianSecond, int timeZoneDelta = 0)
        {
            long localSecond = checked(julianSecond + SecondsBeforeJulianNoon + timeZoneDelta * 60L);
            long civilDay = Math.DivRem(localSecond, SecondsPerDay, out long secondOfDay);
            if (secondOfDay < 0)
            {
                civilDay--;
                secondOfDay += SecondsPerDay;
            }

            long lunation = UmmAlQuraCalendar.FindLunation(civilDay);
            var (year, month) = UmmAlQuraCalendar.GetYearAndMonth(lunation);
            int day = (int)(civilDay - UmmAlQuraCalendar.GetMonthStart(lunation)) + 1;
            int second = (int)secondOfDay;
            return new UmmAlQuraDateTime(year, month, day, second / 3600, second / 60 % 60, second % 60, timeZoneDelta);
        }

        /// <summary>Use FromJulianSecond when a very large Julian day cannot distinguish adjacent seconds.</summary>
        public static UmmAlQuraDateTime FromJulianDay(double julianDay, int timeZoneDelta = 0)
        {
            if (!double.IsFinite(julianDay))
            {
                throw new ArgumentOutOfRangeException(nameof(julianDay));
            }

            return FromJulianSecond(checked((long)Math.Floor(julianDay * SecondsPerDay)), timeZoneDelta);
        }

        private static int MonthLength(long lunation, long start)
        {
            return (int)(UmmAlQuraCalendar.GetMonthStart(lunation + 1) - start);
        }
    }
}
