using System.Globalization;
using System.Runtime.CompilerServices;
using DaysCounter2.Utils;
using DaysCounter2.Utils.Ethiopian;

internal static class EthiopianChecks
{
    private const CalendarTypes Kind = CalendarTypes.Ethiopian;
    private const DisplayCalendarTypes Display = DisplayCalendarTypes.Ethiopian;

    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? label = null)
    {
        if (!ok) throw new InvalidOperationException(label);
    }

    internal static void Run()
    {
        Check((int)Kind == 6 && (int)Display == 6);
        Check(CalendarSystems.EventAt(5) == CalendarTypes.IndianNational && CalendarSystems.EventAt(6) == Kind);
        Check(new SettingsManager { dateTimeCalendar = 6 }.NewEventCalendar == Kind);
        Check(CalendarSystems.Names(CultureInfo.InvariantCulture)[6] == "Ethiopian");
        Check(EventDateFields.FromDate(new MyDateTime(-4712, 1, 1), Kind) == (-4720, 5, 5));
        Check(EventDateFields.FromDate(new MyDateTime(9999, 12, 31), Kind) == (9992, 2, 21));
        Check(EventDateFields.FromDate(new MyDateTime(8, 8, 29), Kind) == (1, 1, 1));
        Check(EventDateFields.FromDate(new MyDateTime(2026, 9, 11), Kind) == (2019, 1, 1));
        Check(EventDateFields.FromDate(new MyDateTime(2027, 9, 11), Kind) == (2019, 13, 6));
        Check(EventDateFields.FromDate(new MyDateTime(2027, 9, 12), Kind) == (2020, 1, 1));
        // Gregorian 2100 skips its leap day. The Ethiopian cycle continues unchanged.
        Check(EventDateFields.FromDate(new MyDateTime(2103, 9, 13), Kind) == (2096, 1, 1));
        Check(EventDateFields.ToDate(Kind, 2018, 13, 6, 0, 0, 0, 180) == null);
        Check(EventDateFields.ToDate(Kind, 2019, 13, 7, 0, 0, 0, 180) == null);
        Check(EventDateFields.ToDate(Kind, 2019, 14, 1, 0, 0, 0, 180) == null);
        CheckAllYearEnds();
        CheckFormats();
        Console.WriteLine("PASS Ethiopian calendar, 13th months, year zero, century boundaries and localized leap day");
    }

    private static void CheckAllYearEnds()
    {
        // Use a known modern New Year and the Julian four-year rule as an independent anchor.
        long next = new MyDateTime(2027, 9, 12, timeZoneDelta: 180).GetJulianSecond();
        for (int year = 2019; year >= -4720; year--)
            next -= (year % 4 is 3 or -1 ? 366L : 365L) * 86400;
        for (int year = -4720; year < 9992; year++)
        {
            bool leap = year % 4 is 3 or -1;
            int length = leap ? 6 : 5;
            next += (360L + length) * 86400;
            Check(EventDateFields.MonthRange(Kind, year).Maximum == 13);
            Check(EventDateFields.DayRange(Kind, year, 13) == (1, length));
            var last = EthiopianDateTime.FromJulianSecond(next - 1, 180);
            Check((last.Year, last.Month, last.Day) == (year, 13, length));
            Check((last.Hour, last.Minute, last.Second) == (23, 59, 59));
            Check(new EthiopianDateTime(year, 13, length, 23, 59, 59, 180).GetJulianSecond() == next - 1);
            var first = EthiopianDateTime.FromJulianSecond(next, 180);
            Check((first.Year, first.Month, first.Day) == (year + 1, 1, 1));
            Check(new EthiopianDateTime(year + 1, 1, 1, timeZoneDelta: 180).GetJulianSecond() == next);
        }
    }

    private static void CheckFormats()
    {
        var zh = CultureInfo.GetCultureInfo("zh-CN");
        var leapDay = new EthiopianDateTime(2019, 13, 6, 14, 5, 3, 180);
        Check(leapDay.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture) == "2019-13-06 14:05:03 +03:00");
        Check(leapDay.ToString("d MMMM yyyy", CultureInfo.InvariantCulture) == "6 Pagumen 2019");
        Check(leapDay.ToString("MMM MMMM月", zh) == "13月 帕古梅月");
        Check(new EthiopianDateTime(0, 1, 1).ToString("yyyy gg Y", zh) == "0000 恩典纪元前 1");
        var sample = new DateTime(2027, 9, 11, 14, 5, 3);
        Check(CalendarDateFormatter.For(zh, Display).Format(sample, "F") == "2019年帕古梅月6日 星期六 14:05:03");
        var guide = new DateTimeFormatGuide(zh, Display, sample);
        Check(guide.Sections[^1].Rows.Any(row => row.Example == "6 帕古梅月 2019"));
    }
}
