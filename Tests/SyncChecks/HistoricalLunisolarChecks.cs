using DaysCounter2.Utils;
using DaysCounter2.Utils.ChineseLunisolar;

internal static class HistoricalLunisolarChecks
{
    private const CalendarTypes Calendar = CalendarTypes.ChineseLunisolar;

    internal static void Run()
    {
        // Astronomical years, Julian dates before the Gregorian reform.
        CheckDate(-714, 1, 27, -715, 12, 30);
        CheckDate(-714, 1, 28, -714, 1, 1);
        CheckDate(-714, 2, 26, -714, 2, 1);
        CheckDate(-696, 12, 29, -695, 1, 1);
        CheckDate(-695, 12, 18, -695, 112, 1);
        CheckDate(-221, 10, 31, -221, 10, 1);
        CheckDate(-103, 6, 20, -103, 5, 1);
        CheckDate(9, 1, 15, 9, 1, 1);
        CheckDate(19, 1, 25, 19, 101, 1);
        CheckDate(237, 2, 11, 236, 12, 28);
        CheckDate(237, 2, 12, 237, 1, 1);
        CheckDate(678, 11, 19, 678, 10, 30);
        CheckDate(678, 11, 20, 678, 110, 1);
        CheckDate(678, 12, 18, 678, 110, 29);
        CheckDate(678, 12, 19, 678, 11, 1);
        CheckDate(678, 12, 31, 678, 11, 13);
        CheckDate(679, 1, 18, 678, 12, 1);
        CheckDate(1582, 10, 4, 1582, 9, 18);
        CheckDate(1582, 10, 15, 1582, 9, 19);
        CheckDate(1914, 11, 17, 1914, 10, 1);
        CheckDate(1916, 2, 3, 1916, 1, 1);
        CheckDate(1920, 11, 10, 1920, 10, 1);
        CheckDate(1929, 2, 9, 1928, 12, 30);
        CheckDate(1929, 2, 10, 1929, 1, 1);
        CheckDate(2026, 2, 17, 2026, 1, 1);

        if (EventDateFields.DayRange(Calendar, 236, 12) != (1, 28) ||
            new LunisolarDateTime(236, 12, 29).IsValidData() ||
            new LunisolarDateTime(-695, 101, 1).IsValidData())
            throw new InvalidOperationException("Invalid historical date accepted.");

        // A month-end event shortens in Wei's 28-day month, then returns to day 30.
        var monthly = new Event { calendar = Calendar, loopType = LoopTypes.Months,
            dateTime = new MyDateTime(237, 1, 14, timeZoneDelta: 480) };
        CheckOccurrence(monthly, 237, 2, 11);
        CheckOccurrence(monthly, 237, 3, 13);
        var yearly = new Event { calendar = Calendar, loopType = LoopTypes.Years,
            dateTime = new MyDateTime(1928, 1, 23, timeZoneDelta: 480) };
        CheckOccurrence(yearly, 1929, 2, 10);
        CheckContinuity();
        Console.WriteLine("PASS historical Chinese calendar, 32,690 months and 965,356 days");
    }

    private static void CheckOccurrence(Event item, int year, int month, int day)
    {
        var expected = new MyDateTime(year, month, day, timeZoneDelta: 480);
        var now = MyDateTime.FromJulianDay(expected.GetJulianDay() - 1, 480);
        if (item.GetDestinationJulian(now, now.GetJulianSecond()) != expected.GetJulianSecond())
            throw new InvalidOperationException($"Missing occurrence on {year}/{month}/{day}");
    }

    private static void CheckDate(int y, int m, int d, int year, int month, int day)
    {
        foreach (int offset in new[] { -720, 345, 480, 840 })
        foreach (var (h, min, sec) in new[] { (0, 0, 0), (23, 59, 59) })
        {
            var local = new MyDateTime(y, m, d, h, min, sec, offset);
            var fields = EventDateFields.FromDate(local, Calendar);
            var saved = EventDateFields.ToDate(Calendar, fields.Year, fields.Month, fields.Day, h, min, sec, offset);
            if (fields != (year, month > 100 ? 0 : month, day) ||
                saved?.GetJulianSecond() != local.GetJulianSecond() ||
                (month > 100 && LunisolarDateTime.GetLeapMonth(year) != month - 100))
                throw new InvalidOperationException($"Editor mismatch on {y}/{m}/{d} at offset {offset}");
        }
    }

    private static void CheckContinuity()
    {
        int jd = 1460297, count = 0;
        for (int year = -714; year <= 1928; year++)
        {
            int leap = LunisolarDateTime.GetLeapMonth(year);
            if (leap is < 0 or > 12) throw new InvalidOperationException($"Invalid leap month in {year}");
            int month = 1;
            for (int i = 0; i < (leap == 0 ? 12 : 13); i++)
            {
                int days = LunisolarDateTime.GetDayCountOfMonth(year, month);
                if (days is not (29 or 30) && (year, month, days) != (236, 12, 28))
                    throw new InvalidOperationException($"Unexpected length of {year}/{month}");
                for (int day = 1; day <= days; day++, jd++)
                {
                    var date = LunisolarDateTime.FromJulianDay(jd, 0);
                    if ((date.year, date.month, date.day) != (year, month, day) ||
                        (int)Math.Floor(date.GetJulianDay() + 0.5) != jd)
                        throw new InvalidOperationException($"Discontinuity at JDN {jd}");
                }
                count++;
                var next = LunisolarDateTime.NextMonth(year, month);
                var expected = month == leap ? (year, month + 100)
                    : month % 100 == 12 ? (year + 1, 1) : (year, month % 100 + 1);
                if (next.ToValueTuple() != expected) throw new InvalidOperationException($"Invalid successor of {year}/{month}");
                month = next.Item2;
            }
        }
        if (jd != 2425653 || count != 32690) throw new InvalidOperationException("Wrong historical calendar span.");
    }
}
