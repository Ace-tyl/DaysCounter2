using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace DaysCounter2.Utils.ChineseLunisolar;

// Receipts are local to this installation, including for files opened outside
// the app directory. Dismissing a notice never edits the file or a sync page.
internal sealed class LunarMigrationNotices(string folder)
{
    private readonly string path = Path.Combine(folder, "lunar-notices-v2.json");
    private HashSet<string>? seen;
    private List<Event>? checkedList;

    internal Event[] Pending(List<Event> events)
    {
        // Workspace saves and sync replace the list. Avoid scanning it every tick.
        if (events == checkedList) return [];
        checkedList = events;
        return events.Where(e => e.MissingLunarDate != null &&
            !(seen ??= Read()).Contains(e.uuid)).ToArray();
    }

    private HashSet<string> Read()
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllBytes(path)) ?? [];
        }
        catch (Exception ex) when (EventFile.IsFileError(ex)) { }
        return [];
    }

    internal void Acknowledge(Event[] shown)
    {
        seen ??= [];
        seen.UnionWith(Read());
        seen.UnionWith(shown.Select(e => e.uuid));
        try { EventFile.AtomicWrite(path, stream => JsonSerializer.Serialize(stream, seen)); }
        // A read-only profile can still dismiss the notice for this session.
        catch (Exception ex) when (EventFile.IsFileError(ex)) { }
    }

    internal static (string Before, string After, string Civil) Describe(Event item, CultureInfo language)
    {
        var old = item.MissingLunarDate!.Value;
        var start = item.Start.Clone();
        var current = CalendarDate.FromInstant(DisplayCalendarTypes.ChineseLunisolar,
            start.GetJulianSecond(), start.timeZoneDelta!.Value);
        // Format the old fields directly: they cannot be constructed in the new calendar.
        var previous = current with { Year = old.Year, Month = old.Month, Day = old.Day };
        var formatter = CalendarDateFormatter.For(language, DisplayCalendarTypes.ChineseLunisolar);
        string pattern = language.TwoLetterISOLanguageName switch
        {
            "zh" or "ja" => "yyyy年MMMDD",
            "ko" => "yyyy년 MMM DD",
            _ => "yyyy-MM-dd"
        };
        return (formatter.Format(previous, pattern), formatter.Format(current, pattern),
            start.ToString("yyyy-MM-dd HH':'mm':'ss", language));
    }
}
