using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DaysCounter2.Utils;

internal sealed class SyncVersion(EventSnapshot data, string source)
{
    internal EventSnapshot Data { get; } = data;
    public List<string> Sources { get; } = [source];
    public List<Event> Events => Data.Events;
    public DateTimeOffset Timestamp => DateTimeOffset.FromUnixTimeMilliseconds(Data.Timestamp);

    // A UUID can move only from unseen to live to deleted. Editing creates a fresh UUID.
    // Index the full event as well to detect different payloads using the same UUID.
    internal Dictionary<string, string> Live { get; } = data.Events.ToDictionary(e => e.uuid, e => JsonSerializer.Serialize(e, EventFile.Json));

    internal static string ContentOf(Event ev) => JsonSerializer.Serialize(ev.WithId(""), EventFile.Json);

    // Only compare and send a local deletion if at least one readable snapshot
    // knows that UUID. Keep the complete history on disk for mirrors that return later.
    internal SyncVersion ForSync(IReadOnlyList<SyncVersion> mirrors)
    {
        if (mirrors.Count == 0 || Data.DeletedUuids.Count == 0) return this;
        var shared = Data.DeletedUuids.Where(id =>
            mirrors.Any(m => m.Live.ContainsKey(id) || m.Data.DeletedUuids.Contains(id))).ToHashSet();
        if (shared.Count == Data.DeletedUuids.Count) return this;

        // A local-only create/delete can advance the clock past a remote addition.
        // Only discount that timestamp if the latest mirror still has every live
        // local event unchanged and knows all the remaining deletions.
        var latest = mirrors.MaxBy(m => m.Data.Timestamp)!;
        long time = Data.Timestamp;
        if (time > latest.Data.Timestamp && shared.IsSubsetOf(latest.Data.DeletedUuids)
            && Live.All(pair => latest.Live.TryGetValue(pair.Key, out var value) && pair.Value == value))
            time = latest.Data.Timestamp;

        return new SyncVersion(new EventSnapshot { Events = Events, DeletedUuids = shared, Timestamp = time }, Sources[0]);
    }

    // Ignore list order, clock differences and all local settings. Comparing the
    // shared events and deletions prevents two concurrent edits to one original
    // from looking like two independent additions over an older deletion history.
    internal string Fingerprint(IEnumerable<string> ids)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(Data.DeletedUuids.Order(StringComparer.Ordinal)));
        foreach (var id in ids.Order(StringComparer.Ordinal))
            hash.AppendData(Encoding.UTF8.GetBytes(Live[id]));
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    internal bool SameAs(SyncVersion other) =>
        Data.Timestamp == other.Data.Timestamp && Data.DeletedUuids.SetEquals(other.Data.DeletedUuids)
        && Live.Count == other.Live.Count && Live.All(pair => other.Live.TryGetValue(pair.Key, out var val) && pair.Value == val);

    internal bool CanReach(SyncVersion other) =>
        Data.Timestamp <= other.Data.Timestamp && Data.DeletedUuids.IsSubsetOf(other.Data.DeletedUuids)
        && Live.All(pair => other.Data.DeletedUuids.Contains(pair.Key)
            || (other.Live.TryGetValue(pair.Key, out var val) && pair.Value == val));

    internal static List<SyncVersion> Heads(IEnumerable<SyncVersion> versions)
    {
        var nodes = new List<SyncVersion>();
        foreach (var version in versions)
        {
            var same = nodes.FirstOrDefault(node => node.SameAs(version));
            if (same == null) nodes.Add(version);
            else same.Sources.AddRange(version.Sources);
        }
        // After identical nodes collapse, strict reachability is acyclic even on equal timestamps.
        return nodes.Where(node => !nodes.Any(other => node != other && node.CanReach(other))).ToList();
    }
}

internal sealed class SyncConflict
{
    private readonly IReadOnlyList<SyncVersion> originalHeads;
    private readonly List<SyncVersion> accepted;
    public IReadOnlyList<SyncVersion> Versions { get; }
    public SyncVersion Local { get; }
    public List<Event> LocalEvents => Local.Events;
    public bool IsStaged => accepted.Count > 1;

    internal SyncConflict(IReadOnlyList<SyncVersion> versions, SyncVersion local)
    {
        originalHeads = Versions = versions;
        Local = local;
        accepted = [local];
    }

    private SyncConflict(SyncConflict previous, SyncVersion chosen, SyncVersion preview)
    {
        originalHeads = previous.originalHeads;
        accepted = [.. previous.accepted, chosen];
        Local = preview;
        Versions = [preview, .. previous.Versions.Where(v => v != chosen && previous.CanMerge(v))];
    }

    internal bool Matches(IReadOnlyList<SyncVersion> heads, SyncVersion local) =>
        accepted[0].SameAs(local) && originalHeads.Count == heads.Count
        && heads.All(h => originalHeads.Any(h.SameAs));

    internal bool CanMerge(SyncVersion chosen) => chosen != Local && Versions.Contains(chosen);

    internal EventSnapshot? TryAutoMerge(string? mergeBase)
    {
        if (IsStaged || Versions.Count < 2) return null;
        var first = Versions[0];
        var common = first.Live.Keys.ToHashSet();
        var seen = new Dictionary<string, string>();
        foreach (var version in Versions)
        {
            if (!first.Data.DeletedUuids.SetEquals(version.Data.DeletedUuids)) return null;
            foreach (var (id, value) in version.Live)
            {
                if (seen.TryGetValue(id, out var prior) && prior != value) return null;
                seen[id] = value;
            }
            common.IntersectWith(version.Live.Keys);
            // A newer subset can indicate a clock regression or a missing deletion.
            if (Versions.Any(other => other != version && version.Live.Keys.All(other.Live.ContainsKey)))
                return null;
        }
        if (first.Data.DeletedUuids.Count > 0 && (mergeBase == null || first.Fingerprint(common) != mergeBase))
            return null;
        return Combine(Versions);
    }

    internal EventSnapshot Merge(SyncVersion chosen)
    {
        if (!CanMerge(chosen)) throw new ArgumentException(nameof(chosen));
        return Combine([.. accepted, chosen]);
    }

    // Do not commit a partial merge. A third version may still contain a different
    // value for a UUID that the first two needed to retire. Always use the originals.
    internal SyncConflict? Stage(SyncVersion chosen, SyncVersion preview) =>
        Versions.Any(v => v != chosen && CanMerge(v)) ? new SyncConflict(this, chosen, preview) : null;

    private static EventSnapshot Combine(IReadOnlyList<SyncVersion> versions)
    {
        var deleted = versions.SelectMany(v => v.Data.DeletedUuids).ToHashSet();
        var result = new List<Event>();
        var live = versions.SelectMany(v => v.Events.Select(ev => (Event: ev, Payload: v.Live[ev.uuid])));
        foreach (var group in live.GroupBy(item => item.Event.uuid))
        {
            if (deleted.Contains(group.Key)) continue;
            var distinct = group.DistinctBy(item => item.Payload).ToList();
            if (distinct.Count == 1)
            {
                result.Add(distinct[0].Event);
                continue;
            }

            // Legacy data can reuse one UUID for different events. Retire that ID
            // and preserve each distinct value with a stable replacement identity.
            deleted.Add(group.Key);
            foreach (var (ev, payload) in distinct)
            {
                byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
                string id = new Guid(digest.AsSpan(0, 16)).ToString();
                result.Add(deleted.Contains(id) || versions.Any(v => v.Live.ContainsKey(id))
                    ? ev.WithNewId() : ev.WithId(id));
            }
        }
        return new EventSnapshot
        {
            Timestamp = EventSnapshot.NextTime(versions.Max(v => v.Data.Timestamp)),
            Events = result, DeletedUuids = deleted
        };
    }
}
