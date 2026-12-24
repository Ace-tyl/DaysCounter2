using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using DaysCounter2.Utils.ChineseLunisolar;

namespace DaysCounter2.Utils;

// A calendar determines the date. Its names and formatting conventions follow the UI language.
internal sealed class CalendarDateFormatter
{
    private static readonly ConcurrentDictionary<(string Language, DisplayCalendarTypes Calendar), CalendarDateFormatter> Cache = new();

    private readonly DisplayCalendarTypes kind;
    private readonly CultureInfo language;
    private readonly Calendar calendar;
    private readonly DateTimeFormatInfo dateFormat;
    private readonly bool useNumericFields;
    private readonly bool missingCalendarData;
    private readonly string[]? fullMonthNames;
    private sealed record DatePatterns(string Short, string Long, string Full, string MonthDay, string YearMonth);
    private readonly DatePatterns patterns;
    private readonly DatePatterns? beforeEraPatterns;

    internal static CalendarDateFormatter For(IFormatProvider? provider, DisplayCalendarTypes kind)
    {
        var ui = provider as CultureInfo ?? CultureInfo.CurrentCulture;
        if (provider is not null and not CultureInfo &&
            provider.GetFormat(typeof(DateTimeFormatInfo)) is DateTimeFormatInfo info)
        {
            var custom = (CultureInfo)ui.Clone();
            custom.DateTimeFormat = info;
            return new CalendarDateFormatter(custom, kind);
        }
        // A caller may have customized separators or patterns on a cloned culture.
        if (!ui.IsReadOnly) return new CalendarDateFormatter(ui, kind);
        return Cache.GetOrAdd((ui.Name, kind), static (key, language) =>
            new CalendarDateFormatter(language, key.Calendar), ui);
    }

    private CalendarDateFormatter(CultureInfo ui, DisplayCalendarTypes kind)
    {
        this.kind = kind;
        language = ui;
        calendar = kind switch
        {
            DisplayCalendarTypes.UmmAlQura => new UmAlQuraCalendar(),
            DisplayCalendarTypes.Persian => new PersianCalendar(),
            DisplayCalendarTypes.Hebrew => new HebrewCalendar(),
            _ => new GregorianCalendar()
        };

        if (calendar is GregorianCalendar)
        {
            dateFormat = WithCalendar(ui, calendar) ?? CultureInfo.InvariantCulture.DateTimeFormat;
            patterns = StandardDates();
            return;
        }

        // The application's English resource uses the invariant culture. ICU needs an
        // explicit language and, on some systems, a region which offers this calendar.
        var locale = ui.Name.Length == 0 ? CultureInfo.GetCultureInfo("en-US")
            : ui.IsNeutralCulture ? CultureInfo.CreateSpecificCulture(ui.Name) : ui;
        var localized = WithCalendar(locale, calendar) ?? RegionalFormat(locale, calendar, ui.DateTimeFormat);
        missingCalendarData = localized == null;
        dateFormat = localized ?? WithCalendar(locale, new GregorianCalendar()) ?? CultureInfo.InvariantCulture.DateTimeFormat;

        // .NET prints Hebrew letters even for numeric fields in other languages.
        useNumericFields = missingCalendarData || calendar is HebrewCalendar && locale.TwoLetterISOLanguageName != "he";

        // Keep native grammatical forms where available. Some platforms omit the
        // calendar entirely or supply ordinal labels such as 四月 or 10月.
        if (missingCalendarData || locale.TwoLetterISOLanguageName == "zh" ||
            dateFormat.MonthNames.Take(12).Any(name => name.Length == 0 || char.IsDigit(name[0])))
        {
            fullMonthNames = Text(kind switch
            {
                DisplayCalendarTypes.Hebrew => "calendar_months_hebrew",
                DisplayCalendarTypes.UmmAlQura => "calendar_months_islamic",
                DisplayCalendarTypes.Persian => "calendar_months_persian",
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            }).Split('|');
        }
        patterns = StandardDates();
        if (calendar is PersianCalendar)
        {
            beforeEraPatterns = patterns;
            patterns = new(WithoutEra(patterns.Short), WithoutEra(patterns.Long), WithoutEra(patterns.Full),
                WithoutEra(patterns.MonthDay), WithoutEra(patterns.YearMonth));
        }
    }

    // Build the standard patterns once per calendar and language. Keep the
    // underlying culture unchanged for custom, sortable and UTC formats.
    private DatePatterns StandardDates()
    {
        string shortDate = dateFormat.ShortDatePattern;
        if (kind == DisplayCalendarTypes.ChineseLunisolar && language.TwoLetterISOLanguageName is "zh" or "ja" or "ko")
        {
            bool korean = language.TwoLetterISOLanguageName == "ko";
            string year = korean ? "yyyy년(CCC) " : "yyyy年（CCC）";
            string monthDay = korean ? "MMM DD" : "MMMDD";
            string longDate = year + monthDay + " dddd";
            return new(shortDate, longDate, longDate + " " + dateFormat.LongTimePattern, monthDay, year + "MMM");
        }

        string NamedMonth(string pattern) => calendar is GregorianCalendar ? pattern :
            DateFields.Replace(pattern, m => m.Value is "M" or "MM" or "MMM" or "%M" ? "MMMM" : m.Value);
        return new(shortDate, NamedMonth(dateFormat.LongDatePattern), NamedMonth(dateFormat.FullDateTimePattern),
            NamedMonth(dateFormat.MonthDayPattern), NamedMonth(dateFormat.YearMonthPattern));
    }

    // The era can precede the year (gyyyy or g yyyy) or follow it (yyyy g).
    // Drop only the field and its separator, preserving quoted and escaped text.
    private static string WithoutEra(string pattern)
    {
        var era = DateFields.Matches(pattern).FirstOrDefault(m => m.Value[0] == 'g' || m.Value == "%g");
        if (era == null) return pattern;
        int end = era.Index + era.Length;
        if (end < pattern.Length && char.IsWhiteSpace(pattern[end])) end++;
        return pattern.Remove(era.Index, end - era.Index).TrimEnd();
    }

    private static DateTimeFormatInfo? WithCalendar(CultureInfo culture, Calendar calendar)
    {
        if (culture.DateTimeFormat.Calendar.GetType() == calendar.GetType()) return culture.DateTimeFormat;
        if (!Array.Exists(culture.OptionalCalendars, candidate => candidate.GetType() == calendar.GetType()))
            return null;

        var format = (DateTimeFormatInfo)culture.DateTimeFormat.Clone();
        format.Calendar = calendar;
        return DateTimeFormatInfo.ReadOnly(format);
    }

    private static DateTimeFormatInfo? RegionalFormat(CultureInfo locale, Calendar calendar, DateTimeFormatInfo ui)
    {
        string tag = locale.Name switch
        {
            "zh-CN" => "zh-Hans",
            "zh-HK" or "zh-TW" => "zh-Hant",
            _ => locale.TwoLetterISOLanguageName
        };
        string region = calendar switch
        {
            UmAlQuraCalendar => "AE",
            PersianCalendar => "IR",
            HebrewCalendar => "IL",
            _ => throw new ArgumentException(nameof(calendar))
        };

        try
        {
            var regional = WithCalendar(CultureInfo.GetCultureInfo($"{tag}-{region}"), calendar);
            if (regional == null) return null;

            // Borrow the calendar and its localized names, without changing the user's
            // clock (e.g. 24-hour zh-CN vs. 12-hour zh-Hans-AE) or short date order.
            var format = (DateTimeFormatInfo)regional.Clone();
            format.ShortDatePattern = ui.ShortDatePattern;
            format.DateSeparator = ui.DateSeparator;
            format.ShortTimePattern = ui.ShortTimePattern;
            format.LongTimePattern = ui.LongTimePattern;
            format.TimeSeparator = ui.TimeSeparator;
            format.AMDesignator = ui.AMDesignator;
            format.PMDesignator = ui.PMDesignator;
            return DateTimeFormatInfo.ReadOnly(format);
        }
        catch (CultureNotFoundException)
        {
            // Platforms without this locale can still use the calendar's numeric fields.
            return null;
        }
    }

    private bool NativeRange(DateTime date) => kind != DisplayCalendarTypes.ChineseLunisolar &&
        date >= calendar.MinSupportedDateTime && date <= calendar.MaxSupportedDateTime;

    internal string Format(DateTime value, string? format)
    {
        // DateTime's R and u specifiers append a UTC suffix without converting local time.
        if (value.Kind == DateTimeKind.Local && format is "R" or "r" or "u")
            value = value.ToUniversalTime();
        if (IsUniversalOrSortable(format))
            return DisplayNumbers.Format(value.ToString(format, dateFormat), language);

        if (NativeRange(value))
        {
            // A standard pattern can itself contain an era, e.g. the Persian
            // long date. Expand before looking for g so a standalone g keeps
            // its standard short date + short time meaning.
            bool custom = format is { Length: > 1 };
            string? expanded = calendar is GregorianCalendar ? null : Expand(format);
            if (useNumericFields || format == "C" ||
                (custom && format.AsSpan().IndexOfAny('Y', 'C', 'D') >= 0) ||
                (expanded != null && (expanded.Contains('g') ||
                    calendar is HebrewCalendar && expanded.Contains("MMM", StringComparison.Ordinal) ||
                    fullMonthNames != null && expanded.Contains("MMMM", StringComparison.Ordinal))))
                format = Rewrite(NativeFields(value), format, native: true, useClockOffset: true);
            else if (expanded != null) format = expanded;
            return DisplayNumbers.Format(value.ToString(format, dateFormat), language);
        }

        int offset = value.Kind == DateTimeKind.Utc ? 0 : (int)TimeZoneInfo.Local.GetUtcOffset(value).TotalMinutes;
        long second = CalendarDate.DotNetEpoch + value.Ticks / TimeSpan.TicksPerSecond - offset * 60L;
        var date = CalendarDate.FromInstant(kind, second, offset);
        string pattern = Rewrite(date, format, native: false, useClockOffset: true);
        return DisplayNumbers.Format(value.ToString(pattern, dateFormat), language);
    }

    private CalendarDate NativeFields(DateTime value) => new(calendar.GetYear(value),
        calendar.GetMonth(value), calendar.GetDayOfMonth(value),
        CalendarDate.DotNetEpoch + value.Ticks / TimeSpan.TicksPerSecond, 0);

    // Model dates have an explicit offset, just like DateTimeOffset. Never ask the
    // system for the offset of a substitute year, even for time-only patterns.
    internal string Format(CalendarDate date, string? format)
    {
        if (IsUniversalOrSortable(format))
        {
            bool utc = format is "r" or "R" or "u" or "U";
            var civil = kind == DisplayCalendarTypes.Gregorian && (!utc || date.Offset == 0)
                ? date : CalendarDate.FromInstant(DisplayCalendarTypes.Gregorian, date.JulianSecond, utc ? 0 : date.Offset);
            var gregorian = For(format == "U" ? language : CultureInfo.InvariantCulture, DisplayCalendarTypes.Gregorian);
            string pattern = format switch
            {
                "o" or "O" => "yyyy'-'MM'-'dd'T'HH':'mm':'ss.fffffffK",
                "r" or "R" => DateTimeFormatInfo.InvariantInfo.RFC1123Pattern,
                "s" => DateTimeFormatInfo.InvariantInfo.SortableDateTimePattern,
                "u" => DateTimeFormatInfo.InvariantInfo.UniversalSortableDateTimePattern,
                _ => gregorian.dateFormat.FullDateTimePattern
            };
            return DisplayNumbers.Format(gregorian.FormatFields(civil, pattern), language);
        }

        // In Hebrew, .NET formats numeric fields using letters. Use its rendering
        // only when the supplied date really is in the Hebrew calendar's table.
        if (calendar is HebrewCalendar && !useNumericFields &&
            date.LocalSecond >= CalendarDate.DotNetEpoch + calendar.MinSupportedDateTime.Ticks / TimeSpan.TicksPerSecond &&
            date.LocalSecond <= CalendarDate.DotNetEpoch + calendar.MaxSupportedDateTime.Ticks / TimeSpan.TicksPerSecond)
        {
            var local = new DateTime((date.LocalSecond - CalendarDate.DotNetEpoch) * TimeSpan.TicksPerSecond);
            return local.ToString(Rewrite(date, format, native: true, useClockOffset: false), dateFormat);
        }
        return FormatFields(date, format);
    }

    private string FormatFields(CalendarDate date, string? format)
    {
        string pattern = Rewrite(date, format, native: false);
        // All calendar and offset fields are now literals. Delegate only time, separators,
        // quoting, escapes and fractional seconds to the runtime.
        var clock = new DateTime(2000, 1, 1).AddSeconds(date.SecondOfDay);
        return DisplayNumbers.Format(clock.ToString(pattern, dateFormat), language);
    }

    private static bool IsUniversalOrSortable(string? format) =>
        format is "o" or "O" or "r" or "R" or "s" or "u" or "U";

    // As in DateTimeFormat.ExpandStandardFormatToCustomPattern, a single letter
    // is a standard format. %Y unambiguously requests a single era-year field.
    private string Expand(string? format, int year = 1)
    {
        var dates = year <= 0 && beforeEraPatterns != null ? beforeEraPatterns : patterns;
        return format switch
        {
            "d" => dates.Short,
            "D" => dates.Long,
            "f" => dates.Long + " " + dateFormat.ShortTimePattern,
            "F" => dates.Full,
            "C" => "%C",
            "g" => dates.Short + " " + dateFormat.ShortTimePattern,
            null or "" or "G" => dates.Short + " " + dateFormat.LongTimePattern,
            "m" or "M" => dates.MonthDay,
            "t" => dateFormat.ShortTimePattern,
            "T" => dateFormat.LongTimePattern,
            "y" or "Y" => dates.YearMonth,
            { Length: 1 } => throw new FormatException("Invalid date format."),
            _ => format
        };
    }

    // Quoted and escaped letters are literals, including in culture-supplied patterns.
    private static readonly Regex DateFields = new(
        """'(?:\\.|[^'\\])*'|"(?:\\.|[^"\\])*"|\\.|%[yYCMdDgzK]|y+|Y+|C+|M+|d+|D+|g+|z+|K""",
        RegexOptions.CultureInvariant);

    private static string Literal(string text) => "'" + text.Replace("\\", "\\\\").Replace("'", "\\'") + "'";

    private string Rewrite(CalendarDate date, string? format, bool native, bool useClockOffset = false)
    {
        string pattern = Expand(format, date.Year);
        return DateFields.Replace(pattern, match =>
        {
            string token = match.Value;
            int start = token[0] == '%' ? 1 : 0;
            int width = token.Length - start;
            char field = token[start];
            if (field == 'M' && width >= 3 && MonthNameOverride(date, width) is string monthName)
            {
                var suffix = pattern.AsSpan(match.Index + match.Length);
                if (monthName.EndsWith('月') && suffix is ['月', ..] or ['\\' or '\'' or '"', '月', ..])
                    monthName = monthName[..^1];
                return Literal(monthName);
            }
            if (native && !useNumericFields && field is not ('Y' or 'C' or 'D' or 'g' or 'K' or 'z')) return token;
            switch (field)
            {
                case 'C':
                    return Literal(kind == DisplayCalendarTypes.ChineseLunisolar
                        ? LunisolarNames.Year(date.Year, width, language) : "");
                case 'D' when width <= 2:
                    if (kind == DisplayCalendarTypes.ChineseLunisolar &&
                        LunisolarNames.Day(date.Day, language) is string name) return Literal(name);
                    // Let the runtime see the numeric day for Hebrew numerals and
                    // genitive month names. Empty literals keep DDdddd as two fields.
                    if (native && !useNumericFields) return width == 1 ? "''d''" : "''dd''";
                    return Literal(Number(date.Day, width));
                case 'Y':
                    return Literal(Number(date.Year <= 0 ? 1L - date.Year : date.Year, width));
                case 'y':
                    return Literal(Number(width <= 2 ? date.Year % 100 : date.Year, width));
                case 'M':
                    if (native && width >= 3 && !missingCalendarData) return token;
                    return Literal(Month(date, width, pattern, match.Index + match.Length));
                case 'd' when width <= 2:
                    return Literal(Number(date.Day, width));
                case 'd' when !native:
                    return Literal(width == 3 ? dateFormat.GetAbbreviatedDayName(date.Weekday)
                        : dateFormat.GetDayName(date.Weekday));
                case 'g':
                    return Literal(Era(date.Year));
                case 'K' when !useClockOffset:
                case 'z' when !useClockOffset:
                    int minutes = Math.Abs(date.Offset);
                    string zone = (date.Offset < 0 ? "-" : "+") + Number(minutes / 60, field == 'z' && width == 1 ? 1 : 2);
                    if (field == 'K' || width >= 3) zone += ":" + Number(minutes % 60, 2);
                    return Literal(zone);
                default:
                    return token;
            }
        });
    }

    private static string Number(long value, int width) =>
        value.ToString("D" + width, CultureInfo.InvariantCulture);

    private string? MonthNameOverride(CalendarDate date, int width)
    {
        if (width >= 4) return fullMonthNames?[MonthNameIndex(date)];
        if (calendar is not HebrewCalendar) return null;

        // .NET's abbreviated table uses leap-year slots. In common years it
        // calls Adar "Adar I" and skips 7 in the Simplified Chinese ordinals.
        if (!Hebrew.HebrewDateTime.IsLeapYear(date.Year))
        {
            if (language.Name == "zh-CN") return Number(date.Month, 1) + "月";
            if (date.Month == 6 && !missingCalendarData) return dateFormat.GetMonthName(6);
        }
        return missingCalendarData ? fullMonthNames![MonthNameIndex(date)] : null;
    }

    // The resource lists the twelve common-year months, then Adar I and II.
    private int MonthNameIndex(CalendarDate date)
    {
        if (calendar is HebrewCalendar && date.Month >= 6 && Hebrew.HebrewDateTime.IsLeapYear(date.Year))
            return date.Month switch { 6 => 12, 7 => 13, _ => date.Month - 2 };
        return date.Month - 1;
    }

    private string Month(CalendarDate date, int width, string pattern, int next)
    {
        if (kind == DisplayCalendarTypes.ChineseLunisolar)
        {
            int month = date.Month % 100;
            char suffix = next < pattern.Length ? pattern[next] : '\0';
            string name = width <= 2 ? Number(month, width)
                : LunisolarNames.Month(month, language, suffix) ?? Number(month, 1);
            return date.Month > 100 ? string.Format(language, Text(nameof(Lang.Resources.calendar_leap_month)), name) : name;
        }
        if (width <= 2 || missingCalendarData) return Number(date.Month, Math.Min(width, 2));
        if (calendar is HebrewCalendar)
        {
            // Hebrew month names depend on whether the year contains both Adars.
            // Ask ICU for the name using a known leap or common year of the same type.
            int year = Hebrew.HebrewDateTime.IsLeapYear(date.Year) ? 5784 : 5785;
            return calendar.ToDateTime(year, date.Month, 1, 0, 0, 0, 0).ToString(width == 3 ? "MMM" : "MMMM", dateFormat);
        }
        bool genitive = DateFields.Matches(pattern).Any(m => m.Value is "d" or "dd" or "%d" or "D" or "DD" or "%D");
        if (genitive)
            return (width == 3 ? dateFormat.AbbreviatedMonthGenitiveNames : dateFormat.MonthGenitiveNames)[date.Month - 1];
        return width == 3 ? dateFormat.GetAbbreviatedMonthName(date.Month) : dateFormat.GetMonthName(date.Month);
    }

    internal string Era(int year)
    {
        if (year <= 0)
            return Text(kind switch
            {
                DisplayCalendarTypes.UmmAlQura or DisplayCalendarTypes.Persian => nameof(Lang.Resources.calendar_era_bh),
                DisplayCalendarTypes.Hebrew => nameof(Lang.Resources.calendar_era_before_am),
                _ => nameof(Lang.Resources.calendar_era_bc)
            });
        // Some runtimes return a fixed Arabic string for Um Al Qura and
        // "C.E." for Hebrew regardless of the requested display language.
        return kind switch
        {
            DisplayCalendarTypes.UmmAlQura => Text(nameof(Lang.Resources.calendar_era_ah)),
            DisplayCalendarTypes.Persian => Text(nameof(Lang.Resources.calendar_era_sh)),
            DisplayCalendarTypes.Hebrew => Text(nameof(Lang.Resources.calendar_era_am)),
            _ => dateFormat.GetEraName(Calendar.CurrentEra)
        };
    }

    internal string Name => Text(kind switch
    {
        DisplayCalendarTypes.ChineseLunisolar => nameof(Lang.Resources.editor_calendar_lunisolar),
        DisplayCalendarTypes.UmmAlQura => nameof(Lang.Resources.editor_calendar_alhijri),
        DisplayCalendarTypes.Persian => nameof(Lang.Resources.editor_calendar_persian),
        DisplayCalendarTypes.Hebrew => nameof(Lang.Resources.editor_calendar_hebrew),
        _ => nameof(Lang.Resources.editor_calendar_gregorian)
    });

    private string Text(string key) => Lang.Resources.ResourceManager.GetString(key, language)!;
}
