using System;
using System.Collections.Generic;
using System.Globalization;

namespace DaysCounter2.Utils;

// Keep the reference independent of controls so every example can be checked
// against the same formatter used by settings and the event list.
internal sealed class DateTimeFormatGuide
{
    internal sealed record Row(string Pattern, string Description, string Example, params string[] Aliases);
    internal sealed record Section(string Title, string Note, List<Row> Rows);

    internal readonly List<Section> Sections = [];
    internal readonly string Reference;
    private readonly CultureInfo culture;

    internal string Text(string key) => DisplayNumbers.Format(
        Lang.Resources.ResourceManager.GetString("formatHelp_" + key, culture)!, culture);

    internal DateTimeFormatGuide(CultureInfo culture, DisplayCalendarTypes calendar, DateTime sample)
    {
        this.culture = culture;
        var formatter = CalendarDateFormatter.For(culture, calendar);
        bool lunar = calendar == DisplayCalendarTypes.ChineseLunisolar;
        bool traditional = lunar && culture.TwoLetterISOLanguageName is "zh" or "ja" or "ko";
        bool hebrew = calendar == DisplayCalendarTypes.Hebrew;
        bool hebrewNumbers = hebrew && culture.TwoLetterISOLanguageName == "he";
        Reference = DisplayNumbers.Format(sample.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture), culture);

        List<Row> Start(string title, string note)
        {
            var rows = new List<Row>();
            Sections.Add(new Section(Text(title), note, rows));
            return rows;
        }

        var rows = Start("standard", Text("standalone"));
        void Add(string pattern, string description, params string[] aliases) =>
            rows.Add(new Row(pattern, Text(description), formatter.Format(sample, pattern), aliases));

        Add("d", "shortDate");
        Add("D", "longDate");
        Add("f", "fullShort");
        Add("F", traditional ? "lunarFull" : "full");
        Add("g", "shortShort");
        Add("G", "shortLong");
        Add("M", "monthDay", "m");
        Add("Y", "yearMonth", "y");
        Add("t", "shortTime");
        Add("T", "longTime");
        Add("O", "roundTrip", "o");
        Add("R", "rfc", "r");
        Add("s", "sortable");
        Add("u", "universal");
        Add("U", "universalFull");

        rows = Start("custom", Text("combine") + (lunar ? "\n" + Text("lunarNote") : ""));
        Add("%y", hebrewNumbers ? "year" : "yearShort");
        Add("yy", hebrewNumbers ? "year" : "yearShortPadded");
        Add("yyyy", "year");
        Add("%Y", "eraYear");
        Add("YYYY", "eraYear");
        Add("gg", "era", "%g");
        Add("%M", "numberMonth");
        Add("MM", hebrewNumbers ? "numberMonth" : "numberMonthPadded");
        Add("MMM", lunar ? "lunarMonth" : "monthShort");
        Add("MMMM", calendar switch
        {
            DisplayCalendarTypes.ChineseLunisolar => "lunarMonth",
            DisplayCalendarTypes.Hebrew => "hebrewMonth",
            DisplayCalendarTypes.Ethiopian => "ethiopianMonth",
            _ => "month"
        });
        Add("%d", "numberDay");
        Add("dd", hebrewNumbers ? "numberDay" : "numberDayPadded");
        Add("%D", traditional ? "dayName" : "numberDay");
        Add("DD", traditional ? "dayName" : hebrewNumbers ? "numberDay" : "numberDayPadded");
        Add("ddd", "weekdayShort");
        Add("dddd", "weekday");
        if (lunar)
        {
            Add("C", "stem", "%C");
            Add("CC", "branch");
            Add("CCC", "cycle");
            Add("CCCC", "zodiac");
        }
        else Add("C", "unused", "%C", "CC", "CCC", "CCCC");

        rows = Start("clock", Text("timeNote"));
        void Pair(string letter, string key)
        {
            Add("%" + letter, key);
            string padded = letter + letter;
            rows.Add(new Row(padded, Text(key) + " · " + Text("padded"), formatter.Format(sample, padded)));
        }
        Pair("h", "hour12");
        Pair("H", "hour24");
        Pair("m", "minute");
        Pair("s", "second");
        Add("fff", "fraction");
        Add("FFF", "fractionTrim");
        Add("%t", "period");
        Add("tt", "period");
        Pair("z", "offset");
        Add("zzz", "offsetFull");
        Add("%K", "zone");
        Add("%/", "dateSeparator");
        Add("%:", "timeSeparator");

        rows = Start("patterns", Text("literalNote"));
        Add("yyyy-MM-dd HH:mm:ss", "default");
        Add("'M' = %M", "literal");
        Add(@"\M = %M", "escape");
        const string eraPattern = "yyyy '→' gg YYYY";
        var system = CalendarSystems.For(calendar);
        int exampleYear = system.YearRange.Minimum <= -1045 ? -1045 : 0;
        var beforeEra = system.FromInstant(system.ToJulianSecond(exampleYear, 1, 1, 0, 0, 0, 0), 0);
        rows.Add(new Row(eraPattern, Text("beforeEra"), formatter.Format(beforeEra, eraPattern)));

        void OtherDate(DateTime day, string pattern, string description)
        {
            string date = DisplayNumbers.Format(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), culture);
            rows.Add(new Row(pattern, Text(description) + " · " + date, formatter.Format(day, pattern)));
        }
        if (lunar)
            OtherDate(new DateTime(2023, 3, 22), culture.TwoLetterISOLanguageName is "zh" or "ja" ? "MMMDD" : "MMM DD", "leap");
        if (hebrew)
        {
            OtherDate(new DateTime(2024, 2, 10), "MMMM", "hebrewMonth");
            OtherDate(new DateTime(2024, 3, 11), "MMMM", "hebrewMonth");
        }
        if (calendar == DisplayCalendarTypes.Ethiopian)
            OtherDate(new DateTime(2027, 9, 11), "d MMMM yyyy", "ethiopianMonth");
    }
}
