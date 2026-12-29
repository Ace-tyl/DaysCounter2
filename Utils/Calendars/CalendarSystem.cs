using System;
using System.Globalization;
using R = DaysCounter2.Lang.Resources;

namespace DaysCounter2.Utils;

internal abstract class CalendarSystem : ICalendarSystem
{
    private readonly string nameKey;
    private readonly Lazy<CalendarDate> first, last;
    public CalendarTypes Kind { get; }
    public DisplayCalendarTypes DisplayKind { get; }
    public (int Minimum, int Maximum) YearRange { get; }

    protected CalendarSystem(CalendarTypes kind, DisplayCalendarTypes displayKind, string nameKey,
        (int Minimum, int Maximum) yearRange)
    {
        Kind = kind;
        DisplayKind = displayKind;
        this.nameKey = nameKey;
        YearRange = yearRange;

        // Some calendars need astronomical calculations far from the present.
        // Only evaluate an endpoint when its year is selected in the editor.
        first = new(() => FromInstant(new MyDateTime(EventDateFields.FirstGregorianYear, 1, 1,
            timeZoneDelta: 0).GetJulianSecond(), 0));
        last = new(() => FromInstant(new MyDateTime(EventDateFields.LastGregorianYear, 12, 31,
            timeZoneDelta: 0).GetJulianSecond(), 0));
    }

    public string Name(CultureInfo culture) => R.ResourceManager.GetString(nameKey, culture)!;
    public abstract CalendarFormatting Formatting { get; }
    public abstract CalendarDate FromInstant(long second, int offset);
    public abstract long ToJulianSecond(int year, int month, int day, int hour, int minute, int second, int offset);
    public abstract int DaysInMonth(int year, int month);

    protected virtual int MonthsInYear(int year) => 12;
    protected virtual int MonthIndex(int year, int month) => month - 1;
    protected virtual int MonthAt(int year, int index) => index + 1;
    protected virtual int AnniversaryMonth(int year, int month) => Math.Min(month, MonthsInYear(year));
    protected virtual int OccurrenceDay(int year, int month, int day) => Math.Min(day, DaysInMonth(year, month));

    // Full calendar years in [start, end). Calendars with leap months override this.
    protected virtual int MonthsInYears(int start, int end) => (end - start) * MonthsInYear(start);

    public long NextOccurrence(long start, long now, int offset, LoopTypes unit, int interval)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(interval);
        if (unit is not (LoopTypes.Months or LoopTypes.Years)) throw new ArgumentOutOfRangeException(nameof(unit));
        if (now <= start) return start;
        var origin = FromInstant(start, offset);
        var current = FromInstant(now, offset);

        // Always anchor to the original day and wall clock. Clamping to a short
        // month must not change the day of subsequent occurrences.
        long Occurrence(int y, int m)
        {
            int time = origin.SecondOfDay;
            return ToJulianSecond(y, m, OccurrenceDay(y, m, origin.Day),
                time / 3600, time / 60 % 60, time % 60, offset);
        }

        int year = current.Year;
        if (unit == LoopTypes.Years)
        {
            int remainder = (year - origin.Year) % interval;
            if (remainder == 0)
            {
                long due = Occurrence(year, AnniversaryMonth(year, origin.Month));
                if (due >= now) return due;
            }
            year += interval - remainder;
            return Occurrence(year, AnniversaryMonth(year, origin.Month));
        }

        int index = MonthIndex(year, current.Month);
        // A monthly event is due in every month. Only longer intervals
        // require counting leap months between the original and current years.
        int phase = interval == 1 ? 0 : (MonthsInYears(origin.Year, year)
            + index - MonthIndex(origin.Year, origin.Month)) % interval;
        if (phase == 0)
        {
            long due = Occurrence(year, current.Month);
            if (due >= now) return due;
        }
        index += interval - phase;
        while (true)
        {
            int count = MonthsInYear(year);
            if (index < count) return Occurrence(year, MonthAt(year, index));
            index -= count;
            year++;
        }
    }

    protected virtual (int Minimum, int Maximum) EditorMonths(int year) => (1, MonthsInYear(year));

    public (int Minimum, int Maximum) MonthRange(int year)
    {
        var (min, max) = EditorMonths(year);
        if (year == YearRange.Minimum) min = EditorMonth(first.Value.Month);
        if (year == YearRange.Maximum) max = EditorMonth(last.Value.Month);
        return (min, max);
    }

    public (int Minimum, int Maximum) DayRange(int year, int month)
    {
        int min = year == YearRange.Minimum && month == EditorMonth(first.Value.Month) ? first.Value.Day : 1;
        int max = year == YearRange.Maximum && month == EditorMonth(last.Value.Month)
            ? last.Value.Day : DaysInMonth(year, month);
        return (min, max);
    }

    public virtual int EditorMonth(int month) => month;
    public virtual int AdjustEditorDay(int year, int month, int day) => day;
    public virtual string MonthSuffix(int year, int month) => "";
    protected virtual string BeforeEraPattern => R.editor_year_bc;
    public virtual string YearSuffix(int year) =>
        year > 0 ? "" : DisplayNumbers.Format(string.Format(BeforeEraPattern, 1 - year));

    protected static string DescribeYear(int year, string description, string beforeEra) =>
        year > 0 ? string.Format(R.editor_year_description, description)
            : DisplayNumbers.Format(string.Format(R.editor_year_description_before, description, beforeEra, 1 - year));
}
