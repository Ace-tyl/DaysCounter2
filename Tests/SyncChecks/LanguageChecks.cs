using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Media;
using DaysCounter2.Lang;
using DaysCounter2.Utils;

internal static class LanguageChecks
{
    public static void Run()
    {
        var ids = LanguageManager.languages.Select(language => language.id).ToArray();
        if (!ids.Take(2).SequenceEqual(["", "zh-CN"]) ||
            ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Length ||
            !ids.Skip(2).SequenceEqual(ids.Skip(2).Order(StringComparer.Ordinal)))
            throw new InvalidOperationException("Keep English and Simplified Chinese first, then sort unique locale codes.");

        var english = Read(CultureInfo.InvariantCulture);
        foreach (var language in LanguageManager.languages)
        {
            var culture = CultureInfo.GetCultureInfo(language.id);
            if (culture.TextInfo.IsRightToLeft != (language.flowDirection == FlowDirection.RightToLeft))
                throw new InvalidOperationException($"Wrong text direction for {language.name}.");

            var strings = Read(culture);
            if (strings.Count != english.Count)
                throw new InvalidOperationException($"Unexpected resource count for {language.name}.");
            foreach (var (key, source) in english)
            {
                if (!strings.TryGetValue(key, out var text) || string.IsNullOrWhiteSpace(text) ||
                    !Arguments(source).SequenceEqual(Arguments(text)))
                    throw new InvalidOperationException($"Missing or invalid resource {language.name}/{key}.");
                if (key.EndsWith("_position", StringComparison.Ordinal) && text is not ("before" or "after"))
                    throw new InvalidOperationException($"Invalid timer order {language.name}/{key}.");
                if (key.StartsWith("calendar_months_", StringComparison.Ordinal))
                {
                    // Also validate fallback tables on machines where ICU supplies all the names.
                    var months = text.Split('|');
                    int expectedCount = key switch
                    {
                        "calendar_months_hebrew" => 14,
                        "calendar_months_ethiopian" or "calendar_months_ethiopian_short" => 13,
                        _ => 12
                    };
                    if (months.Length != expectedCount || months.Any(string.IsNullOrWhiteSpace) ||
                        months.Distinct().Count() != expectedCount)
                        throw new InvalidOperationException($"Invalid month names for {language.name}/{key}.");
                }
            }

            if (strings["calendar_heavenly_stems"].Split('|').Distinct().Count() != 10 ||
                strings["calendar_earthly_branches"].Split('|').Distinct().Count() != 12)
                throw new InvalidOperationException($"Invalid stems or branches for {language.name}.");

            var settings = new SettingsManager { dateTimeFormat = "yyyy-MM-dd HH':'mm':'ss" };
            string expected = language.id switch
            {
                "ar" => "٢٠٢٦-١٢-١٠ ٠٣:٤٥:٠٦",
                "fa-IR" => "۲۰۲۶-۱۲-۱۰ ۰۳:۴۵:۰۶",
                _ => "2026-12-10 03:45:06",
            };
            if (EventPresentation.FormatDateTime(new DateTime(2026, 12, 10, 3, 45, 6), culture, "!", settings) != expected)
                throw new InvalidOperationException($"Language {language.name} changed the default calendar.");
            CheckCalendarDates(culture);
        }

        foreach (var id in new[] { "", "de-DE", "fr-FR", "pt-BR" })
        {
            var culture = CultureInfo.GetCultureInfo(id);
            var day = Read(culture)["ui_event_detail_day"];
            var forms = day.Split('|');
            if (EventPresentation.SelectUnit(day, 0, culture) != forms[id is "fr-FR" or "pt-BR" ? 0 : 1] ||
                EventPresentation.SelectUnit(day, 1, culture) != forms[0] ||
                EventPresentation.SelectUnit(day, 2, culture) != forms[1])
                throw new InvalidOperationException($"Incorrect countdown units for {id}.");
        }
        foreach (var id in new[] { "pl-PL", "uk-UA", "ru" })
        {
            var culture = CultureInfo.GetCultureInfo(id);
            string hour = Read(culture)["ui_event_detail_hour"];
            string[] forms = hour.Split('|');
            foreach (var (amount, index) in new[] { (0, 2), (1, 0), (2, 1), (5, 2), (11, 2), (12, 2),
                (21, id == "pl-PL" ? 2 : 0), (22, 1), (112, 2) })
                if (forms.Length != 3 || EventPresentation.SelectUnit(hour, amount, culture) != forms[index])
                    throw new InvalidOperationException($"Incorrect form for {amount} hours in {id}.");
        }
        foreach (var id in new[] { "hi-IN", "am-ET" })
        {
            var culture = CultureInfo.GetCultureInfo(id);
            var units = Read(culture)["ui_event_detail_hour"];
            var forms = units.Split('|');
            if (forms.Length != 2 || EventPresentation.SelectUnit(units, 0, culture) != forms[0] ||
                EventPresentation.SelectUnit(units, 1, culture) != forms[0] ||
                EventPresentation.SelectUnit(units, 2, culture) != forms[1])
                throw new InvalidOperationException($"Incorrect countdown units for {id}.");
        }
        CheckDigits("ar", "٠١٢٣٤٥٦٧٨٩", "١٠٠٠٫٠");
        CheckDigits("ar-SA", "٠١٢٣٤٥٦٧٨٩", "١٠٠٠٫٠");
        CheckDigits("fa-IR", "۰۱۲۳۴۵۶۷۸۹", "۱۰۰۰٫۰");
        CheckTimeZones();
        Console.WriteLine($"Checked {ids.Length} languages with {english.Count} strings each.");
    }

    private static void CheckTimeZones()
    {
        var previous = Resources.Culture;
        try
        {
            Resources.Culture = CultureInfo.GetCultureInfo("zh-CN");
            var zones = TimeZoneManager.timeZoneData;
            var offsets = zones.Select(zone => zone.delta);
            if (!offsets.SequenceEqual(offsets.Distinct().Order()))
                throw new InvalidOperationException("Time zone offsets must be unique and sorted.");

            int[] historical = [-640, -630, -510, -270, -225, -90, 450, 510, 585, 690, 750];
            var marked = zones.Where(zone => zone.description.StartsWith("曾用时区：", StringComparison.Ordinal));
            if (!marked.Select(zone => zone.delta).SequenceEqual(historical))
                throw new InvalidOperationException("Only historical offsets should carry the former time zone label.");
        }
        finally { Resources.Culture = previous; }
    }

    private static void CheckCalendarDates(CultureInfo culture)
    {
        var sample = new DateTime(2026, 12, 16, 11, 45, 14);
        var original = culture.DateTimeFormat.Calendar;
        var settings = new SettingsManager();
        foreach (var kind in Enum.GetValues<DisplayCalendarTypes>())
        {
            settings.dateTimeCalendar = (byte)kind;
            settings.dateTimeFormat = "F";
            string expected = EventPresentation.FormatDateTime(sample, culture, "!", settings);
            if (DateTimeFormatPreview.Format(sample, culture, kind, "F") != expected ||
                DateTimeFormatPreview.Format(sample, culture, kind, "yyyy '") != null ||
                DateTimeFormatPreview.Format(sample, culture, kind, " ") != null)
                throw new InvalidOperationException($"Invalid date preview for {culture.Name}/{kind}.");
        }
        string Format(DateTime date, string pattern)
        {
            settings.dateTimeFormat = pattern;
            string result = EventPresentation.FormatDateTime(date, culture, "!", settings);
            if (settings.dateTimeFormat != pattern) throw new InvalidOperationException($"Pattern changed: {pattern}");
            return result;
        }

        foreach (var (kind, date, namedDate) in new[]
        {
            (DisplayCalendarTypes.UmmAlQura, "1448年7月7日", "1448年赖哲卜月7日"),
            (DisplayCalendarTypes.Persian, "1405年9月25日", "1405年阿扎尔月25日"),
            (DisplayCalendarTypes.Hebrew, "5787年4月6日", "5787年提别月6日")
        })
        {
            settings.dateTimeCalendar = (byte)kind;
            const string pattern = "yyyy年M月d日 dddd HH':'mm':'ss";
            var expected = DisplayNumbers.Format($"{date} {culture.DateTimeFormat.GetDayName(sample.DayOfWeek)} 11:45:14", culture);
            if (kind == DisplayCalendarTypes.Hebrew && culture.Name == "he-IL")
            {
                var hebrew = (CultureInfo)culture.Clone();
                hebrew.DateTimeFormat.Calendar = new HebrewCalendar();
                expected = sample.ToString(pattern, hebrew);
            }
            string actual = Format(sample, pattern);
            if (actual != expected)
                throw new InvalidOperationException($"{culture.Name}/{kind}: expected {expected}, got {actual}");
            foreach (char standard in "dDfFgGmMoOrRstTuUyY")
            {
                string formatted = Format(sample, standard.ToString());
                if (formatted == "!" || string.IsNullOrWhiteSpace(formatted))
                    throw new InvalidOperationException($"Invalid {standard} output for {culture.Name}/{kind}.");
            }
            if (culture.Name == "zh-CN")
            {
                string full = Format(sample, "F");
                if (!full.Contains(namedDate) || !full.Contains("星期三") || !full.Contains("11:45:14") || full.Contains("上午"))
                    throw new InvalidOperationException($"Wrong Chinese full date for {kind}: {full}");
            }
            if (Format(sample, "yyyy MMMM d") == "!" || !ReferenceEquals(culture.DateTimeFormat.Calendar, original))
                throw new InvalidOperationException($"Calendar format failed or changed the UI culture: {culture.Name}/{kind}");
        }

        if (culture.Name != "zh-CN") return;
        if (Format(sample, @"'yyyy' \M %d yyyy-MM-dd") != "yyyy M 6 5787-04-06" ||
            Format(sample, "D").Any(c => c is >= '\u0590' and <= '\u05ff'))
            throw new InvalidOperationException("Hebrew date lost literals or used Hebrew numerals in Chinese.");
        foreach (var (calendar, kind) in new (Calendar, DisplayCalendarTypes)[]
        {
            (new HebrewCalendar(), DisplayCalendarTypes.Hebrew),
            (new UmAlQuraCalendar(), DisplayCalendarTypes.UmmAlQura),
            (new PersianCalendar(), DisplayCalendarTypes.Persian)
        })
        {
            settings.dateTimeCalendar = (byte)kind;
            var min = calendar.MinSupportedDateTime;
            var max = calendar.MaxSupportedDateTime;
            if (Format(min, "yyyy-MM-dd") == "!" || Format(max, "yyyy-MM-dd") == "!" ||
                Format(min.AddTicks(-1), "yyyy-MM-dd") == "!" ||
                max < DateTime.MaxValue && Format(max.AddTicks(1), "yyyy-MM-dd") == "!")
                throw new InvalidOperationException($"Unexpected date range for {kind}.");
        }
    }

    private static void CheckDigits(string id, string digits, string thousand)
    {
        var culture = CultureInfo.GetCultureInfo(id);
        var previous = Resources.Culture;
        try
        {
            Resources.Culture = culture;
            string export = DisplayNumbers.Counts(Resources.ui_export_number, 2);
            string warning = DisplayNumbers.Counts(Resources.ui_import_warn, 23, 45);
            var zone = TimeZoneManager.timeZoneData.Single(item => item.delta == 480);
            if (!export.Contains(digits[2]) || !warning.Contains(digits[2..4]) || !warning.Contains(digits[4..6]) ||
                zone.DisplayName != $"UTC+{digits[0]}{digits[8]}:{digits[0]}{digits[0]}" ||
                zone.description != Resources.timeZone_pos0800 ||
                !WorkspaceText.Get("DeleteWorkspace", "Project 42").Contains("Project 42"))
                throw new InvalidOperationException($"Incorrect counts, time zone or name for {id}.");
        }
        finally { Resources.Culture = previous; }
        if (DisplayNumbers.Format("0123456789", culture) != digits)
            throw new InvalidOperationException($"Incorrect digits for {id}.");
        foreach (long delta in new[] { 0, 93784, -93784 })
        {
            string actual = EventPresentation.FormatTimer(delta, culture);
            string numbers = new(actual.Where(char.IsDigit).ToArray());
            if (numbers != (delta == 0 ? new string(digits[0], 4) : digits[1..5]))
                throw new InvalidOperationException($"Incorrect timer for {id}: {actual}");
        }

        var converter = DisplayNumbers.InputConverter(culture, "0.0")!;
        if (!thousand.Equals(converter.ConvertBack(1000m, typeof(string), null, culture)))
            throw new InvalidOperationException($"Incorrect gradient value for {id}.");
        foreach (string input in new[] { "12.5", "١٢٫٥", "۱۲٫۵", "1۲.٥" })
            if (!12.5m.Equals(converter.Convert(input, typeof(decimal?), null, culture)))
                throw new InvalidOperationException($"Could not parse {input} for {id}.");
        var integer = DisplayNumbers.InputConverter(culture, "00")!;
        if (!digits[0..2].Equals(integer.ConvertBack(1m, typeof(string), null, culture)) ||
            !(-123m).Equals(integer.Convert("−١۲3", typeof(decimal?), null, culture)))
            throw new InvalidOperationException($"Integer conversion failed for {id}.");
    }

    private static IEnumerable<string> Arguments(string format)
    {
        CompositeFormat.Parse(format);
        return Regex.Matches(format, @"\{(\d+)").Select(match => match.Groups[1].Value).Order();
    }

    private static Dictionary<string, string> Read(CultureInfo culture)
    {
        // Disallow fallback so a missing translation cannot silently pass as English.
        var resources = Resources.ResourceManager.GetResourceSet(culture, true, false)
            ?? throw new InvalidOperationException($"Missing resources for {culture.Name}.");
        return resources.Cast<DictionaryEntry>().ToDictionary(item => (string)item.Key, item => (string)item.Value!);
    }
}
