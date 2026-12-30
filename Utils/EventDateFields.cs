using System;

namespace DaysCounter2.Utils;

internal static class EventDateFields
{
    internal const int FirstGregorianYear = -4712;
    internal const int LastGregorianYear = 9999;

    // The editor starts at 00:00 but defaults to the offset in effect when it opens.
    internal static MyDateTime NewEventDate(DateTimeOffset clock) =>
        new(clock.Year, clock.Month, clock.Day, timeZoneDelta: (int)clock.Offset.TotalMinutes);

    internal static string YearSuffix(CalendarTypes calendar, int year) =>
        CalendarSystems.For(calendar).YearSuffix(year);

    internal static string MonthSuffix(CalendarTypes calendar, int year, int month) =>
        CalendarSystems.For(calendar).MonthSuffix(year, month);

    internal static string DaySuffix(CalendarTypes calendar, int year, int month, int day)
    {
        // The weekday belongs to the entered date, even before a time or offset is selected.
        var date = ToDate(calendar, year, month, day, 0, 0, 0, 0);
        return date is null ? "" : string.Format(Lang.Resources.editor_year_description,
            date.ToString("dddd", Lang.Resources.Culture));
    }

    internal static int AdjustEditorDay(CalendarTypes calendar, int year, int month, int day) =>
        CalendarSystems.For(calendar).AdjustEditorDay(year, month, day);

    internal static (int Minimum, int Maximum) YearRange(CalendarTypes calendar) =>
        CalendarSystems.For(calendar).YearRange;

    internal static (int Minimum, int Maximum) MonthRange(CalendarTypes calendar, int year) =>
        CalendarSystems.For(calendar).MonthRange(year);

    internal static (int Minimum, int Maximum) DayRange(CalendarTypes calendar, int year, int month) =>
        CalendarSystems.For(calendar).DayRange(year, month);

    internal static (int Year, int Month, int Day) FromDate(MyDateTime date, CalendarTypes calendar)
    {
        var system = CalendarSystems.For(calendar);
        var local = date.timeZoneDelta.HasValue ? date : date.Clone();
        var fields = system.FromInstant(local.GetJulianSecond(), local.timeZoneDelta!.Value);
        return (fields.Year, system.EditorMonth(fields.Month), fields.Day);
    }

    internal static MyDateTime? ToDate(CalendarTypes calendar, int year, int month, int day,
        int hour, int minute, int second, int timeZone)
    {
        try
        {
            long instant = CalendarSystems.For(calendar).ToJulianSecond(year, month, day, hour, minute, second, timeZone);
            var result = MyDateTime.FromJulianDay((instant + 0.5) / 86400, timeZone);
            return result.year is >= FirstGregorianYear and <= LastGregorianYear && result.IsValidData() ? result : null;
        }
        catch (Exception ex) when (ex is IndexOutOfRangeException or ArgumentOutOfRangeException)
        {
            // The editor can temporarily contain an invalid date, e.g. 1582-10-10.
            return null;
        }
    }
}
