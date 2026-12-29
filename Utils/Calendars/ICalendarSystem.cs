using System;
using System.Globalization;

namespace DaysCounter2.Utils;

// Some calendars only have a native implementation for part of their range.
// Use a factory because DateTimeFormatInfo owns a mutable Calendar.
internal sealed record CalendarFormatting(Func<Calendar>? CreateNative = null,
    string? MonthNamesKey = null, string? EraKey = null,
    string BeforeEraKey = nameof(Lang.Resources.calendar_era_bc), string? ShortMonthNamesKey = null);

// Calendar fields are transient. Files and sync snapshots still store a civil
// MyDateTime and a calendar ID independent of the display ID.
internal interface ICalendarSystem
{
    CalendarTypes Kind { get; }
    DisplayCalendarTypes DisplayKind { get; }
    string Name(CultureInfo culture);
    CalendarFormatting Formatting { get; }

    CalendarDate FromInstant(long second, int offset);
    long ToJulianSecond(int year, int month, int day, int hour, int minute, int second, int offset);
    int DaysInMonth(int year, int month);
    long NextOccurrence(long start, long now, int offset, LoopTypes unit, int interval);

    // Editor fields may have different month codes and narrower limits than
    // the calendar itself. Recurrences use the unrestricted calendar.
    (int Minimum, int Maximum) YearRange { get; }
    (int Minimum, int Maximum) MonthRange(int year);
    (int Minimum, int Maximum) DayRange(int year, int month);
    int EditorMonth(int month);
    int AdjustEditorDay(int year, int month, int day);
    string YearSuffix(int year);
    string MonthSuffix(int year, int month);
}
