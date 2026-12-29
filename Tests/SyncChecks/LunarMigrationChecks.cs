using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using DaysCounter2.Utils;
using DaysCounter2.Utils.ChineseLunisolar;

internal static class LunarMigrationChecks
{
    private static void Check(bool result, [CallerArgumentExpression(nameof(result))] string? label = null)
    {
        if (!result) throw new InvalidOperationException(label);
    }

    internal static async Task RunAsync(string folder)
    {
        const CalendarTypes lunar = CalendarTypes.ChineseLunisolar;
        // No lunarCalendarVersion in 2.4.2. A new event at the very same civil
        // instant must not be interpreted using the old rules.
        object Legacy(string uuid, int year, int month, int day, int? offset = 480,
            CalendarTypes calendar = lunar, LoopTypes loopType = LoopTypes.None) => new
        {
            uuid, calendar, loopType, name = "Test " + uuid,
            dateTime = new { year, month, day, hour = 23, minute = 59, second = 59, timeZoneDelta = offset }
        };
        byte[] input = JsonSerializer.SerializeToUtf8Bytes(new[]
        {
            Legacy("new-year", 1916, 2, 4, -300, loopType: LoopTypes.Years),
            Legacy("missing-day", 1916, 2, 3, null),
            Legacy("missing-leap", -714, 2, 27, 840),
            Legacy("gregorian", 1916, 2, 4, calendar: CalendarTypes.Gregorian),
            Legacy("same", 1929, 2, 10),
            Legacy("monthly", 1916, 2, 4, 345, loopType: LoopTypes.Months),
            Legacy("single", 1914, 11, 18, null)
        }, EventFile.Json);
        var oldFile = EventFile.Read(new MemoryStream(input), out bool legacy);
        Check(legacy);
        var events = oldFile.Events;
        var old = events[0];
        Check(old.Start.GetJulianSecond() == new MyDateTime(1916, 2, 3, 23, 59, 59, -300).GetJulianSecond());
        Check(EventDateFields.FromDate(old.Start, lunar) == (1916, 1, 1));
        Check(old.dateTime.day == 4 && old.MissingLunarDate == null);
        Check(events[1].MissingLunarDate == (1915, 12, 30) && events[1].Start.day == 3);
        Check(events[2].MissingLunarDate == (-714, 101, 1) && events[2].Start.day == 27);
        Check(events[3].Start.day == 4 && events[4].Start.day == 10);
        Check(events[6].Start.day == 17 && events[6].Start.timeZoneDelta == null);
        var now = new MyDateTime(2027, 1, 1, timeZoneDelta: 0);
        Check(old.GetDestinationJulian(now, now.GetJulianSecond()) ==
            new MyDateTime(2027, 2, 6, 23, 59, 59, -300).GetJulianSecond());
        Check(events[5].GetDestinationJulian(now, now.GetJulianSecond()) ==
            new MyDateTime(2027, 1, 8, 23, 59, 59, 345).GetJulianSecond());

        var notices = new LunarMigrationNotices(folder);
        var pending = notices.Pending(events);
        Check(pending.SequenceEqual([events[1], events[2]]));
        Check(LunarMigrationNotices.Describe(pending[0], CultureInfo.GetCultureInfo("zh-CN")) ==
            ("1915年腊月三十", "1916年正月初一", "1916-02-03 23:59:59"));
        foreach (var language in LanguageManager.languages)
        {
            var dates = LunarMigrationNotices.Describe(pending[1], CultureInfo.GetCultureInfo(language.id));
            Check(dates.Before.Length > 0 && dates.After != dates.Before);
        }
        Check(events[1].dateTime.timeZoneDelta == null);
        notices.Acknowledge(pending);
        var imported = EventFile.ReadImport(new MemoryStream(input));
        Check(new LunarMigrationNotices(folder).Pending(imported).Length == 0);
        Check(notices.Pending([events[1].WithNewId()]).Length == 1);

        var created = new Event { calendar = lunar, dateTime = old.Start.Clone() };
        var modern = new Event { calendar = lunar, dateTime = new MyDateTime(2027, 2, 6) };
        Check(!JsonSerializer.Serialize(modern, EventFile.Json).Contains("lunarCalendarVersion"));
        using var export = new MemoryStream();
        EventFile.WriteExport(export, [old, created]);
        export.Position = 0;
        var reread = EventFile.ReadImport(export);
        Check(reread.All(e => e.Start.day == 3 && e.MissingLunarDate == null));
        Check(reread[0].uuid == old.uuid && reread[1].lunarCalendarVersion == 2);

        // A legacy snapshot can arrive after startup. A refresh, another device
        // and a format 2 save must not repeat the shift or upload a spurious edit.
        var address = new SyncAddress { Site = "note.ms", PageName = "offline", Key = new byte[32] };
        var page = new MemorySite { Text = address.Encode(new EventSnapshot { Events = events, Timestamp = 123 }) };
        var path = Path.Combine(folder, "lunar.json");
        var workspace = new Workspace("Lunar", path, createSite: (_, _) => page);
        workspace.SetAddresses([address]);
        Check(await workspace.SyncAsync(default) == null);
        Check(workspace.Events[0].Start.day == 3 && workspace.Events[1].MissingLunarDate == (1915, 12, 30));
        Check(await workspace.SyncAsync(default) == null && page.Writes == 0);
        workspace.SaveEvents([.. workspace.Events, created]);
        Check(await workspace.SyncAsync(default) == null && page.Writes == 1);
        var second = address.Decode(page.Text);
        Check(second.DeletedUuids.Count == 0 && second.Events[0].uuid == old.uuid);
        Check(second.Events.First().Start.day == 3 && second.Events.Last().MissingLunarDate == null);
        using var saved = File.OpenRead(path);
        var loaded = EventFile.Read(saved, out legacy);
        Check(!legacy && loaded.Events[0].Start.day == 3 && loaded.Events.Last().Start.day == 3);
        Check(new SyncVersion(loaded, "saved").SameAs(new SyncVersion(second, "page")));
        Console.WriteLine("PASS legacy lunar dates, missing days and leap months, notices, import and sync");
    }
}
