using System;
using System.Globalization;
using R = DaysCounter2.Lang.Resources;

namespace DaysCounter2.Utils;

// Editor annotations use the selected calendar's year (0 = 1 BCE).
// Each year takes its final era. First allows an era already in progress
// when the line of succession changes, e.g. 明徳 3 in 1392.
internal readonly record struct HistoricalEra(int Year, string Name, string? Traditional = null, int First = 1)
{
    // Extend the modern Thai year offset backwards. Year -542 (543 BCE) is BE 1.
    private static readonly HistoricalEra[] ThaiBuddhistEra = [new(-542, "พ.ศ.")];

    internal static string? EditorSuffix(int year, string? cycle = null)
    {
        var culture = R.Culture ?? CultureInfo.CurrentUICulture;
        string language = culture.TwoLetterISOLanguageName;
        ReadOnlySpan<HistoricalEra> eras = culture.Name switch
        {
            "zh-CN" or "zh-HK" or "zh-TW" when year <= 1949 => ChineseHistoricalEra.ForYear(year),
            _ when language == "ja" && year <= 2999 => JapaneseHistoricalEra.Years,
            _ when language == "ko" && year <= 1910 => KoreanHistoricalEra.Years,
            // A lunar cycle label means the supplied year is not a Gregorian year.
            _ when language == "th" && cycle is null => ThaiBuddhistEra,
            _ => []
        };
        if (eras.IsEmpty || year < eras[0].Year) return null;

        int left = 0, right = eras.Length;
        while (left + 1 < right)
        {
            int mid = (left + right) / 2;
            if (eras[mid].Year <= year) left = mid;
            else right = mid;
        }

        var era = eras[left];
        string name = culture.Name is "zh-TW" or "zh-HK" ? era.Traditional ?? era.Name : era.Name;
        string separator = language switch { "ja" => "、", "ko" or "th" => ", ", _ => "，" };
        string label = $"{name} {era.First + year - era.Year}";
        if (year <= 0) label = $"{R.calendar_era_bc} {1 - year}{separator}{label}";
        if (cycle != null) label = $"{cycle}{separator}{label}";
        return string.Format(R.editor_year_description, label);
    }
}
