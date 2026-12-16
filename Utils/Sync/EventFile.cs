using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DaysCounter2.Utils;

// The only data shared with a remote page. Credentials belong exclusively to WorkspaceFile.
internal class EventSnapshot
{
    [JsonRequired] public int FormatVersion { get; init; } = 2;
    [JsonRequired] public long Timestamp { get; init; }
    [JsonRequired] public List<Event> Events { get; init; } = [];
    [JsonRequired] public HashSet<string> DeletedUuids { get; init; } = [];

    public static long NextTime(long after) => Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), checked(after + 1));
}

internal sealed class WorkspaceFile : EventSnapshot
{
    public List<SyncAddress> SyncServers { get; init; } = [];
    // Local proof of a shared state. Never included in a page or format 1 export.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MergeBase { get; init; }

    public static WorkspaceFile From(EventSnapshot content, IEnumerable<SyncAddress> servers, string? mergeBase = null) => new()
    {
        Events = content.Events, Timestamp = content.Timestamp, DeletedUuids = content.DeletedUuids,
        SyncServers = servers.ToList(), MergeBase = mergeBase
    };
}

internal static class EventFile
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IncludeFields = true
    };

    public static WorkspaceFile Read(Stream stream, out bool legacy)
    {
        using var document = JsonDocument.Parse(stream);
        JsonElement root = document.RootElement;
        legacy = root.ValueKind == JsonValueKind.Array;
        if (legacy)
        {
            var events = root.Deserialize<List<Event>>(Json) ?? throw new InvalidDataException();
            ValidateEvents(events);
            return new WorkspaceFile { Events = events };
        }
        var data = root.Deserialize<WorkspaceFile>(Json) ?? throw new InvalidDataException();
        Validate(data);
        if (data.SyncServers == null || data.SyncServers.Any(a => a == null || !a.Valid)
            || data.SyncServers.DistinctBy(a => (a.Site, a.PageName)).Count() != data.SyncServers.Count)
            throw new InvalidDataException();
        return data;
    }

    public static List<Event> ReadImport(Stream stream)
    {
        // Imports never attach a page, copy its key or apply someone else's deletions.
        using var document = JsonDocument.Parse(stream);
        JsonElement root = document.RootElement;
        List<Event> events;
        if (root.ValueKind == JsonValueKind.Array)
            events = root.Deserialize<List<Event>>(Json) ?? throw new InvalidDataException();
        else
        {
            var snapshot = root.Deserialize<EventSnapshot>(Json) ?? throw new InvalidDataException();
            if (snapshot.FormatVersion != 2 || snapshot.Events == null || snapshot.DeletedUuids == null)
                throw new InvalidDataException();
            events = snapshot.Events.Where(e => e != null && !snapshot.DeletedUuids.Contains(e.uuid)).ToList();
        }
        events = events.DistinctBy(e => e?.uuid).ToList();
        ValidateEvents(events);
        return events;
    }

    public static void WriteExport(Stream stream, List<Event> events)
    {
        // Keep the original format (including its color representation) for old clients.
        if (stream.CanSeek)
        {
            stream.Position = 0;
            stream.SetLength(0);
        }
        new DataContractJsonSerializer(typeof(List<Event>)).WriteObject(stream, events);
    }

    internal static void Validate(EventSnapshot data)
    {
        if (data.FormatVersion != 2 || data.Timestamp < 0 || data.Timestamp >= DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()
            || data.DeletedUuids == null || data.DeletedUuids.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException();
        ValidateEvents(data.Events);
        if (data.Events.Any(e => data.DeletedUuids.Contains(e.uuid)))
            throw new InvalidDataException();
    }

    private static void ValidateEvents(List<Event> events)
    {
        var seen = new HashSet<string>();
        if (events == null || events.Any(e => e == null || string.IsNullOrWhiteSpace(e.uuid) || !seen.Add(e.uuid)
            || e.name == null || e.dateTime?.IsValidData() != true || !Enum.IsDefined(e.calendar)
            || e.dateTime.year > EventDateFields.LastGregorianYear || e.dateTime.timeZoneDelta is < -1440 or > 1440
            || !Enum.IsDefined(e.loopType) || (e.loopType != LoopTypes.None && e.loopValue is < 1 or > 9999)))
            throw new InvalidDataException();
    }

    public static void BackupLegacy(string path)
    {
        if (!File.Exists(path)) return;
        using var source = File.OpenRead(path);
        using var reader = new StreamReader(source);
        int c;
        do { c = reader.Read(); } while (c >= 0 && char.IsWhiteSpace((char)c));
        if (c != '[') return;
        string backup = path + ".format1.bak";
        if (File.Exists(backup))
        {
            source.Position = 0;
            using var previous = File.OpenRead(backup);
            byte[] hash = SHA256.HashData(source);
            if (hash.SequenceEqual(SHA256.HashData(previous))) return;
            // If an older app later saves a different format 1 file, back up that
            // revision too, but don't create another copy each time it is opened.
            backup = path + "." + Convert.ToHexString(hash, 0, 12) + ".format1.bak";
            if (File.Exists(backup))
            {
                using var revision = File.OpenRead(backup);
                if (hash.SequenceEqual(SHA256.HashData(revision))) return;
                backup = path + "." + Guid.NewGuid().ToString("N") + ".format1.bak";
            }
        }
        File.Copy(path, backup, overwrite: false);
    }

    // Write in the same directory so neither a failed write nor a full disk truncates the original.
    public static void AtomicWrite(string path, Action<Stream> write, bool replace = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(temp, options))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, replace);
        }
        finally { File.Delete(temp); }
    }

    internal static bool IsFileError(Exception ex) => ex is IOException or InvalidDataException or JsonException
        or UnauthorizedAccessException or SerializationException or InvalidOperationException;
}
