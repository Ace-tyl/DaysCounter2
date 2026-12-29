using System;

namespace DaysCounter2.Utils.Ethiopian;

// Amete Mihret (Era of Grace), extended with astronomical year numbering.
// Meskerem 1 of year 1 is August 29, AD 8 (Julian), JDN 1724221.
internal readonly struct EthiopianDateTime : IFormattable
{
    private const int SecondsPerDay = 86400;
    private const long CycleSeconds = 1461L * SecondsPerDay;

    // Start cycles at year 0 so the extra day always ends the fourth year.
    private const long CycleStart = (1724221L - 365) * SecondsPerDay - 43200;

    internal CalendarDate Fields { get; }
    public int Year => Fields.Year;
    public int Month => Fields.Month;
    public int Day => Fields.Day;
    public int Hour => Fields.SecondOfDay / 3600;
    public int Minute => Fields.SecondOfDay / 60 % 60;
    public int Second => Fields.SecondOfDay % 60;
    public int TimeZoneDelta => Fields.Offset;

    public static bool IsLeapYear(int year) => (year & 3) == 3;

    public static int GetDayCountOfMonth(int year, int month) => month switch
    {
        >= 1 and <= 12 => 30,
        13 => IsLeapYear(year) ? 6 : 5,
        _ => throw new ArgumentOutOfRangeException(nameof(month))
    };

    public EthiopianDateTime(int year, int month, int day, int hour = 0, int minute = 0, int second = 0,
        int? timeZoneDelta = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(day, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(day, GetDayCountOfMonth(year, month));
        var (cycles, yearIndex) = CalendarDate.SplitCycle(year, 4);
        long days = yearIndex * 365 + (month - 1) * 30 + day - 1;
        long midnight = CycleStart + cycles * CycleSeconds + days * SecondsPerDay;
        Fields = CalendarDate.AtTime(year, month, day, midnight, hour, minute, second, timeZoneDelta);
    }

    private EthiopianDateTime(CalendarDate fields) => Fields = fields;

    public static EthiopianDateTime FromJulianSecond(long second, int offset = 0)
    {
        var (cycles, withinCycle) = CalendarDate.SplitCycle(checked(second + offset * 60L - CycleStart), CycleSeconds);
        int days = (int)(withinCycle / SecondsPerDay);
        // Day 1460 is Pagumen 6, not the first day of the next cycle.
        int yearIndex = Math.Min(days / 365, 3);
        int year = checked((int)(cycles * 4 + yearIndex));
        int dayOfYear = days - yearIndex * 365;
        return new(new CalendarDate(year, dayOfYear / 30 + 1, dayOfYear % 30 + 1, second, offset));
    }

    public long GetJulianSecond() => Fields.JulianSecond;
    public override string ToString() => ToString(null, null);
    public string ToString(string? format) => ToString(format, null);
    public string ToString(IFormatProvider? provider) => ToString(null, provider);
    public string ToString(string? format, IFormatProvider? provider) =>
        CalendarDateFormatter.For(provider, DisplayCalendarTypes.Ethiopian).Format(Fields, format);
}
