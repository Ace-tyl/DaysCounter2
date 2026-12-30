using System.Collections.Concurrent;
using System.Globalization;

namespace DaysCounter2.Utils.ChineseLunisolar;

// These are names for dates already converted to the Chinese calendar. The
// language changes how we read them, never the calculation of the lunar year.
internal static class LunisolarNames
{
    private sealed class CycleNames(CultureInfo culture)
    {
        public string[] Stems { get; } = Lang.Resources.ResourceManager.GetString("calendar_heavenly_stems", culture)!.Split('|');
        public string[] Branches { get; } = Lang.Resources.ResourceManager.GetString("calendar_earthly_branches", culture)!.Split('|');
        public string[] Animals { get; } = Lang.Resources.ResourceManager.GetString("calendar_zodiac_animals", culture)!.Split('|');
        public string Pattern { get; } = Lang.Resources.ResourceManager.GetString("calendar_cycle_pattern", culture)!;
    }

    private static readonly ConcurrentDictionary<string, CycleNames> Names = new();

    // Callers of ToString can also pass neutral cultures or regions outside the UI list.
    private static CycleNames LoadNames(CultureInfo language)
    {
        if (language.TwoLetterISOLanguageName == "zh" && language.Name is not ("zh-CN" or "zh-TW" or "zh-HK"))
            language = CultureInfo.GetCultureInfo(language.Name is "zh-Hant" or "zh-MO" ? "zh-TW" : "zh-CN");
        else if (language.IsNeutralCulture)
            language = CultureInfo.CreateSpecificCulture(language.Name);
        return new CycleNames(language);
    }

    internal static string Year(int lunarYear, int width, CultureInfo? language)
    {
        // 1984 was a Jia-Zi year. The editor counts 1 BC as year zero.
        int index = ((lunarYear - 1984) % 60 + 60) % 60;
        language ??= CultureInfo.CurrentUICulture;
        var names = Names.GetOrAdd(language.Name, static (_, culture) => LoadNames(culture), language);
        string stem = names.Stems[index % 10], branch = names.Branches[index % 12];
        if (width == 1) return stem;
        if (width == 2) return branch;
        if (language.TwoLetterISOLanguageName is "ru" or "uk") branch = branch.ToLower(language);
        string pair = string.Format(language, names.Pattern, stem, branch);
        if (width == 3) return pair;
        return pair + (language.TwoLetterISOLanguageName is "zh" or "ja" ? "" : " ") + names.Animals[index % 12];
    }

    private static readonly string[] KoreanMonths =
        ["정월", "이월", "삼월", "사월", "오월", "유월", "칠월", "팔월", "구월", "시월", "동짓달", "섣달"];

    internal static string? Month(int month, CultureInfo language, char suffix)
    {
        if (language.TwoLetterISOLanguageName == "ko")
        {
            string name = KoreanMonths[month - 1];
            return suffix == '월' && name.EndsWith('월') ? name[..^1] : name;
        }
        if (language.TwoLetterISOLanguageName is not ("zh" or "ja")) return null;
        string names = language.TwoLetterISOLanguageName == "ja" ||
            language.Name is "zh-HK" or "zh-TW" or "zh-Hant" or "zh-MO"
            ? "正二三四五六七八九十冬臘" : "正二三四五六七八九十冬腊";
        return names[month - 1] + (suffix == '月' ? "" : "月");
    }

    private static readonly string[] KoreanDays =
    [
        "초하루", "초이틀", "초사흘", "초나흘", "초닷새", "초엿새", "초이레", "초여드레", "초아흐레", "열흘",
        "열하루", "열이틀", "열사흘", "열나흘", "보름", "열엿새", "열이레", "열여드레", "열아흐레", "스무날",
        "스무하루", "스무이틀", "스무사흘", "스무나흘", "스무닷새", "스무엿새", "스무이레", "스무여드레", "스무아흐레", "그믐"
    ];

    internal static string? Day(int day, CultureInfo language)
    {
        if (language.TwoLetterISOLanguageName == "ko") return KoreanDays[day - 1];
        if (language.TwoLetterISOLanguageName is not ("zh" or "ja")) return null;
        const string digits = "一二三四五六七八九十";
        return day switch
        {
            <= 10 => "初" + digits[day - 1],
            < 20 => "十" + digits[day - 11],
            20 => "二十",
            < 30 => "廿" + digits[day - 21],
            _ => "三十"
        };
    }
}
