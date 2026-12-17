using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace DaysCounter2.Utils;

internal static class DisplayNumbers
{
    // The UI language determines the digits, independently of the display calendar.
    private static char Zero(CultureInfo? language) => language?.TwoLetterISOLanguageName switch
    {
        "ar" => '٠',
        "fa" => '۰',
        _ => '0',
    };

    internal static string Format(string text) => Format(text, Lang.Resources.Culture);

    internal static string Format(string text, CultureInfo? language)
    {
        char zero = Zero(language);
        if (zero == '0') return text;

        return string.Create(text.Length, (text, zero), static (result, state) =>
        {
            for (int i = 0; i < result.Length; i++)
            {
                char c = state.text[i];
                result[i] = char.IsAsciiDigit(c) ? (char)(state.zero + c - '0') : c;
            }
        });
    }

    // Only format the counts, never names, file paths or other user data.
    internal static string Counts(string template, int count, int? second = null)
    {
        string first = Format(count.ToString(CultureInfo.InvariantCulture));
        return second.HasValue
            ? string.Format(template, first, Format(second.Value.ToString(CultureInfo.InvariantCulture)))
            : string.Format(template, first);
    }

    internal static string Normalize(string text)
    {
        if (text.AsSpan().IndexOfAnyInRange('\u0600', '\u06ff') < 0 && !text.Contains('−')) return text;
        return string.Create(text.Length, text, static (result, source) =>
        {
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = source[i] switch
                {
                    >= '٠' and <= '٩' => (char)('0' + source[i] - '٠'),
                    >= '۰' and <= '۹' => (char)('0' + source[i] - '۰'),
                    '٫' => '.',
                    '−' => '-',
                    _ => source[i],
                };
            }
        });
    }

    internal static IValueConverter? InputConverter(CultureInfo? language, string format) =>
        language is null || Zero(language) == '0' ? null : new NumberConverter(language, format);

    private sealed class NumberConverter(CultureInfo language, string format) : IValueConverter
    {
        // NumericUpDown binds from Text to Value, so ConvertBack formats the number.
        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is decimal number
                ? Format(number.ToString(format, CultureInfo.InvariantCulture).Replace('.', '٫'), language)
                : "";

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not string text || string.IsNullOrWhiteSpace(text)) return null;
            var style = NumberStyles.Integer;
            if (format.Contains('.')) style |= NumberStyles.AllowDecimalPoint;
            return decimal.Parse(Normalize(text), style, CultureInfo.InvariantCulture);
        }
    }
}
