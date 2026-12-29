using System;

namespace DaysCounter2.Utils.ChineseLunisolar;

// Civil day numbers, independent of the event's UTC offset. Historical New
// Year can be in the preceding Western year, so search the actual starts.
internal static partial class HistoricalLunisolarTable
{
    private const int FirstYear = -714;      // 715 BCE, astronomical numbering
    private const int FirstDay = 1460297;    // 715 BCE Jan 28 (Julian)
    private const int EndDay = 2425653;      // 1929 Feb 10 (Gregorian), excluded
    private static readonly int[] YearStarts = BuildYearStarts();

    internal static bool ContainsYear(int year) => (uint)(year - FirstYear) < Years.Length;
    internal static bool ContainsDay(int day) => day >= FirstDay && day < EndDay;

    // Low four bits: leap month (0 for none). Then two bits per month
    // in chronological order, storing days minus 28. Wei year 236 has
    // a 28-day twelfth month. Index 0 is the first ordinary month.
    internal static int LeapMonth(int year) => (int)(Years[year - FirstYear] & 15);
    private static int Length(uint row, int index) => 28 + (int)((row >> (4 + 2 * index)) & 3);

    private static int[] BuildYearStarts()
    {
        int day = FirstDay;
        int[] starts = new int[Years.Length];
        for (int i = 0; i < starts.Length; i++)
        {
            starts[i] = day;
            uint row = Years[i];
            int count = (row & 15) == 0 ? 12 : 13;
            for (int m = 0; m < count; m++) day += Length(row, m);
        }
        if (day != EndDay) throw new InvalidOperationException("Invalid historical lunisolar table.");
        return starts;
    }

    internal static (int Start, int Days) Month(int year, int index)
    {
        uint row = Years[year - FirstYear];
        int start = YearStarts[year - FirstYear];
        for (int m = 0; m < index; m++) start += Length(row, m);
        return (start, Length(row, index));
    }

    internal static (int Year, int Month, int Day) FromDay(int day)
    {
        int i = Array.BinarySearch(YearStarts, day);
        if (i < 0) i = ~i - 1;
        int remaining = day - YearStarts[i];
        uint row = Years[i];
        int index = 0;
        while (remaining >= Length(row, index))
        {
            remaining -= Length(row, index);
            index++;
        }

        int leap = (int)(row & 15);
        int month = leap == 0 || index < leap ? index + 1
            : index == leap ? 100 + leap : index;
        return (FirstYear + i, month, remaining + 1);
    }
}
