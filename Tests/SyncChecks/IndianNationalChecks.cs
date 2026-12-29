using System.Globalization;
using System.Runtime.CompilerServices;
using DaysCounter2.Utils;
using DaysCounter2.Utils.IndianNational;

internal static class IndianNationalChecks
{
    private const CalendarTypes Kind = CalendarTypes.IndianNational;
    private const DisplayCalendarTypes Display = DisplayCalendarTypes.IndianNational;

    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? label = null)
    {
        if (!ok) throw new InvalidOperationException(label);
    }

    internal static void Run()
    {
        Check((int)Kind == 5 && (int)Display == 5);
        Check(CalendarSystems.Names(CultureInfo.InvariantCulture)[5] == "Indian National");
        Check(CalendarSystems.EventAt(4) == CalendarTypes.Hebrew && CalendarSystems.EventAt(5) == Kind);
        Check(new SettingsManager { dateTimeCalendar = 5 }.NewEventCalendar == Kind);
        Check(EventDateFields.FromDate(new MyDateTime(1957, 3, 22), Kind) == (1879, 1, 1));
        Check(EventDateFields.FromDate(new MyDateTime(2026, 12, 24), Kind) == (1948, 10, 3));
        Check(EventDateFields.FromDate(new MyDateTime(-4712, 1, 1), Kind) == (-4791, 9, 3));
        Check(EventDateFields.FromDate(new MyDateTime(9999, 12, 31), Kind) == (9921, 10, 10));
        Check(EventDateFields.ToDate(Kind, 1948, 1, 31, 0, 0, 0, 330) == null);
        Check(EventDateFields.ToDate(Kind, 1946, 1, 31, 0, 0, 0, 330)?.day == 20);
        CheckCycle();
        CheckNames();
        Console.WriteLine("PASS Indian National Calendar, 400-year cycles and localized formats");
    }

    private static void CheckCycle()
    {
        // The IMD's month-start table is independent of the conversion code.
        (int Month, int Day)[] starts = [(3, 22), (4, 21), (5, 22), (6, 22), (7, 23), (8, 23),
            (9, 23), (10, 23), (11, 22), (12, 22), (1, 21), (2, 20)];
        for (int year = 1800; year < 2200; year++)
        {
            int saka = year - 78;
            Check(IndianNationalDateTime.IsLeapYear(saka) == DateTime.IsLeapYear(year));
            for (int i = 0; i < starts.Length; i++)
            {
                var (month, day) = starts[i];
                if (i == 0 && DateTime.IsLeapYear(year)) day--;
                var first = new DateOnly(i >= 10 ? year + 1 : year, month, day);
                // Move back by five whole Gregorian cycles to cross year zero.
                foreach (int cycle in new[] { 0, -5 })
                {
                    int y = saka + cycle * 400;
                    long instant = CalendarDate.DotNetEpoch + (first.DayNumber + cycle * 146097L) * 86400 - 330 * 60;
                    Check(new IndianNationalDateTime(y, i + 1, 1, timeZoneDelta: 330).GetJulianSecond() == instant);
                    var date = IndianNationalDateTime.FromJulianSecond(instant, 330);
                    Check((date.Year, date.Month, date.Day) == (y, i + 1, 1));
                    var previous = IndianNationalDateTime.FromJulianSecond(instant - 1, 330);
                    Check((previous.Year, previous.Month) == (i == 0 ? y - 1 : y, i == 0 ? 12 : i));
                    Check(previous.Day == IndianNationalDateTime.GetDayCountOfMonth(previous.Year, previous.Month));
                    Check((previous.Hour, previous.Minute, previous.Second) == (23, 59, 59));
                }
            }
        }

        // The civil editor skips ten labels in 1582. Saka dates stay consecutive.
        var before = new MyDateTime(1582, 10, 4, 23, 59, 59, -720);
        var after = new MyDateTime(1582, 10, 15, timeZoneDelta: -720);
        Check(EventDateFields.FromDate(before, Kind) == (1504, 7, 22));
        Check(EventDateFields.FromDate(after, Kind) == (1504, 7, 23));
        Check(after.GetJulianSecond() == before.GetJulianSecond() + 1);
    }

    private static void CheckNames()
    {
        var zh = CultureInfo.GetCultureInfo("zh-CN");
        Check(new IndianNationalDateTime(0, 1, 1).ToString("yyyy gg Y", zh) == "0000 塞迦纪元前 1");
        Check(new IndianNationalDateTime(1948, 1, 1).ToString("MMM MMMM月", zh) == "1月 制呾逻月");
        Check(CalendarDateFormatter.For(zh, Display).Format(new DateTime(2026, 3, 22), "D") == "1948年制呾逻月1日 星期日");
    }
}
