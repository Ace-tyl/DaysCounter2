using System;
using System.Globalization;

namespace DaysCounter2.Utils;

internal static class CalendarSystems
{
    // Selector order is independent of the two sets of persisted IDs.
    private static readonly ICalendarSystem[] Ordered =
    [
        new GregorianSystem(),
        new ChineseLunisolarSystem(),
        new UmmAlQuraSystem(),
        new PersianSystem(),
        new HebrewSystem(),
        new IndianNationalSystem(),
        new EthiopianSystem()
    ];

    internal static int IndexOf(CalendarTypes kind)
    {
        for (int i = 0; i < Ordered.Length; i++)
            if (Ordered[i].Kind == kind) return i;
        return 0;
    }

    internal static int IndexOf(DisplayCalendarTypes kind)
    {
        for (int i = 0; i < Ordered.Length; i++)
            if (Ordered[i].DisplayKind == kind) return i;
        return 0;
    }

    internal static ICalendarSystem For(CalendarTypes kind) => Ordered[IndexOf(kind)];
    internal static ICalendarSystem For(DisplayCalendarTypes kind) => Ordered[IndexOf(kind)];
    internal static ICalendarSystem At(int index) => Ordered[(uint)index < Ordered.Length ? index : 0];
    internal static CalendarTypes EventAt(int index) => At(index).Kind;
    internal static string Name(CalendarTypes kind, CultureInfo culture) => For(kind).Name(culture);
    internal static string[] Names(CultureInfo culture) => Array.ConvertAll(Ordered, c => c.Name(culture));
}
