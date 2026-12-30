using System;

namespace DaysCounter2.Utils;

internal static partial class ChineseHistoricalEra
{
    internal static ReadOnlySpan<HistoricalEra> ForYear(int year) =>
        year >= Late[0].Year ? Late : year >= Middle[0].Year ? Middle : Early;
}
