using System.Globalization;
using DaysCounter2.Utils;
using DaysCounter2.Utils.ChineseLunisolar;
using DaysCounter2.Utils.Ethiopian;
using DaysCounter2.Utils.Hebrew;
using DaysCounter2.Utils.IndianNational;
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
        Equal("2026年（丙午）正月初一 星期二", date.ToString("D", Chinese));
        Equal("2026年（丙午）正月初一 星期二 13:05", date.ToString("f", Chinese));
        Equal("2026年（丙午）正月初一 星期二 13:05:09", date.ToString("F", Chinese));
        Equal("2026 丙午马 2026", date.ToString("YYYY CCCC yyyy", Chinese));
        Equal("CCCC D C D", date.ToString(@"'CCCC' ""D"" \C \D", Chinese));
        Equal("庚申猴", new LunisolarDateTime(0, 1, 1).ToString("CCCC", Chinese));
        Equal("正月 正月", date.ToString("MMM MMMM月", Chinese));
        Equal("冬月", new LunisolarDateTime(2026, 11, 1).ToString("MMM", Chinese));
        Equal("腊月", new LunisolarDateTime(2026, 12, 1).ToString("MMMM", Chinese));
        Equal("闰二月初一", zh.Format(new DateTime(2023, 3, 22), "MMMDD"));
        Equal("闰二月初一", zh.Format(new DateTime(2023, 3, 22), "M"));
        Equal("2023年（癸卯）闰二月", zh.Format(new DateTime(2023, 3, 22), "Y"));
        Equal("閏二月初一", new LunisolarDateTime(2023, 0, 1).ToString("MMMMDD", CultureInfo.GetCultureInfo("zh-TW")));
        Equal("丙午馬", date.ToString("CCCC", CultureInfo.GetCultureInfo("zh-HK")));
        Equal("丙午馬", date.ToString("CCCC", CultureInfo.GetCultureInfo("zh-Hant")));
        Equal("丙午马", date.ToString("CCCC", CultureInfo.GetCultureInfo("zh-SG")));
        Equal("Bính Ngọ", date.ToString("CCC", CultureInfo.GetCultureInfo("vi")));
        Equal("丙午馬 正月初一", date.ToString("CCCC MMMDD", CultureInfo.GetCultureInfo("ja")));
        Equal("병오 말 정월 초하루", date.ToString("CCCC MMM DD", CultureInfo.GetCultureInfo("ko")));
        Equal("Bing Wu Bing-Wu Bing-Wu Horse", date.ToString(pattern, English));
        foreach (var (id, fields) in new (string, string)[]
        {
            ("vi-VN", "Bính Ngọ Bính Ngọ Bính Ngọ Ngựa"),
            ("th-TH", "ปิ่ง อู่ ปิ่งอู่ ปิ่งอู่ ม้า"),
            ("ru", "Бин У Бин-у Бин-у лошадь"),
            ("uk-UA", "Бін У Бін-у Бін-у Кінь")
        })
        {
            var ui = CultureInfo.GetCultureInfo(id);
            Equal(fields, date.ToString(pattern, ui));
            Equal(fields, DateTimeFormatPreview.Format(start, ui, kind, pattern)!);
        }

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
            var pairs = Enumerable.Range(1984, 60).Select(y => LunisolarNames.Year(y, 3, ui)).ToArray();
            if (pairs.Distinct().Count() != 60)
                throw new InvalidOperationException($"Incomplete sexagenary cycle for {item.id}.");
            for (int i = 0; i < pairs.Length; i++)
                Equal(pairs[i], LunisolarNames.Year(1984 + i - 60 * 40, 3, ui));
            Equal(date.ToString("F", ui), formatter.Format(start, "F"));
            if (ui.TwoLetterISOLanguageName is not ("zh" or "ja" or "ko"))
            {
                Equal(formatter.Format(start, "d dd"), formatter.Format(start, "D DD"));
                if (ui.Calendar is GregorianCalendar)
                    Equal(formatter.Format(start, ui.DateTimeFormat.FullDateTimePattern), formatter.Format(start, "F"));
            }
            else
            {
                bool korean = ui.TwoLetterISOLanguageName == "ko";
                string longDate = date.ToString(korean ? "yyyy년(CCC) MMM DD dddd" : "yyyy年（CCC）MMMDD dddd", ui);
                Equal(longDate, formatter.Format(start, "D"));
                Equal(longDate + " " + date.ToString("t", ui), formatter.Format(start, "f"));
                Equal(longDate + " " + date.ToString("T", ui), formatter.Format(start, "F"));
                Equal(date.ToString(korean ? "MMM DD" : "MMMDD", ui), formatter.Format(start, "m"));
                Equal(date.ToString(korean ? "yyyy년(CCC) MMM" : "yyyy年（CCC）MMM", ui), formatter.Format(start, "y"));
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

    private static void CheckMonthNames()
    {
        foreach (var (kind, calendar, year) in new (DisplayCalendarTypes, Calendar, int)[]
        {
            (DisplayCalendarTypes.Hebrew, new HebrewCalendar(), 5784),
            (DisplayCalendarTypes.Hebrew, new HebrewCalendar(), 5785),
            (DisplayCalendarTypes.UmmAlQura, new UmAlQuraCalendar(), 1448),
            (DisplayCalendarTypes.Persian, new PersianCalendar(), 1405)
        })
        foreach (var language in LanguageManager.languages)
        {
            var ui = CultureInfo.GetCultureInfo(language.id);
            var formatter = CalendarDateFormatter.For(ui, kind);
            var names = new HashSet<string>();
            for (int month = 1; month <= calendar.GetMonthsInYear(year); month++)
            {
                var date = calendar.ToDateTime(year, month, 12, 0, 0, 0, 0);
                IFormattable model = kind switch
                {
                    DisplayCalendarTypes.Hebrew => new HebrewDateTime(year, month, 12),
                    DisplayCalendarTypes.UmmAlQura => new UmmAlQuraDateTime(year, month, 12),
                    _ => new PersianDateTime(year, month, 12)
                };
                string Format(string pattern) => formatter.Format(date, pattern);
                string name = Format("MMMM");
                if (!name.Any(c => char.IsLetter(c) && !"闰閏一二三四五六七八九十月월".Contains(c)) || !names.Add(name))
                    throw new InvalidOperationException($"Missing month name for {language.id}/{kind}/{year}/{month}: {name}");

                // A month next to a day may be inflected differently from its standalone form.
                string inflected = Format("d|MMMM").Split('|')[1];
                foreach (string standard in new[] { "D", "f", "F", "M", "m", "Y", "y" })
                {
                    string text = Format(standard);
                    if ((!text.Contains(name) && !text.Contains(inflected)) || text.Contains("月月"))
                        throw new InvalidOperationException($"Malformed {standard} month in {language.id}/{kind}: {text}");
                    Equal(text, model.ToString(standard, ui));
                }
                Equal(name, model.ToString("MMMM", ui));
                Equal(Format("M MM MMM"), model.ToString("M MM MMM", ui));
                if (kind == DisplayCalendarTypes.Hebrew && year == 5785)
                {
                    if (ui.Name == "zh-CN") Equal($"{month}月", Format("MMM"));
                    else if (month == 6)
                    {
                        string adar = Format("MMM");
                        if (ui.Name is "zh-HK" or "zh-TW")
                        {
                            if (adar is not ("亞達月" or "阿達爾月"))
                                throw new InvalidOperationException($"Unexpected common Adar in {language.id}: {adar}");
                        }
                        else Equal(name, adar);
                        Equal(adar, DateTimeFormatPreview.Format(date, ui, kind, "MMM")!);
                    }
                }
            }
        }

        var sample = new DateTime(2026, 12, 24);
        string Fields(DisplayCalendarTypes kind) =>
            CalendarDateFormatter.For(Chinese, kind).Format(sample, @"%M MM MMM MMMM MMMM月 'MMMM' \M");
        Equal("4 04 四月 提别月 提别月 MMMM M", Fields(DisplayCalendarTypes.Hebrew));
        Equal("7 07 7月 赖哲卜月 赖哲卜月 MMMM M", Fields(DisplayCalendarTypes.UmmAlQura));
        Equal("10 10 10月 戴月 戴月 MMMM M", Fields(DisplayCalendarTypes.Persian));
        foreach (string locale in new[] { "zh-HK", "zh-TW" })
        {
            var ui = CultureInfo.GetCultureInfo(locale);
            Equal("提別月", CalendarDateFormatter.For(ui, DisplayCalendarTypes.Hebrew).Format(sample, "MMMM"));
            Equal("賴哲卜月", CalendarDateFormatter.For(ui, DisplayCalendarTypes.UmmAlQura).Format(sample, "MMMM"));
            Equal("戴月 戴月", CalendarDateFormatter.For(ui, DisplayCalendarTypes.Persian).Format(sample, @"MMMM'月' MMMM\月"));
        }
        Equal("第一阿达尔月", new HebrewDateTime(0, 6, 1).ToString("MMMM", Chinese));
        Equal("第二阿达尔月", new HebrewDateTime(0, 7, 1).ToString("MMMM", Chinese));
        Equal("阿达尔月", new HebrewDateTime(1, 6, 1).ToString("MMMM", Chinese));
        Equal("Adar", new HebrewDateTime(1, 6, 1).ToString("MMM", English));
        Equal("Adar I", new HebrewDateTime(0, 6, 1).ToString("MMM", English));
        Equal("Adar II", new HebrewDateTime(0, 7, 1).ToString("MMM", English));
        Equal("06 Adar Adar MMM", new HebrewDateTime(5785, 6, 1).ToString("MM MMM MMMM 'MMM'", English));
        Equal("6月 6月 阿达尔月", new HebrewDateTime(5785, 6, 1).ToString("MMM MMM月 MMMM", Chinese));
        Equal("7月 7月 尼散月", new HebrewDateTime(5785, 7, 1).ToString("MMM MMM月 MMMM", Chinese));
        Equal(new HebrewDateTime(0, 8, 1).ToString("MMMM", Chinese), new HebrewDateTime(1, 7, 1).ToString("MMMM", Chinese));
        Equal("赖哲卜月", new UmmAlQuraDateTime(0, 7, 1).ToString("MMMM", Chinese));
        Equal("戴月", new PersianDateTime(0, 10, 1).ToString("MMMM", Chinese));
        Console.WriteLine("PASS named Hebrew, Islamic and Persian months, full dates, abbreviations and Adar leap months");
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
                    (DisplayCalendarTypes.Hebrew, "am", "before_am", new HebrewDateTime(1, 1, 1), new HebrewDateTime(0, 1, 1)),
                    (DisplayCalendarTypes.IndianNational, "saka", "before_saka", new IndianNationalDateTime(1, 1, 1), new IndianNationalDateTime(0, 1, 1)),
                    (DisplayCalendarTypes.Ethiopian, "ethiopian", "before_ethiopian", new EthiopianDateTime(1, 1, 1), new EthiopianDateTime(0, 1, 1))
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
                if (kind == DisplayCalendarTypes.Persian)
                {
                    foreach (char letter in "dDfFgGmMyY")
                    {
                        settings.dateTimeFormat = letter.ToString();
                        string text = Format(settings.dateTimeFormat);
                        if (text.Contains(Text(era)) || text != text.Trim() || text.Contains("  "))
                            throw new InvalidOperationException($"Unexpected Persian era or spacing for {language.id}/{letter}: {text}");
                        Equal(text, EventPresentation.FormatDateTime(sample, ui, "!", settings));
                        Equal(text, DateTimeFormatPreview.Format(sample, ui, kind, settings.dateTimeFormat)!);
                    }
                }
            }
        }
        var persian = CalendarDateFormatter.For(Chinese, DisplayCalendarTypes.Persian);
        Equal("1405年戴月3日 星期四", persian.Format(sample, "D"));
        Equal("1405年戴月3日 星期四 17:17", persian.Format(sample, "f"));
        Equal("1405年戴月3日 星期四 17:17:19", persian.Format(sample, "F"));
        Equal("戴月3日", persian.Format(sample, "M"));
        Equal("1405年戴月", persian.Format(sample, "Y"));
        Equal("徙志后1405年", persian.Format(sample, "ggYYYY年"));
        foreach (char letter in "DfFyY")
            if (!new PersianDateTime(0, 1, 1).ToString(letter.ToString(), Chinese).Contains("徙志前"))
                throw new InvalidOperationException($"Before-era marker missing from Persian {letter}.");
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

    private static void CheckEditorWeekdays()
    {
        var previous = DaysCounter2.Lang.Resources.Culture;
        try
        {
            foreach (var language in LanguageManager.languages)
            {
                var ui = CultureInfo.GetCultureInfo(language.id);
                DaysCounter2.Lang.Resources.Culture = ui;
                foreach (var (year, month, day, expected) in new[]
                {
                    (-4712, 1, 1, DayOfWeek.Monday),
                    (1582, 10, 4, DayOfWeek.Thursday),
                    (1582, 10, 15, DayOfWeek.Friday),
                    (2023, 3, 22, DayOfWeek.Wednesday), // First day of the Chinese leap month.
                    (2024, 2, 29, DayOfWeek.Thursday),
                    (2026, 2, 17, DayOfWeek.Tuesday),
                    (9999, 12, 31, DayOfWeek.Friday)
                })
                {
                    string name = ui.DateTimeFormat.GetDayName(expected);
                    string suffix = ui.TwoLetterISOLanguageName is "zh" or "ja" ? $"（{name}）" : $" ({name})";
                    var date = new MyDateTime(year, month, day, timeZoneDelta: 840);
                    foreach (var kind in Enum.GetValues<CalendarTypes>())
                    {
                        var fields = EventDateFields.FromDate(date, kind);
                        Equal(suffix, EventDateFields.DaySuffix(kind, fields.Year, fields.Month, fields.Day));
                    }
                }
            }
            Equal("", EventDateFields.DaySuffix(CalendarTypes.Gregorian, 1582, 10, 10));
            Equal("", EventDateFields.DaySuffix(CalendarTypes.Gregorian, 2025, 2, 29));
        }
        finally { DaysCounter2.Lang.Resources.Culture = previous; }
        Console.WriteLine("PASS localized editor weekdays across calendars, leap months, reform gap and endpoints");
    }

    private static void CheckHistoricalEditorYears()
    {
        const CalendarTypes solar = CalendarTypes.Gregorian, lunar = CalendarTypes.ChineseLunisolar;
        var previous = DaysCounter2.Lang.Resources.Culture;
        try
        {
            foreach (var language in LanguageManager.languages)
            {
                var culture = CultureInfo.GetCultureInfo(language.id);
                DaysCounter2.Lang.Resources.Culture = culture;
                if (language.id == "ja")
                {
                    CheckJapaneseEditorYears();
                    continue;
                }
                if (language.id == "ko")
                {
                    CheckKoreanEditorYears();
                    continue;
                }
                if (language.id == "th-TH")
                {
                    Equal(" (ก่อน ค.ศ. 544)", EventDateFields.YearSuffix(solar, -543));
                    Equal(" (ก่อน ค.ศ. 543, พ.ศ. 1)", EventDateFields.YearSuffix(solar, -542));
                    Equal(" (ก่อน ค.ศ. 1, พ.ศ. 543)", EventDateFields.YearSuffix(solar, 0));
                    Equal(" (พ.ศ. 544)", EventDateFields.YearSuffix(solar, 1));
                    Equal(" (พ.ศ. 2569)", EventDateFields.YearSuffix(solar, 2026));
                    Equal(" (พ.ศ. 10542)", EventDateFields.YearSuffix(solar, 9999));
                    Equal(" (ปิ่งอู่)", EventDateFields.YearSuffix(lunar, 2026));
                    foreach (var kind in Enum.GetValues<CalendarTypes>())
                        if (kind != solar && EventDateFields.YearSuffix(kind, 2026).Contains("พ.ศ."))
                            throw new InvalidOperationException($"Thai era leaked into {kind}.");
                    continue;
                }
                if (culture.TwoLetterISOLanguageName != "zh")
                {
                    Equal("", EventDateFields.YearSuffix(solar, 627));
                    // Same point in the 60-year cycle, outside the historical table.
                    Equal(EventDateFields.YearSuffix(lunar, 2007), EventDateFields.YearSuffix(lunar, 627));
                    continue;
                }

                bool simplified = language.id == "zh-CN";
                string lu = simplified ? "鲁定公" : "魯定公";
                string tang = simplified ? "唐贞观" : "唐貞觀";
                Equal($"（公元前 500，{lu} 10）", EventDateFields.YearSuffix(solar, -499));
                Equal($"（辛丑，公元前 500，{lu} 10）", EventDateFields.YearSuffix(lunar, -499));
                Equal($"（{tang} 1）", EventDateFields.YearSuffix(solar, 627));
                Equal($"（丁亥，{tang} 1）", EventDateFields.YearSuffix(lunar, 627));
                Equal(simplified ? "（民国 38）" : "（民國 38）", EventDateFields.YearSuffix(solar, 1949));
                Equal("", EventDateFields.YearSuffix(solar, 1950));
                Equal("（庚寅）", EventDateFields.YearSuffix(lunar, 1950));
                Equal("（公元前 1044）", EventDateFields.YearSuffix(solar, -1043));
                Equal(simplified ? "（闰年）" : "（閏年）", EventDateFields.YearSuffix(CalendarTypes.Hebrew, 627));
                foreach (var kind in Enum.GetValues<CalendarTypes>())
                    if (kind is not (solar or lunar or CalendarTypes.Hebrew))
                        Equal("", EventDateFields.YearSuffix(kind, 627));
            }

            DaysCounter2.Lang.Resources.Culture = Chinese;
            foreach (var (year, label) in new (int, string)[]
            {
                (-1042, "鲁公伯禽 1"), (-248, "鲁顷公 24"), (-247, "秦庄襄王 2"),
                (-220, "秦始皇 26"), (-205, "西汉高祖 1"), (-139, "西汉建元 1"),
                (1, "西汉元始 1"), (9, "新始建国 1"), (25, "东汉建武 1"),
                (189, "东汉中平 6"), (220, "魏黄初 1"), (265, "西晋泰始 1"),
                (317, "东晋建武 1"), (420, "刘宋永初 1"), (479, "萧齐建元 1"),
                (502, "萧梁天监 1"), (557, "陈永定 1"), (581, "陈太建 13"),
                (582, "陈太建 14"), (583, "陈至德 1"), (588, "陈祯明 2"),
                (589, "隋开皇 9"), (590, "隋开皇 10"),
                (618, "唐武德 1"), (690, "武周天授 1"), (701, "武周长安 1"),
                (705, "唐神龙 1"), (710, "唐景云 1"), (907, "后梁开平 1"),
                (923, "后唐同光 1"), (936, "后晋天福 1"), (947, "后汉天福 12"),
                (951, "后周广顺 1"), (960, "北宋建隆 1"), (1127, "南宋建炎 1"),
                (1278, "南宋祥兴 1"), (1279, "元至元 16"), (1368, "明洪武 1"),
                (1643, "明崇祯 16"), (1644, "清顺治 1"), (1911, "清宣统 3"), (1912, "民国 1")
            })
            {
                string before = year <= 0 ? $"公元前 {1 - year}，" : "";
                Equal($"（{before}{label}）", EventDateFields.YearSuffix(solar, year));
            }
        }
        finally { DaysCounter2.Lang.Resources.Culture = previous; }
    }

    private static void CheckJapaneseEditorYears()
    {
        const CalendarTypes solar = CalendarTypes.Gregorian, lunar = CalendarTypes.ChineseLunisolar;
        Equal("（紀元前 661）", EventDateFields.YearSuffix(solar, -660));
        Equal("（庚申、紀元前 661）", EventDateFields.YearSuffix(lunar, -660));
        Equal("（辛酉、紀元前 660、神武天皇 1）", EventDateFields.YearSuffix(lunar, -659));
        Equal("（庚申、紀元前 1、垂仁天皇 29）", EventDateFields.YearSuffix(lunar, 0));
        Equal("（壬戌、推古天皇 10）", EventDateFields.YearSuffix(lunar, 602));
        Equal("（甲辰、令和 6）", EventDateFields.YearSuffix(lunar, 2024));
        Equal("（己未、令和 981）", EventDateFields.YearSuffix(lunar, 2999));
        Equal("（庚申）", EventDateFields.YearSuffix(lunar, 3000));
        Equal("", EventDateFields.YearSuffix(solar, 3000));
        foreach (var (year, label) in new (int, string)[]
        {
            (-659, "神武天皇 1"), (-499, "懿徳天皇 11"), (0, "垂仁天皇 29"), (1, "垂仁天皇 30"),
            (201, "神功皇后摂政 1"), (602, "推古天皇 10"), (644, "皇極天皇 3"),
            (645, "大化 1"), (654, "白雉 5"), (655, "斉明天皇 1"), (685, "天武天皇 14"),
            (686, "朱鳥 1"), (687, "持統天皇 1"), (700, "文武天皇 4"), (701, "大宝 1"),
            (749, "天平勝宝 1"), (1332, "元弘 2"), (1391, "元中 8"), (1392, "明徳 3"),
            (1868, "明治 1"), (1912, "大正 1"), (1926, "昭和 1"), (1989, "平成 1"),
            (2018, "平成 30"), (2019, "令和 1"), (2024, "令和 6"), (2999, "令和 981")
        })
        {
            string before = year <= 0 ? $"紀元前 {1 - year}、" : "";
            Equal($"（{before}{label}）", EventDateFields.YearSuffix(solar, year));
        }
        foreach (var kind in Enum.GetValues<CalendarTypes>())
            if (kind is not (solar or lunar or CalendarTypes.Hebrew))
                Equal("", EventDateFields.YearSuffix(kind, 2024));
        Equal(EventDateFields.YearSuffix(CalendarTypes.Hebrew, 3012),
            EventDateFields.YearSuffix(CalendarTypes.Hebrew, 2024)); // 52 Hebrew leap cycles.
    }

    private static void CheckKoreanEditorYears()
    {
        const CalendarTypes solar = CalendarTypes.Gregorian, lunar = CalendarTypes.ChineseLunisolar;
        Equal(" (기원전 58)", EventDateFields.YearSuffix(solar, -57));
        Equal(" (계해, 기원전 58)", EventDateFields.YearSuffix(lunar, -57));
        Equal(" (갑자, 기원전 57, 신라 혁거세 1)", EventDateFields.YearSuffix(lunar, -56));
        Equal(" (경신, 기원전 1, 신라 혁거세 57)", EventDateFields.YearSuffix(lunar, 0));
        Equal(" (정해, 신라 건복 44)", EventDateFields.YearSuffix(lunar, 627));
        Equal(" (병인, 조선 세종 28)", EventDateFields.YearSuffix(lunar, 1446));
        Equal(" (경술, 대한제국 융희 4)", EventDateFields.YearSuffix(lunar, 1910));
        Equal(" (신해)", EventDateFields.YearSuffix(lunar, 1911));
        Equal("", EventDateFields.YearSuffix(solar, 1911));
        foreach (var (year, label) in new (int, string)[]
        {
            (-56, "신라 혁거세 1"), (0, "신라 혁거세 57"), (1, "신라 혁거세 58"),
            (4, "신라 남해 1"), (502, "신라 지증왕 3"), (503, "신라 지증왕 4"),
            (535, "신라 법흥왕 22"), (536, "신라 건원 1"),
            (647, "신라 태화 1"), (649, "신라 태화 3"), (650, "신라 진덕여왕 4"),
            (839, "신라 문성왕 1"), (934, "신라 경순왕 8"), (935, "고려 태조 18"),
            (950, "고려 광덕 1"), (952, "고려 광종 3"), (960, "고려 준풍 1"), (964, "고려 광종 15"),
            (1332, "고려 충숙왕 1"), (1340, "고려 충혜왕 1"),
            (1391, "고려 공양왕 3"), (1392, "조선 태조 1"), (1418, "조선 태종 18"),
            (1419, "조선 세종 1"), (1446, "조선 세종 28"), (1455, "조선 세조 1"),
            (1893, "조선 고종 30"), (1894, "조선 개국 503"), (1896, "조선 건양 1"),
            (1897, "대한제국 광무 1"), (1907, "대한제국 융희 1"), (1910, "대한제국 융희 4")
        })
        {
            string before = year <= 0 ? $"기원전 {1 - year}, " : "";
            Equal($" ({before}{label})", EventDateFields.YearSuffix(solar, year));
        }

        // Keep the annotation to country, era (or short ruler name) and year.
        for (int year = -56; year <= 1910; year++)
        {
            string label = EventDateFields.YearSuffix(solar, year);
            string[] fields = label[(label.LastIndexOf('(') + 1)..^1].Split(", ")[^1].Split(' ');
            if (fields.Length != 3 || !int.TryParse(fields[2], out int number) || number < 1)
                throw new InvalidOperationException($"Invalid Korean era for {year}: {label}");
        }

        // The cutoff follows the selected year, including before lunar new year in 1911.
        var january = EventDateFields.FromDate(new MyDateTime(1911, 1, 1), lunar);
        var february = EventDateFields.FromDate(new MyDateTime(1911, 2, 1), lunar);
        Equal(" (경술, 대한제국 융희 4)", EventDateFields.YearSuffix(lunar, january.Year));
        Equal(" (신해)", EventDateFields.YearSuffix(lunar, february.Year));
        foreach (var kind in Enum.GetValues<CalendarTypes>())
            if (kind is not (solar or lunar))
                Equal(EventDateFields.YearSuffix(kind, 1940), EventDateFields.YearSuffix(kind, 1446)); // 26 Hebrew cycles.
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
                    DisplayCalendarTypes.IndianNational => "塞迦纪元前",
                    DisplayCalendarTypes.Ethiopian => "恩典纪元前",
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
        CheckMonthNames();
        CheckEras();
        CheckHistoricalEditorYears();
        CheckEditorWeekdays();
        CheckFormatGuide();
        int[] ids = [0, 4, 1, 2, 3, 5, 6];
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
            Equal("（庚申，公元前 1，西汉元寿 2）", EventDateFields.YearSuffix(CalendarTypes.ChineseLunisolar, 0));
            Equal("（乙未，公元前 1046）", EventDateFields.YearSuffix(CalendarTypes.ChineseLunisolar, -1045));
            Equal("", EventDateFields.YearSuffix(CalendarTypes.Gregorian, 2026));
            Equal("（公元前 1，西汉元寿 2）", EventDateFields.YearSuffix(CalendarTypes.Gregorian, 0));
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
            foreach (var (id, name) in new[] { ("ja", "（丙午、令和 8）"), ("ko", " (병오)"),
                ("vi-VN", " (Bính Ngọ)"), ("ru", " (Бин-у)"), ("", " (Bing-Wu)") })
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
        Console.WriteLine("PASS signed years, era years, leap months, seven calendar formats, local offsets and extended ranges");
    }
}
