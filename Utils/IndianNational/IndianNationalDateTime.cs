using System;

namespace DaysCounter2.Utils.IndianNational;

// Indian National Calendar (Saka). Apply the modern rules proleptically, even
// when the civil date in MyDateTime uses Julian rules before October 1582.
// https://packolkata.imd.gov.in/panchang/en/explanation
internal readonly struct IndianNationalDateTime : IFormattable
{
    private const int YearOffset = 78;
    private const int SecondsPerDay = 86400;
    private const long CycleSeconds = 146097L * SecondsPerDay;

    // Chaitra 1 is exactly 80 days after January 1 in both common and leap
    // years. The extra day belongs to Chaitra, keeping Vaisakha 1 on April 21.
    private const long CycleStart = CalendarDate.DotNetEpoch + 80L * SecondsPerDay;

    internal CalendarDate Fields { get; }
    public int Year => Fields.Year;
    public int Month => Fields.Month;
    public int Day => Fields.Day;
    public int Hour => Fields.SecondOfDay / 3600;
    public int Minute => Fields.SecondOfDay / 60 % 60;
    public int Second => Fields.SecondOfDay % 60;
    public int TimeZoneDelta => Fields.Offset;

    // Fold into Gregorian years 1..400 before using .NET's Gregorian rules.
    public static bool IsLeapYear(int year) =>
        DateTime.IsLeapYear((int)CalendarDate.SplitCycle((long)year + YearOffset - 1, 400).Remainder + 1);

    public static int GetDayCountOfMonth(int year, int month) => month switch
    {
        1 => IsLeapYear(year) ? 31 : 30,
        >= 2 and <= 6 => 31,
        >= 7 and <= 12 => 30,
        _ => throw new ArgumentOutOfRangeException(nameof(month))
    };

    public IndianNationalDateTime(int year, int month, int day, int hour = 0, int minute = 0, int second = 0,
        int? timeZoneDelta = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(day, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(day, GetDayCountOfMonth(year, month));
        var (cycles, yearIndex) = CalendarDate.SplitCycle((long)year + YearOffset - 1, 400);
        int days = new DateOnly((int)yearIndex + 1, 1, 1).DayNumber + day - 1;
        for (int m = 1; m < month; m++) days += GetDayCountOfMonth(year, m);
        long midnight = CycleStart + cycles * CycleSeconds + (long)days * SecondsPerDay;
        Fields = CalendarDate.AtTime(year, month, day, midnight, hour, minute, second, timeZoneDelta);
    }

    private IndianNationalDateTime(CalendarDate fields) => Fields = fields;

    public static IndianNationalDateTime FromJulianSecond(long second, int offset = 0)
    {
        var (cycles, withinCycle) = CalendarDate.SplitCycle(checked(second + offset * 60L - CycleStart), CycleSeconds);
        var proxy = DateOnly.FromDayNumber((int)(withinCycle / SecondsPerDay));
        int year = checked((int)(cycles * 400 + proxy.Year - YearOffset));
        int month = 1, day = proxy.DayOfYear;
        int length;
        while (day > (length = GetDayCountOfMonth(year, month)))
        {
            day -= length;
            month++;
        }
        return new(new CalendarDate(year, month, day, second, offset));
    }

    public long GetJulianSecond() => Fields.JulianSecond;
    public override string ToString() => ToString(null, null);
    public string ToString(string? format) => ToString(format, null);
    public string ToString(IFormatProvider? provider) => ToString(null, provider);
    public string ToString(string? format, IFormatProvider? provider) =>
        CalendarDateFormatter.For(provider, DisplayCalendarTypes.IndianNational).Format(Fields, format);
}
