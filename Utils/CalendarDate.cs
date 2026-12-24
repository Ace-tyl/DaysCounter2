using System;
using DaysCounter2.Utils.ChineseLunisolar;
using DaysCounter2.Utils.Hebrew;
using DaysCounter2.Utils.Persian;
using DaysCounter2.Utils.UmmAlQura;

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

    internal static CalendarDate FromInstant(DisplayCalendarTypes kind, long second, int offset)
    {
        double jd = (second + 0.5) / 86400;
        switch (kind)
        {
            case DisplayCalendarTypes.ChineseLunisolar:
                var lunar = LunisolarDateTime.FromJulianDay(jd, offset);
                return new(lunar.year, lunar.month, lunar.day, second, offset);
            case DisplayCalendarTypes.UmmAlQura:
                var islamic = UmmAlQuraDateTime.FromJulianSecond(second, offset);
                return new(islamic.Year, islamic.Month, islamic.Day, second, offset);
            case DisplayCalendarTypes.Persian:
                var persian = PersianDateTime.FromJulianDay(jd, offset);
                return new(persian.year, persian.month, persian.day, second, offset);
            case DisplayCalendarTypes.Hebrew:
                var hebrew = HebrewDateTime.FromJulianDay(jd, offset);
                return new(hebrew.year, hebrew.month, hebrew.day, second, offset);
            default:
                var civil = MyDateTime.FromJulianDay(jd, offset);
                return new(civil.year, civil.month, civil.day, second, offset);
        }
    }
}
