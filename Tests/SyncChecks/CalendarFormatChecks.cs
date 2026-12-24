using System.Globalization;
using DaysCounter2.Utils;
using DaysCounter2.Utils.ChineseLunisolar;
using DaysCounter2.Utils.Hebrew;
using DaysCounter2.Utils.Persian;
using DaysCounter2.Utils.UmmAlQura;

internal static class CalendarFormatChecks
{
    private static readonly CultureInfo English = CultureInfo.InvariantCulture;
    private static readonly CultureInfo Chinese = CultureInfo.GetCultureInfo("zh-CN");

    private static void Equal(string expected, string actual)
    {
        if (actual != expected) throw new InvalidOperationException($"Expected [{expected}], got [{actual}].");
    }

    private static void CheckLunisolarNames()
    {
        const string pattern = "C CC CCC CCCC";
        const DisplayCalendarTypes kind = DisplayCalendarTypes.ChineseLunisolar;
        var start = new DateTime(2026, 2, 17, 13, 5, 9);
        var date = new LunisolarDateTime(2026, 1, 1, 13, 5, 9, 480);
        var zh = CalendarDateFormatter.For(Chinese, kind);
        Equal("丙 午 丙午 丙午马", date.ToString(pattern, Chinese));
        Equal("丙 午 丙午 丙午马", zh.Format(start, pattern));
        Equal("乙巳蛇", zh.Format(start.AddDays(-1), "CCCC"));
        Equal("2025年（乙巳）腊月廿九 星期一 13:05:09", zh.Format(start.AddDays(-1), "F"));
        Equal("丙午马", DateTimeFormatPreview.Format(start, Chinese, kind, "CCCC")!);
        Equal("丙", date.ToString("C", Chinese));
        Equal("丙", date.ToString("%C", Chinese));
        Equal("初一", date.ToString("%D", Chinese));
        Equal("正月初一", date.ToString("MMMDD", Chinese));
        Equal("2026年（丙午）正月初一 星期二 13:05:09", date.ToString("F", Chinese));
        Equal("2026 丙午马 2026", date.ToString("YYYY CCCC yyyy", Chinese));
        Equal("CCCC D C D", date.ToString(@"'CCCC' ""D"" \C \D", Chinese));
        Equal("庚申猴", new LunisolarDateTime(0, 1, 1).ToString("CCCC", Chinese));
        Equal("正月 正月", date.ToString("MMM MMMM月", Chinese));
        Equal("冬月", new LunisolarDateTime(2026, 11, 1).ToString("MMM", Chinese));
        Equal("腊月", new LunisolarDateTime(2026, 12, 1).ToString("MMMM", Chinese));
        Equal("闰二月初一", zh.Format(new DateTime(2023, 3, 22), "MMMDD"));
        Equal("閏二月初一", new LunisolarDateTime(2023, 0, 1).ToString("MMMMDD", CultureInfo.GetCultureInfo("zh-TW")));
        Equal("丙午馬", date.ToString("CCCC", CultureInfo.GetCultureInfo("zh-HK")));
        Equal("丙午馬 正月初一", date.ToString("CCCC MMMDD", CultureInfo.GetCultureInfo("ja")));
        Equal("병오 말 정월 초하루", date.ToString("CCCC MMM DD", CultureInfo.GetCultureInfo("ko")));
        Equal("Bing Wu Bing-Wu Bing-Wu Horse", date.ToString(pattern, English));

        string[] days = ("初一 初二 初三 初四 初五 初六 初七 初八 初九 初十 十一 十二 十三 十四 十五 " +
            "十六 十七 十八 十九 二十 廿一 廿二 廿三 廿四 廿五 廿六 廿七 廿八 廿九 三十").Split(' ');
        int month = Enumerable.Range(1, 12).First(m => LunisolarDateTime.GetDayCountOfMonth(2026, m) == 30);
        for (int day = 1; day <= 30; day++)
        {
            var lunar = new LunisolarDateTime(2026, month, day);
            Equal(days[day - 1], lunar.ToString("%D", Chinese));
            Equal(days[day - 1], lunar.ToString("DD", Chinese));
            Equal($"{day} {day:00}", lunar.ToString("d dd", Chinese));
        }
        foreach (var item in LanguageManager.languages)
        {
            var ui = CultureInfo.GetCultureInfo(item.id);
            var formatter = CalendarDateFormatter.For(ui, kind);
            Equal(date.ToString("F", ui), formatter.Format(start, "F"));
            if (ui.TwoLetterISOLanguageName is not ("zh" or "ja" or "ko"))
            {
                Equal(formatter.Format(start, "d dd"), formatter.Format(start, "D DD"));
                if (ui.Calendar is GregorianCalendar)
                    Equal(formatter.Format(start, ui.DateTimeFormat.FullDateTimePattern), formatter.Format(start, "F"));
            }
            else
            {
                string datePart = ui.TwoLetterISOLanguageName == "ko" ? "yyyy년(CCC) MMM DD" : "yyyy年（CCC）MMMDD";
                if (!formatter.Format(start, "F").StartsWith(formatter.Format(start, datePart), StringComparison.Ordinal))
                    throw new InvalidOperationException("Missing lunar date names in " + item.id);
            }
            string[] zodiac = DaysCounter2.Lang.Resources.ResourceManager.GetString("calendar_zodiac_animals", ui)!.Split('|');
            if (zodiac.Distinct().Count() != 12 || zodiac.Length != 12 ||
                !formatter.Format(start, "CCCC").EndsWith(zodiac[6], StringComparison.Ordinal))
                throw new InvalidOperationException("Bad animal name in " + item.id);

            foreach (var other in Enum.GetValues<DisplayCalendarTypes>().Where(k => k != kind))
            {
                var display = CalendarDateFormatter.For(ui, other);
                Equal("", display.Format(start, "C"));
                Equal("", display.Format(start, "CC"));
                Equal("", display.Format(start, "CCC"));
                Equal("", display.Format(start, "CCCC"));
                Equal("[]", display.Format(start, "[CCCC]"));
                Equal(display.Format(start, "d dd"), display.Format(start, "D DD"));
                Equal(display.Format(start, "%d"), display.Format(start, "%D"));
                Equal(display.Format(start, "dd MMMM"), display.Format(start, "DD MMMM"));
                Equal(display.Format(start, "d MMMM"), display.Format(start, "%D MMMM"));
                Equal(display.Format(start, "dd") + display.Format(start, "dddd"), display.Format(start, "DDdddd"));
            }
        }
        Equal("", new MyDateTime(-1045, 1, 1).ToString("CCCC", Chinese));
        Equal("1 01", new PersianDateTime(-1, 1, 1).ToString("D DD", English));
        Equal("1 01", new HebrewDateTime(13760, 1, 1).ToString("D DD", English));
        var he = CultureInfo.GetCultureInfo("he-IL");
        var adar1 = new HebrewDateTime(5784, 6, 1);
        var adar2 = new HebrewDateTime(5784, 7, 1);
        Equal(adar1.ToString("d dd", he), adar1.ToString("D DD", he));
        if (adar1.ToString("MMMM", he) == adar2.ToString("MMMM", he))
            throw new InvalidOperationException("Hebrew leap months need distinct names.");
        Console.WriteLine("PASS lunar month and day names, 60-year cycle, zodiac and non-lunar fallbacks");
    }

    private static void CheckEras()
    {
        var sample = new DateTime(2026, 12, 24, 17, 17, 19);
        foreach (var language in LanguageManager.languages)
        {
            var ui = CultureInfo.GetCultureInfo(language.id);
            string Text(string key) => DaysCounter2.Lang.Resources.ResourceManager.GetString("calendar_era_" + key, ui)!;
            foreach (var (kind, era, before, firstYear, yearZero) in
                new (DisplayCalendarTypes, string, string, IFormattable, IFormattable)[]
                {
                    (DisplayCalendarTypes.UmmAlQura, "ah", "bh", new UmmAlQuraDateTime(1, 1, 1), new UmmAlQuraDateTime(0, 1, 1)),
                    (DisplayCalendarTypes.Persian, "sh", "bh", new PersianDateTime(1, 1, 1), new PersianDateTime(0, 1, 1)),
                    (DisplayCalendarTypes.Hebrew, "am", "before_am", new HebrewDateTime(1, 1, 1), new HebrewDateTime(0, 1, 1))
                })
            {
                var display = CalendarDateFormatter.For(ui, kind);
                string Format(string pattern) => display.Format(sample, pattern);
                Equal(Text(era), Format("gg"));
                Equal(Text(era), Format("%g"));
                Equal(Text(era) + " " + Format("YYYY"), Format("g YYYY"));
                Equal(Format("d") + " " + Format("t"), Format("g"));
                Equal("gg g " + Text(era), Format(@"'gg' \g gg"));
                Equal(Text(era), firstYear.ToString("gg", ui));
                Equal(Text(before), yearZero.ToString("gg", ui));
                Equal(Text(era), DateTimeFormatPreview.Format(sample, ui, kind, "gg")!);
                var settings = new SettingsManager { dateTimeCalendar = (byte)kind, dateTimeFormat = "gg" };
                Equal(Text(era), EventPresentation.FormatDateTime(sample, ui, "!", settings));
            }
        }
        Equal("徙志后 1448", CalendarDateFormatter.For(Chinese, DisplayCalendarTypes.UmmAlQura).Format(sample, "gg YYYY"));
        foreach (var locale in new[] { "zh-CN", "zh-HK", "zh-TW" })
        {
            var ui = CultureInfo.GetCultureInfo(locale);
            string creation = locale == "zh-CN" ? "创世" : "創世";
            string suffix = locale == "zh-CN" ? "后" : "後";
            Equal(creation + "前 1 年", new HebrewDateTime(0, 1, 1).ToString("gg Y 年", ui));
            Equal(creation + suffix + " 1 年", new HebrewDateTime(1, 1, 1).ToString("gg Y 年", ui));
            Equal(creation + suffix, CalendarDateFormatter.For(ui, DisplayCalendarTypes.Hebrew).Format(sample, "%g"));
            string after = "徙志" + suffix;
            foreach (IFormattable date in new IFormattable[] { new UmmAlQuraDateTime(0, 1, 1), new PersianDateTime(0, 1, 1) })
                Equal("徙志前 1 年", date.ToString("gg Y 年", ui));
            foreach (IFormattable date in new IFormattable[] { new UmmAlQuraDateTime(1, 1, 1), new PersianDateTime(1, 1, 1) })
                Equal(after + " 1 年", date.ToString("gg Y 年", ui));
        }
        Equal("A.M.", new HebrewDateTime(5787, 1, 1).ToString("gg", English));
        Equal("A.H.", new UmmAlQuraDateTime(1448, 1, 1).ToString("gg", English));
        Console.WriteLine("PASS localized g and gg, single-letter standard g, escaped fields and year-zero boundaries");
    }

    private static void CheckFormatGuide()
    {
        var sample = new DateTime(2026, 9, 25, 18, 37, 46, 120, DateTimeKind.Local).AddTicks(1234);
        foreach (var language in LanguageManager.languages)
        {
            var culture = CultureInfo.GetCultureInfo(language.id);
            foreach (var calendar in Enum.GetValues<DisplayCalendarTypes>())
            {
                var guide = new DateTimeFormatGuide(culture, calendar, sample);
                Equal(DisplayNumbers.Format(sample.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", English), culture), guide.Reference);
                if (guide.Sections.Count != 4 || guide.Sections.Any(s => string.IsNullOrWhiteSpace(s.Title) ||
                    string.IsNullOrWhiteSpace(s.Note) || s.Rows.Count == 0))
                    throw new InvalidOperationException($"Missing guide section {language.id}/{calendar}.");
                var standard = guide.Sections[0].Rows;
                var fields = guide.Sections[1].Rows;
                foreach (char letter in "dDfFgGmMoOrRstTuUyY")
                    if (!standard.Any(row => row.Pattern == letter.ToString() || row.Aliases.Contains(letter.ToString())))
                        throw new InvalidOperationException($"Missing standard format {letter}.");
                foreach (string pattern in new[] { "%M", "%d", "%D", "DD", "%y", "%Y", "yyyy", "YYYY", "MMMM", "C" })
                    if (!fields.Any(row => row.Pattern == pattern))
                        throw new InvalidOperationException($"Missing custom field {pattern}.");

                foreach (var row in guide.Sections.Take(3).SelectMany(section => section.Rows))
                {
                    if (string.IsNullOrWhiteSpace(row.Description))
                        throw new InvalidOperationException($"Missing description {language.id}/{calendar}/{row.Pattern}.");
                    foreach (string format in row.Aliases.Prepend(row.Pattern))
                    {
                        string? preview = DateTimeFormatPreview.Format(sample, culture, calendar, format);
                        if (preview != row.Example)
                            throw new InvalidOperationException($"Guide mismatch {language.id}/{calendar}/{format} [{preview}] vs [{row.Example}].");
                    }
                }
                if (language.id != "zh-CN") continue;
                var patterns = guide.Sections[^1].Rows;
                string era = calendar switch
                {
                    DisplayCalendarTypes.Hebrew => "创世前",
                    DisplayCalendarTypes.Persian or DisplayCalendarTypes.UmmAlQura => "徙志前",
                    _ => "公元前"
                };
                if (!patterns.Any(row => row.Example.Contains(era)))
                    throw new InvalidOperationException("Missing before-era example for " + calendar);
                if (calendar == DisplayCalendarTypes.ChineseLunisolar)
                {
                    Equal("十五", fields.Single(r => r.Pattern == "%D").Example);
                    Equal("丙午马", fields.Single(r => r.Pattern == "CCCC").Example);
                    Equal("闰二月初一", patterns.Single(r => r.Pattern == "MMMDD").Example);
                }
            }
        }
        Console.WriteLine("PASS localized date guide, standard and custom specifiers, calendar-specific examples and aliases");
    }

    internal static void Run()
    {
        CheckLunisolarNames();
        CheckEras();
        CheckFormatGuide();
        int[] ids = [0, 4, 1, 2, 3];
        for (int i = 0; i < ids.Length; i++)
        {
            var kind = DisplayCalendars.FromIndex(i);
            var settingsForCalendar = new SettingsManager { dateTimeCalendar = (byte)ids[i] };
            if ((int)kind != ids[i] || DisplayCalendars.IndexOf(kind) != i ||
                settingsForCalendar.NewEventCalendar != (CalendarTypes)i ||
                kind.ToString() != ((CalendarTypes)i).ToString())
                throw new InvalidOperationException("The settings calendar no longer matches the event editor.");
        }

        if (new SettingsManager { dateTimeCalendar = byte.MaxValue }.NewEventCalendar != CalendarTypes.Gregorian)
            throw new InvalidOperationException("Unknown display calendars must fall back to Gregorian.");

        var ancient = new MyDateTime(-1045, 3, 1, 13, 5, 9, 345);
        Equal("-1045 1046 公元前1046年", ancient.ToString("yyyy YYYY ggYYYY年", Chinese));
        Equal("0000 0001 BC 1", new MyDateTime(0, 1, 1).ToString("yyyy YYYY gg %Y", English));
        Equal("-1045", string.Format(English, "{0:yyyy}", ancient));
        Equal("13:05:09.000 +5 +05 +05:45 +05:45", ancient.ToString("HH:mm:ss.fff z zz zzz K", English));
        Equal("YYYY Y yyyy M 1046", ancient.ToString(@"'YYYY' \Y ""yyyy"" \M %Y", English));
        Equal("1500-02-29", new MyDateTime(1500, 2, 29).ToString("yyyy-MM-dd", English));
        Equal("Thursday", new MyDateTime(1582, 10, 4).ToString("dddd", English));
        Equal("Friday", new MyDateTime(1582, 10, 15).ToString("dddd", English));
        Equal("10000-01-01T00:01:02.0000000+05:45", new MyDateTime(10000, 1, 1, 0, 1, 2, 345).ToString("O", English));
        Equal("9999-12-31 18:16:02Z", new MyDateTime(10000, 1, 1, 0, 1, 2, 345).ToString("u", English));
        Equal("1582-10-04 23:00:00Z", new MyDateTime(1582, 10, 15, timeZoneDelta: 60).ToString("u", English));
        Equal("B.H. 1", new UmmAlQuraDateTime(0, 1, 1).ToString("gg %Y", English));
        Equal("徙志前1年", new UmmAlQuraDateTime(0, 1, 1).ToString("ggY年", Chinese));
        Equal("徙志前2年", new PersianDateTime(-1, 1, 1).ToString("ggY年", Chinese));
        Equal("创世前1年", new HebrewDateTime(0, 1, 1).ToString("ggY年", Chinese));

        var previous = DaysCounter2.Lang.Resources.Culture;
        try
        {
            DaysCounter2.Lang.Resources.Culture = Chinese;
            Equal("（闰年，创世前 1）", EventDateFields.YearSuffix(CalendarTypes.Hebrew, 0));
            Equal("（平年，创世前 2）", EventDateFields.YearSuffix(CalendarTypes.Hebrew, -1));
            Equal("（平年）", EventDateFields.YearSuffix(CalendarTypes.Hebrew, 1));
            Equal("（徙志前 1）", EventDateFields.YearSuffix(CalendarTypes.Persian, 0));
            Equal("（丙午）", EventDateFields.YearSuffix(CalendarTypes.ChineseLunisolar, 2026));
            Equal("（庚申，公元前 1）", EventDateFields.YearSuffix(CalendarTypes.ChineseLunisolar, 0));
            Equal("（乙未，公元前 1046）", EventDateFields.YearSuffix(CalendarTypes.ChineseLunisolar, -1045));
            Equal("", EventDateFields.YearSuffix(CalendarTypes.Gregorian, 2026));
            Equal("（公元前 1）", EventDateFields.YearSuffix(CalendarTypes.Gregorian, 0));
            var cycle = Enumerable.Range(1984, 60).Select(year =>
                EventDateFields.YearSuffix(CalendarTypes.ChineseLunisolar, year)).ToArray();
            if (cycle.Distinct().Count() != 60) throw new InvalidOperationException("Incomplete sexagenary cycle.");
            for (int i = 0; i < cycle.Length; i++)
                Equal(cycle[i], EventDateFields.YearSuffix(CalendarTypes.ChineseLunisolar, 2044 + i));
            foreach (var (day, name) in new[] { (16, "（乙巳）"), (17, "（丙午）") })
            {
                var fields = EventDateFields.FromDate(new MyDateTime(2026, 2, day), CalendarTypes.ChineseLunisolar);
                Equal(name, EventDateFields.YearSuffix(CalendarTypes.ChineseLunisolar, fields.Year));
            }
            foreach (var (id, name) in new[] { ("ja", "（丙午）"), ("ko", " (병오)"), ("", " (Bing-Wu)") })
            {
                DaysCounter2.Lang.Resources.Culture = CultureInfo.GetCultureInfo(id);
                Equal(name, EventDateFields.YearSuffix(CalendarTypes.ChineseLunisolar, 2026));
            }
        }
        finally { DaysCounter2.Lang.Resources.Culture = previous; }

        var leap = new LunisolarDateTime(2023, 0, 1, 13, 5, 9, 480);
        Equal("2023年闰2月1日 星期三", leap.ToString("yyyy年M月d日 dddd", Chinese));
        Equal("闰02 闰二月", leap.ToString("MM MMMM", Chinese));
        Equal("2月", new LunisolarDateTime(2023, 2, 1).ToString("M月", Chinese));
        Equal("閏二月", leap.ToString("MMMM", CultureInfo.GetCultureInfo("zh-TW")));
        Equal("Leap 2", leap.ToString("%M", English));
        Equal("M M 13:05:09", leap.ToString(@"'M' \M HH:mm:ss.FFF", English));
        Equal("2023-03-22T13:05:09", leap.ToString("s", English));
        Equal("2023年闰2月1日", DateTimeFormatPreview.Format(new DateTime(2023, 3, 22), Chinese,
            DisplayCalendarTypes.ChineseLunisolar, "yyyy年M月d日")!);
        Equal("2023 2023", DateTimeFormatPreview.Format(new DateTime(2023, 3, 22), Chinese,
            DisplayCalendarTypes.Gregorian, "yyyy YYYY")!);

        var sample = new DateTimeOffset(2026, 12, 16, 13, 5, 9, TimeSpan.FromMinutes(-210));
        var civil = new MyDateTime(sample);
        var localSample = sample.LocalDateTime;
        foreach (string format in new[] { "u", "R" })
            foreach (var calendar in Enum.GetValues<DisplayCalendarTypes>())
                Equal(sample.ToString(format, English), CalendarDateFormatter.For(English, calendar).Format(localSample, format));
        var hebrewCulture = CultureInfo.GetCultureInfo("he-IL");
        var hebrew = HebrewDateTime.FromJulianDay(civil.GetJulianDay(), -210);
        Equal(CalendarDateFormatter.For(hebrewCulture, DisplayCalendarTypes.Hebrew).Format(sample.DateTime, "F"),
            hebrew.ToString("F", hebrewCulture));
        var custom = (DateTimeFormatInfo)English.DateTimeFormat.Clone();
        custom.DateSeparator = "|";
        custom.TimeSeparator = ".";
        Equal("2026|12|16 13.05", civil.ToString("yyyy/MM/dd HH:mm", custom));
        foreach (var language in LanguageManager.languages)
        {
            var culture = CultureInfo.GetCultureInfo(language.id);
            foreach (string pattern in new[] { "d", "D", "f", "F", "g", "G", "M", "Y", "t", "T",
                "yyyy MMMM dd ddd HH:mm:ss.FFF tt", "yyyy-MM-dd hh:mm:ss.fff zzz K" })
            {
                if (culture.Calendar is GregorianCalendar)
                    Equal(DisplayNumbers.Format(sample.ToString(pattern, culture), culture), civil.ToString(pattern, culture));
            }
            foreach (IFormattable value in new IFormattable[] { ancient, leap, new MyDateTime(12345, 3, 9),
                new PersianDateTime(-12, 2, 3), new HebrewDateTime(13760, 1, 1), new UmmAlQuraDateTime(-2, 4, 1) })
            {
                foreach (char specifier in "dDfFgGmMoOrRstTuUyY")
                    if (string.IsNullOrWhiteSpace(value.ToString(specifier.ToString(), culture)))
                        throw new InvalidOperationException($"Empty {language.id} {specifier} for {value.GetType().Name}.");
            }
        }

        var settings = new SettingsManager { dateTimeFormat = "yyyy-MM-dd HH:mm:ss" };
        int local = (int)TimeZoneInfo.Local.BaseUtcOffset.TotalMinutes;
        foreach (var year in new[] { -4712, -1045, 0, 1, 10000, 12345 })
        {
            var date = new MyDateTime(year, 1, 1, 12, 34, 56, local);
            foreach (var kind in Enum.GetValues<DisplayCalendarTypes>())
            {
                settings.dateTimeCalendar = (byte)kind;
                string text = EventPresentation.GetDestinationText(date.GetJulianSecond(), English, "!", settings);
                if (!text.EndsWith("12:34:56", StringComparison.Ordinal)) throw new InvalidOperationException($"{year}/{kind}: {text}");
                if (kind == DisplayCalendarTypes.Gregorian) Equal(date.ToString(settings.dateTimeFormat, English), text);
            }
        }
        foreach (int year in new[] { -4712, 7272, 9999 })
        {
            var date = new MyDateTime(year, 1, 1, timeZoneDelta: 480);
            foreach (var kind in Enum.GetValues<CalendarTypes>())
            {
                var (y, m, d) = EventDateFields.FromDate(date, kind);
                var roundTrip = EventDateFields.ToDate(kind, y, m, d, 0, 0, 0, 480);
                if (roundTrip?.GetJulianSecond() != date.GetJulianSecond())
                    throw new InvalidOperationException($"Failed editor round trip: {year} / {kind}.");
            }
        }
        Console.WriteLine("PASS signed years, era years, leap months, five calendar formats, local offsets and extended ranges");
    }
}
