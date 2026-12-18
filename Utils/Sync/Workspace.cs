using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using DaysCounter2.Utils.Sync;

namespace DaysCounter2.Utils;

internal sealed partial class Workspace(string name, string filePath, bool isDefault = false, bool isFile = false,
    Func<string, HttpClient, ISyncSite>? createSite = null, TimeProvider? timeProvider = null)
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    private WorkspaceFile data = new();
    private bool loaded, deleted;
    private byte[]? fileHash;
    private readonly SemaphoreSlim syncGate = new(1, 1);
    public string Name => IsFile ? WorkspaceText.Get("FileWorkspace", FilePath) : name;
    public string FilePath { get; } = filePath;
    public bool IsDefault { get; } = isDefault;
    public bool IsFile { get; } = isFile;
    public IReadOnlyList<SyncAddress> Addresses => data.SyncServers;
    public List<Event> Events => data.Events;
    public override string ToString() => Name;

    internal void Create()
    {
        Store(new WorkspaceFile(), create: true);
        loaded = true;
    }

    public void Load()
    {
        if (deleted) throw new InvalidOperationException();
        if (loaded) return;
        if (File.Exists(FilePath) || IsFile)
        {
            using var input = File.OpenRead(FilePath);
            var record = EventFile.Read(input, out bool legacy);
            // Legacy records have no timestamp. Use their last saved time, keeping zero
            // for an empty workspace so it can pull its first snapshot from any device.
            data = legacy && record.Events.Count > 0
                ? new WorkspaceFile
                {
                    Events = record.Events,
                    Timestamp = Math.Max(0, new DateTimeOffset(File.GetLastWriteTimeUtc(FilePath)).ToUnixTimeMilliseconds())
                }
                : record;
            input.Position = 0;
            fileHash = SHA256.HashData(input);
        }
        loaded = true;
    }

    internal void MarkDeleted() => deleted = true;

    // A second window or external editor may have replaced the file since we opened it.
    private void CheckFile()
    {
        if (fileHash == null) return;
        using var stream = File.OpenRead(FilePath);
        if (!CryptographicOperations.FixedTimeEquals(fileHash, SHA256.HashData(stream)))
            throw new IOException("The workspace changed on disk.");
    }

    private void Store(WorkspaceFile next, bool create = false)
    {
        if (deleted || (!loaded && !create)) throw new InvalidOperationException();
        EventFile.Validate(next);
        CheckFile();
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(next, EventFile.Json);
        EventFile.AtomicWrite(FilePath, stream => stream.Write(bytes), replace: fileHash != null);
        fileHash = SHA256.HashData(bytes);
        data = next;
    }

    public void SaveEvents(List<Event> updated)
    {
        Load();
        var live = updated.Select(e => e.uuid).ToHashSet();
        var deletedIds = new HashSet<string>(data.DeletedUuids);
        deletedIds.UnionWith(Events.Select(e => e.uuid).Where(id => !live.Contains(id)));
        // Re-importing an explicitly deleted event is a new addition, never undo a tombstone.
        var next = new WorkspaceFile
        {
            Events = updated.Select(e => deletedIds.Contains(e.uuid) ? e.WithNewId() : e).ToList(),
            DeletedUuids = deletedIds,
            Timestamp = EventSnapshot.NextTime(data.Timestamp),
            SyncServers = data.SyncServers,
            MergeBase = data.MergeBase
        };
        Store(next);
        foreach (var address in Addresses)
            if (address.Status is SyncStatus.Latest or SyncStatus.Syncing) address.Status = SyncStatus.Outdated;
        SetActivity(SyncActivity.Pending);
        AutoSyncRequested?.Invoke();
    }

    public void SetAddresses(IEnumerable<SyncAddress> addresses)
    {
        Load();
        var next = WorkspaceFile.From(data, addresses);
        if (next.SyncServers.Any(a => !a.Valid)
            || next.SyncServers.DistinctBy(a => (a.Site, a.PageName)).Count() != next.SyncServers.Count)
            throw new ArgumentException(nameof(addresses));
        if (next.SyncServers.SequenceEqual(Addresses)) return;
        bool interrupted = Activity == SyncActivity.Syncing;
        Store(next);
        if (Addresses.Count == 0 || Addresses.Any(a => a.Status == SyncStatus.Unknown))
            SetActivity(SyncActivity.Pending);
        else if (interrupted)
        {
            // Removing an address invalidates an in-flight snapshot. Finish the
            // pending edit on the remaining addresses instead of losing the upload.
            SetActivity(SyncActivity.Pending);
            AutoSyncRequested?.Invoke();
        }
        else if (Activity != SyncActivity.Conflict) ReportResult();
    }
}
