using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DaysCounter2.Utils;

// A calendar determines the date. Its names and formatting conventions follow the UI language.
internal sealed class CalendarDateFormatter
{
    private static readonly ConcurrentDictionary<(string Language, DisplayCalendarTypes Calendar), CalendarDateFormatter> Cache = new();

    private readonly CultureInfo language;
    private readonly Calendar calendar;
    private readonly DateTimeFormatInfo dateFormat;
    private readonly bool useNumericFields;
    private readonly bool missingCalendarData;

    internal static CalendarDateFormatter For(CultureInfo language, DisplayCalendarTypes kind) =>
        Cache.GetOrAdd((language.Name, kind), static (key, ui) => new CalendarDateFormatter(ui, key.Calendar), language);

    private CalendarDateFormatter(CultureInfo ui, DisplayCalendarTypes kind)
    {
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

    internal bool InRange(DateTime value) =>
        value >= calendar.MinSupportedDateTime && value <= calendar.MaxSupportedDateTime;

    internal string Format(DateTime value, string? format)
    {
        if (useNumericFields) format = NumericPattern(value, format);
        return DisplayNumbers.Format(value.ToString(format, dateFormat), language);
    }

    // Leave quoted text, backslash escapes, weekday names and the time to DateTime.ToString.
    private static readonly Regex DateFields = new(
        """'(?:\\.|[^'\\])*'|"(?:\\.|[^"\\])*"|\\.|%[yMdg]|y+|M+|d+|g+""",
        RegexOptions.CultureInvariant);

    private string NumericPattern(DateTime value, string? pattern)
    {
        if (string.IsNullOrEmpty(pattern)) pattern = "G";
        if (pattern.Length == 1)
        {
            // Round-trip, sortable, RFC and universal formats keep their .NET semantics.
            switch (pattern[0])
            {
                case 'd': pattern = dateFormat.ShortDatePattern; break;
                case 'D': pattern = dateFormat.LongDatePattern; break;
                case 'f': pattern = dateFormat.LongDatePattern + " " + dateFormat.ShortTimePattern; break;
                case 'F': pattern = dateFormat.FullDateTimePattern; break;
                case 'g': pattern = dateFormat.ShortDatePattern + " " + dateFormat.ShortTimePattern; break;
                case 'G': pattern = dateFormat.ShortDatePattern + " " + dateFormat.LongTimePattern; break;
                case 'm' or 'M': pattern = dateFormat.MonthDayPattern; break;
                case 'y' or 'Y': pattern = dateFormat.YearMonthPattern; break;
                default: return pattern;
            }
        }

        return DateFields.Replace(pattern, match =>
        {
            string token = match.Value;
            int start = token[0] == '%' ? 1 : 0;
            int width = token.Length - start;
            int number;
            switch (token[start])
            {
                case 'y':
                    number = calendar.GetYear(value);
                    if (width <= 2) number %= 100;
                    break;
                case 'M' when width <= 2 || missingCalendarData:
                    number = calendar.GetMonth(value);
                    if (width > 2) width = 1;
                    break;
                case 'd' when width <= 2:
                    number = calendar.GetDayOfMonth(value);
                    break;
                case 'g' when missingCalendarData:
                    string key = calendar switch
                    {
                        UmAlQuraCalendar => nameof(Lang.Resources.editor_calendar_alhijri),
                        PersianCalendar => nameof(Lang.Resources.editor_calendar_persian),
                        _ => nameof(Lang.Resources.editor_calendar_hebrew)
                    };
                    string name = Lang.Resources.ResourceManager.GetString(key, language)!;
                    return "'" + name.Replace("'", "\\'") + "'";
                default:
                    return token;
            }
            return "'" + number.ToString("D" + width, CultureInfo.InvariantCulture) + "'";
        });
    }
}
