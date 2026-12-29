using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using DaysCounter2.Lang;
using DaysCounter2.Utils;
using DaysCounter2.Utils.Ethiopian;
using DaysCounter2.Utils.IndianNational;

internal static class CalendarSystemChecks
{
    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? label = null)
    {
        if (!condition) throw new InvalidOperationException(label);
    }

    internal static void Run()
    {
        CheckSavedIds();
        CheckStorage();
        CheckNames(DisplayCalendarTypes.IndianNational, "indian", 12, m => new IndianNationalDateTime(1948, m, 5, 11, 45, 14, 330));
        CheckNames(DisplayCalendarTypes.Ethiopian, "ethiopian", 13, m => new EthiopianDateTime(2019, m, 5, 11, 45, 14, 180));
        CheckEditorBounds();
        CheckRecurrences();
        Console.WriteLine("PASS legacy calendar IDs, event round trips, editor endpoints and monthly/yearly recurrences");
    }

    private static void CheckSavedIds()
    {
        // These numbers come from files written before Ethiopian support.
        // Do not create the input by serializing the current enums.
        CalendarTypes[] kinds = [CalendarTypes.Gregorian, CalendarTypes.ChineseLunisolar,
            CalendarTypes.UmmAlQura, CalendarTypes.Persian, CalendarTypes.Hebrew, CalendarTypes.IndianNational];
        byte[] displayIds = [0, 4, 1, 2, 3, 5];
        var data = kinds.Select((_, id) => new
        {
            uuid = $"legacy-{id}", name = $"Legacy {id}", calendar = id, loopType = 4, loopValue = 2,
            dateTime = new { year = 2023, month = 3, day = 22, hour = 23, minute = 59, second = 59 }
        }).ToArray();

        foreach (bool legacy in new[] { true, false })
        {
            using var input = new MemoryStream(legacy ? JsonSerializer.SerializeToUtf8Bytes(data)
                : JsonSerializer.SerializeToUtf8Bytes(new
                {
                    formatVersion = 2, events = data, timestamp = 123, deletedUuids = new[] { "removed" }
                }));
            var workspace = EventFile.Read(input, out var isLegacy);
            Check(isLegacy == legacy);
            string snapshot = JsonSerializer.Serialize(workspace, EventFile.Json);
            var now = new MyDateTime(2026, 12, 31, timeZoneDelta: 840);
            for (int i = 0; i < kinds.Length; i++)
            {
                var item = workspace.Events[i];
                var system = CalendarSystems.For(item.calendar);
                Check(item.calendar == kinds[i] && item.uuid == $"legacy-{i}");
                Check((byte)system.DisplayKind == displayIds[i]);
                Check(ReferenceEquals(system, CalendarSystems.For((DisplayCalendarTypes)displayIds[i])));
                Check(item.loopType == LoopTypes.Months && item.loopValue == 2);
                _ = EventDateFields.FromDate(item.Start, item.calendar);
                Check(item.GetDestinationJulian(now, now.GetJulianSecond()) >= now.GetJulianSecond());
                Check(item.dateTime.timeZoneDelta == null);
            }
            Check(JsonSerializer.Serialize(workspace, EventFile.Json) == snapshot);
            using var saved = new MemoryStream();
            if (legacy) EventFile.WriteExport(saved, workspace.Events);
            else JsonSerializer.Serialize(saved, workspace, EventFile.Json);
            saved.Position = 0;
            var reread = EventFile.Read(saved, out var stillLegacy);
            Check(stillLegacy == legacy && JsonSerializer.Serialize(reread, EventFile.Json) == snapshot);
        }
    }

    private static void CheckEditorBounds()
    {
        foreach (var kind in Enum.GetValues<CalendarTypes>())
        {
            var system = CalendarSystems.For(kind);
            foreach (bool first in new[] { true, false })
            {
                var civil = first ? new MyDateTime(-4712, 1, 1, 0, 0, 0, 840)
                    : new MyDateTime(9999, 12, 31, 23, 59, 59, -720);
                var (y, m, d) = EventDateFields.FromDate(civil, kind);
                Check(y == (first ? system.YearRange.Minimum : system.YearRange.Maximum));
                Check(m == (first ? system.MonthRange(y).Minimum : system.MonthRange(y).Maximum));
                Check(d == (first ? system.DayRange(y, m).Minimum : system.DayRange(y, m).Maximum));
                var restored = EventDateFields.ToDate(kind, y, m, d, civil.hour, civil.minute, civil.second,
                    civil.timeZoneDelta!.Value);
                Check(restored?.GetJulianSecond() == civil.GetJulianSecond());
            }
        }
        Check(EventDateFields.ToDate(CalendarTypes.Gregorian, 1582, 10, 10, 0, 0, 0, 0) == null);
    }

    private static void CheckRecurrences()
    {
        // Compare in the event's time zone even when the device is on a different day.
        static void Due(CalendarTypes kind, LoopTypes unit, int interval, (int Y, int M, int D) start,
            (int Y, int M, int D) expected, (int Y, int M, int D)? previous = null)
        {
            long Instant((int Y, int M, int D) date) =>
                CalendarSystems.For(kind).ToJulianSecond(date.Y, date.M, date.D, 23, 59, 59, -720);
            var origin = MyDateTime.FromJulianDay((Instant(start) + 0.5) / 86400, -720);
            var ev = new Event { calendar = kind, dateTime = origin, loopType = unit, loopValue = interval };
            long due = Instant(expected);
            foreach (long now in new[] { Instant(previous ?? start) + 1, due - 1, due })
            {
                var clock = MyDateTime.FromJulianDay((now + 0.5) / 86400, 840);
                if (ev.GetDestinationJulian(clock, now) != due)
                    throw new InvalidOperationException($"Unexpected {kind} recurrence {start} -> {expected} at {now}");
            }
            Check(ev.Start.GetJulianSecond() == Instant(start));
        }

        Due(CalendarTypes.Gregorian, LoopTypes.Months, 2, (2024, 1, 31), (2024, 3, 31));
        Due(CalendarTypes.Gregorian, LoopTypes.Months, 1, (2024, 1, 31), (2024, 3, 31), (2024, 2, 29));
        Due(CalendarTypes.Gregorian, LoopTypes.Years, 1, (2023, 12, 31), (2024, 12, 31));
        Due(CalendarTypes.ChineseLunisolar, LoopTypes.Months, 1, (2023, 2, 1), (2023, 102, 1));
        Due(CalendarTypes.ChineseLunisolar, LoopTypes.Months, 2, (2023, 2, 1), (2023, 3, 1));
        Due(CalendarTypes.ChineseLunisolar, LoopTypes.Years, 1, (2023, 102, 1), (2024, 2, 1));
        Due(CalendarTypes.UmmAlQura, LoopTypes.Months, 2, (1446, 12, 10), (1447, 2, 10));
        Due(CalendarTypes.Persian, LoopTypes.Months, 2, (1402, 11, 30), (1403, 1, 30));
        Due(CalendarTypes.Hebrew, LoopTypes.Months, 1, (5784, 13, 10), (5785, 1, 10));
        Due(CalendarTypes.Hebrew, LoopTypes.Years, 1, (5784, 13, 10), (5785, 12, 10));
        Due(CalendarTypes.IndianNational, LoopTypes.Months, 2, (1948, 11, 30), (1949, 1, 30));
        Due(CalendarTypes.IndianNational, LoopTypes.Months, 1, (1948, 6, 31), (1948, 7, 30));
        Due(CalendarTypes.IndianNational, LoopTypes.Years, 1, (1946, 1, 31), (1947, 1, 30));
        Due(CalendarTypes.IndianNational, LoopTypes.Years, 1, (1946, 1, 31), (1950, 1, 31), (1949, 1, 30));
        Due(CalendarTypes.Ethiopian, LoopTypes.Months, 1, (2018, 12, 30), (2018, 13, 5));
        Due(CalendarTypes.Ethiopian, LoopTypes.Months, 1, (2019, 12, 30), (2019, 13, 6));
        Due(CalendarTypes.Ethiopian, LoopTypes.Months, 1, (2019, 12, 30), (2020, 1, 30), (2019, 13, 6));
        Due(CalendarTypes.Ethiopian, LoopTypes.Months, 2, (2019, 12, 30), (2020, 1, 30));
        Due(CalendarTypes.Ethiopian, LoopTypes.Months, 13, (2019, 13, 6), (2020, 13, 5));
        Due(CalendarTypes.Ethiopian, LoopTypes.Years, 1, (2019, 13, 6), (2023, 13, 6), (2022, 13, 5));
    }

    private static void CheckNames(DisplayCalendarTypes kind, string key, int count, Func<int, IFormattable> makeDate)
    {
        foreach (var language in LanguageManager.languages)
        {
            var culture = CultureInfo.GetCultureInfo(language.id);
            string Resource(string key) => Resources.ResourceManager.GetString(key, culture)!;
            var full = Resource("calendar_months_" + key).Split('|');
            var abbreviated = Resource("calendar_months_" + key + "_short").Split('|');
            var formatter = CalendarDateFormatter.For(culture, kind);
            Check(formatter.Name == Resource("editor_calendar_" + key));
            for (int month = 1; month <= count; month++)
            {
                var date = makeDate(month);
                string name = DisplayNumbers.Format(full[month - 1], culture);
                Check(date.ToString("MMMM", culture) == name);
                Check(date.ToString("MMM", culture) == DisplayNumbers.Format(abbreviated[month - 1], culture));
                foreach (char pattern in "DfFMmYy")
                {
                    string text = date.ToString(pattern.ToString(), culture);
                    if (!text.Contains(name) || text.Contains("月月") || text.Contains("월월"))
                        throw new InvalidOperationException($"{language.id}/{kind}/{month}/{pattern}: {text}");
                }
            }
        }
    }

    private static void CheckStorage()
    {
        var saka = new Event
        {
            uuid = "saka", name = "Chaitra", calendar = CalendarTypes.IndianNational, loopType = LoopTypes.Years,
            dateTime = new MyDateTime(2024, 4, 20, 23, 59, 59, 330)
        };
        var ethiopian = new Event
        {
            uuid = "ethiopian", name = "Pagumen", calendar = CalendarTypes.Ethiopian, loopType = LoopTypes.Years,
            dateTime = new MyDateTime(2027, 9, 11, 23, 59, 59, 180)
        };
        var file = new WorkspaceFile
        {
            Events = [new Event { dateTime = new MyDateTime(2000, 1, 1) }, saka, ethiopian]
        };
        string expected = JsonSerializer.Serialize(file.Events, EventFile.Json);
        using var export = new MemoryStream();
        EventFile.WriteExport(export, file.Events);
        export.Position = 0;
        Check(JsonSerializer.Serialize(EventFile.ReadImport(export), EventFile.Json) == expected);
        using var workspace = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(file, EventFile.Json));
        var saved = EventFile.Read(workspace, out bool legacy);
        Check(!legacy && JsonSerializer.Serialize(saved.Events, EventFile.Json) == expected);
        var page = new SyncAddress { Site = "note.ms", PageName = "offline", Key = new byte[32] };
        Check(JsonSerializer.Serialize(page.Decode(page.Encode(saved)).Events, EventFile.Json) == expected);
    }
}
