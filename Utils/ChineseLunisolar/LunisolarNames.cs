using System.Collections.Concurrent;
using System.Globalization;

namespace DaysCounter2.Utils.ChineseLunisolar;

// These are names for dates already converted to the Chinese calendar. The
// language changes how we read them, never the calculation of the lunar year.
internal static class LunisolarNames
{
    private static readonly string[] Stems = ["Jia", "Yi", "Bing", "Ding", "Wu", "Ji", "Geng", "Xin", "Ren", "Gui"];
    private static readonly string[] Branches = ["Zi", "Chou", "Yin", "Mao", "Chen", "Si", "Wu", "Wei", "Shen", "You", "Xu", "Hai"];
    private static readonly ConcurrentDictionary<string, string[]> Animals = new();

    internal static string Year(int lunarYear, int width, CultureInfo? language)
    {
        // 1984 was a Jia-Zi year. The editor counts 1 BC as year zero.
        int index = ((lunarYear - 1984) % 60 + 60) % 60;
        int stem = index % 10, branch = index % 12;
        language ??= CultureInfo.CurrentUICulture;
        string code = language.TwoLetterISOLanguageName;
        (string first, string second) = code switch
        {
            "zh" or "ja" => ("甲乙丙丁戊己庚辛壬癸"[stem].ToString(), "子丑寅卯辰巳午未申酉戌亥"[branch].ToString()),
            "ko" => ("갑을병정무기경신임계"[stem].ToString(), "자축인묘진사오미신유술해"[branch].ToString()),
            _ => (Stems[stem], Branches[branch])
        };
        if (width == 1) return first;
        if (width == 2) return second;
        string pair = code is "zh" or "ja" or "ko" ? first + second : first + "-" + second;
        if (width == 3) return pair;
        var animals = Animals.GetOrAdd(language.Name, static (_, culture) =>
            Lang.Resources.ResourceManager.GetString("calendar_zodiac_animals", culture)!.Split('|'), language);
        return pair + (code is "zh" or "ja" ? "" : " ") + animals[branch];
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
