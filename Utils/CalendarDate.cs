using System;

namespace DaysCounter2.Utils;

// Keep calendar fields separate from the instant. A Julian leap day, for example,
// need not exist as a System.DateTime with the same year, month and day.
internal readonly record struct CalendarDate(int Year, int Month, int Day, long JulianSecond, int Offset)
{
    // Midnight on the first day of the proleptic Gregorian calendar.
    internal const long DotNetEpoch = 1721426L * 86400 - 43200;
    internal long LocalSecond => JulianSecond + Offset * 60L;
    internal int SecondOfDay => (int)(((LocalSecond + 43200) % 86400 + 86400) % 86400);
    private long DayNumber => (LocalSecond + 43200 - SecondOfDay) / 86400;
    internal DayOfWeek Weekday => (DayOfWeek)(((DayNumber + 1) % 7 + 7) % 7);

    internal static CalendarDate FromInstant(DisplayCalendarTypes kind, long second, int offset) =>
        CalendarSystems.For(kind).FromInstant(second, offset);

    // Use Euclidean division for years before the epoch, including the last
    // second of the preceding cycle. C# division by itself rounds toward zero.
    internal static (long Cycles, long Remainder) SplitCycle(long value, long period)
    {
        long cycles = Math.DivRem(value, period, out long remainder);
        return remainder < 0 ? (cycles - 1, remainder + period) : (cycles, remainder);
    }

    // midnight is the Julian second for the calendar day at 00:00 UTC.
    internal static CalendarDate AtTime(int year, int month, int day, long midnight,
        int hour, int minute, int second, int? timeZoneDelta)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(hour);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(hour, 23);
        ArgumentOutOfRangeException.ThrowIfNegative(minute);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minute, 59);
        ArgumentOutOfRangeException.ThrowIfNegative(second);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(second, 59);
        int offset = timeZoneDelta ?? (int)TimeZoneInfo.Local.BaseUtcOffset.TotalMinutes;
        long instant = midnight + hour * 3600 + (minute - (long)offset) * 60 + second;
        return new(year, month, day, instant, offset);
    }
}
