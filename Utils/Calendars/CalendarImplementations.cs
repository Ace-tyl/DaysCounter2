using System.Globalization;
using DaysCounter2.Utils.ChineseLunisolar;
using DaysCounter2.Utils.Ethiopian;
using DaysCounter2.Utils.Hebrew;
using DaysCounter2.Utils.IndianNational;
using DaysCounter2.Utils.Persian;
using DaysCounter2.Utils.UmmAlQura;
using R = DaysCounter2.Lang.Resources;

namespace DaysCounter2.Utils;

internal sealed class GregorianSystem() : CalendarSystem(CalendarTypes.Gregorian, DisplayCalendarTypes.Gregorian,
    nameof(R.editor_calendar_gregorian), (EventDateFields.FirstGregorianYear, EventDateFields.LastGregorianYear))
{
    public override CalendarFormatting Formatting { get; } = new(() => new GregorianCalendar());

    public override CalendarDate FromInstant(long second, int offset)
    {
        var date = MyDateTime.FromJulianDay((second + 0.5) / 86400, offset);
        return new(date.year, date.month, date.day, second, offset);
    }

    public override long ToJulianSecond(int year, int month, int day, int hour, int minute, int second, int offset) =>
        new MyDateTime(year, month, day, hour, minute, second, offset).GetJulianSecond();

    public override int DaysInMonth(int year, int month) => MyDateTime.GetDayCountOfMonth(year, month);

    public override string YearSuffix(int year) =>
        HistoricalEra.EditorSuffix(year) ?? base.YearSuffix(year);

    // The day spinner skips the Gregorian reform gap in the direction of travel.
    public override int AdjustEditorDay(int year, int month, int day) =>
        year == 1582 && month == 10 && day is >= 5 and <= 14 ? (day == 14 ? 4 : 15) : day;

    protected override int OccurrenceDay(int year, int month, int day)
    {
        var date = new MyDateTime(year, month, day, timeZoneDelta: 0);
        date.AdjustData();
        return date.day;
    }
}

internal sealed class ChineseLunisolarSystem() : CalendarSystem(CalendarTypes.ChineseLunisolar,
    DisplayCalendarTypes.ChineseLunisolar, nameof(R.editor_calendar_lunisolar), (-4713, 9999))
{
    public override CalendarFormatting Formatting { get; } = new();

    public override CalendarDate FromInstant(long second, int offset)
    {
        var date = LunisolarDateTime.FromJulianDay((second + 0.5) / 86400, offset);
        return new(date.year, date.month, date.day, second, offset);
    }

    public override long ToJulianSecond(int year, int month, int day, int hour, int minute, int second, int offset) =>
        new LunisolarDateTime(year, month, day, hour, minute, second, offset).GetJulianSecond();

    public override int DaysInMonth(int year, int month) => LunisolarDateTime.GetDayCountOfMonth(year, month);
    protected override int MonthsInYear(int year) => LunisolarDateTime.GetLeapMonth(year) == 0 ? 12 : 13;
    protected override int MonthIndex(int year, int month) =>
        LunisolarDateTime.MonthIndex(month, LunisolarDateTime.GetLeapMonth(year));
    protected override int MonthAt(int year, int index) =>
        LunisolarDateTime.MonthAt(index, LunisolarDateTime.GetLeapMonth(year));

    protected override int MonthsInYears(int start, int end)
    {
        int count = 0;
        for (int y = start; y < end; y++) count += MonthsInYear(y);
        return count;
    }

    protected override int AnniversaryMonth(int year, int month) =>
        month > 100 && LunisolarDateTime.GetLeapMonth(year) != month - 100 ? month - 100 : month;

    // The selector reserves 0 for the leap month. Formatting and recurrence
    // retain its month code (101..112) so that its position is unambiguous.
    public override int EditorMonth(int month) => month > 100 ? 0 : month;
    protected override (int Minimum, int Maximum) EditorMonths(int year) =>
        (LunisolarDateTime.GetLeapMonth(year) == 0 ? 1 : 0, 12);
    public override string MonthSuffix(int year, int month) => month == 0
        ? DisplayNumbers.Format(string.Format(R.editor_month_leap, LunisolarDateTime.GetLeapMonth(year))) : "";
    public override string YearSuffix(int year)
    {
        string cycle = LunisolarNames.Year(year, 3, R.Culture);
        return HistoricalEra.EditorSuffix(year, cycle) ?? DescribeYear(year, cycle, R.calendar_era_bc);
    }
}

internal sealed class UmmAlQuraSystem() : CalendarSystem(CalendarTypes.UmmAlQura, DisplayCalendarTypes.UmmAlQura,
    nameof(R.editor_calendar_alhijri), (-5498, 9666))
{
    public override CalendarFormatting Formatting { get; } = new(() => new UmAlQuraCalendar(),
        "calendar_months_islamic", nameof(R.calendar_era_ah), nameof(R.calendar_era_bh));

    public override CalendarDate FromInstant(long second, int offset)
    {
        var date = UmmAlQuraDateTime.FromJulianSecond(second, offset);
        return new(date.Year, date.Month, date.Day, second, offset);
    }

    public override long ToJulianSecond(int year, int month, int day, int hour, int minute, int second, int offset) =>
        new UmmAlQuraDateTime(year, month, day, hour, minute, second, offset).GetJulianSecond();

    public override int DaysInMonth(int year, int month) => UmmAlQuraDateTime.GetDayCountOfMonth(year, month);
    protected override string BeforeEraPattern => R.editor_year_bh;
}

internal sealed class PersianSystem() : CalendarSystem(CalendarTypes.Persian, DisplayCalendarTypes.Persian,
    nameof(R.editor_calendar_persian), (-5334, 9378))
{
    public override CalendarFormatting Formatting { get; } = new(() => new PersianCalendar(),
        "calendar_months_persian", nameof(R.calendar_era_sh), nameof(R.calendar_era_bh));

    public override CalendarDate FromInstant(long second, int offset)
    {
        var date = PersianDateTime.FromJulianDay((second + 0.5) / 86400, offset);
        return new(date.year, date.month, date.day, second, offset);
    }

    public override long ToJulianSecond(int year, int month, int day, int hour, int minute, int second, int offset) =>
        new PersianDateTime(year, month, day, hour, minute, second, offset).GetJulianSecond();

    public override int DaysInMonth(int year, int month) => PersianDateTime.GetDayCountOfMonth(year, month);
    protected override string BeforeEraPattern => R.editor_year_bh;
}

internal sealed class HebrewSystem() : CalendarSystem(CalendarTypes.Hebrew, DisplayCalendarTypes.Hebrew,
    nameof(R.editor_calendar_hebrew), (-952, 13760))
{
    public override CalendarFormatting Formatting { get; } = new(() => new HebrewCalendar(),
        "calendar_months_hebrew", nameof(R.calendar_era_am), nameof(R.calendar_era_before_am));

    public override CalendarDate FromInstant(long second, int offset)
    {
        var date = HebrewDateTime.FromJulianDay((second + 0.5) / 86400, offset);
        return new(date.year, date.month, date.day, second, offset);
    }

    public override long ToJulianSecond(int year, int month, int day, int hour, int minute, int second, int offset) =>
        new HebrewDateTime(year, month, day, hour, minute, second, offset).GetJulianSecond();

    public override int DaysInMonth(int year, int month) => HebrewDateTime.GetDayCountOfMonth(year, month);
    protected override int MonthsInYear(int year) => HebrewDateTime.IsLeapYear(year) ? 13 : 12;
    protected override int MonthsInYears(int start, int end) =>
        HebrewCalendarHelper.GetMonthId(end, 1) - HebrewCalendarHelper.GetMonthId(start, 1);
    public override string YearSuffix(int year) => DescribeYear(year,
        HebrewDateTime.IsLeapYear(year) ? R.editor_year_leap : R.editor_year_common, R.calendar_era_before_am);
}

internal sealed class IndianNationalSystem() : CalendarSystem(CalendarTypes.IndianNational,
    DisplayCalendarTypes.IndianNational, nameof(R.editor_calendar_indian), (-4791, 9921))
{
    public override CalendarFormatting Formatting { get; } = new(
        MonthNamesKey: "calendar_months_indian", ShortMonthNamesKey: "calendar_months_indian_short",
        EraKey: nameof(R.calendar_era_saka), BeforeEraKey: nameof(R.calendar_era_before_saka));

    public override CalendarDate FromInstant(long second, int offset) =>
        IndianNationalDateTime.FromJulianSecond(second, offset).Fields;

    public override long ToJulianSecond(int year, int month, int day, int hour, int minute, int second, int offset) =>
        new IndianNationalDateTime(year, month, day, hour, minute, second, offset).GetJulianSecond();

    public override int DaysInMonth(int year, int month) => IndianNationalDateTime.GetDayCountOfMonth(year, month);
    protected override string BeforeEraPattern => R.editor_year_before_saka;
}

internal sealed class EthiopianSystem() : CalendarSystem(CalendarTypes.Ethiopian,
    DisplayCalendarTypes.Ethiopian, nameof(R.editor_calendar_ethiopian), (-4720, 9992))
{
    public override CalendarFormatting Formatting { get; } = new(
        MonthNamesKey: "calendar_months_ethiopian", ShortMonthNamesKey: "calendar_months_ethiopian_short",
        EraKey: nameof(R.calendar_era_ethiopian), BeforeEraKey: nameof(R.calendar_era_before_ethiopian));

    public override CalendarDate FromInstant(long second, int offset) =>
        EthiopianDateTime.FromJulianSecond(second, offset).Fields;

    public override long ToJulianSecond(int year, int month, int day, int hour, int minute, int second, int offset) =>
        new EthiopianDateTime(year, month, day, hour, minute, second, offset).GetJulianSecond();

    public override int DaysInMonth(int year, int month) => EthiopianDateTime.GetDayCountOfMonth(year, month);
    protected override int MonthsInYear(int year) => 13;
    protected override string BeforeEraPattern => R.editor_year_before_ethiopian;
}
