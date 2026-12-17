using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DaysCounter2.Utils.Sync;

namespace DaysCounter2.Utils;

internal enum SyncActivity { None, Pending, Syncing, Complete, Partial, Failed, Conflict }

internal sealed partial class Workspace
{
    public event Action? SyncStateChanged;
    public event Action? AutoSyncRequested;
    public SyncActivity Activity { get; private set; }
    public bool LastSyncChanged { get; private set; }
    public DateTimeOffset? LastSuccessfulSync { get; private set; }

    private void SetActivity(SyncActivity activity)
    {
        Activity = Addresses.Count == 0 ? SyncActivity.None : activity;
        SyncStateChanged?.Invoke();
    }

    private void ReportResult(bool syncFinished = false)
    {
        int current = Addresses.Count(a => a.Status == SyncStatus.Latest);
        if (syncFinished && current > 0 && current == Addresses.Count)
            LastSuccessfulSync = clock.GetUtcNow();
        SetActivity(current == Addresses.Count ? SyncActivity.Complete :
            current > 0 ? SyncActivity.Partial : SyncActivity.Failed);
    }

    // A fresh cookie jar per address keeps each site's authenticated session isolated.
    private PageClient Connect(SyncAddress address) => new(address, createSite ?? CreateSite);

    private static ISyncSite CreateSite(string site, HttpClient http) => site switch
    {
        "Jian.la" => new JianSite(http),
        "Rentry" => new RentrySite(http),
        "note.ms" => new NoteMsSite(http),
        _ => throw new ArgumentException(nameof(site))
    };

    private sealed class PageClient : IDisposable
    {
        private static readonly string AppVersion = typeof(Workspace).Assembly.GetName().Version!.ToString(2);
        private readonly HttpClient http;
        private readonly ISyncSite site;
        internal SyncAddress Address { get; }
        private SitePage? page;
        public SyncVersion? Version { get; private set; }
        public bool Readable => page != null;

        public PageClient(SyncAddress address, Func<string, HttpClient, ISyncSite> create)
        {
            Address = address;
            http = new HttpClient(new HttpClientHandler
            {
                AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All
            })
            {
                DefaultRequestVersion = HttpVersion.Version20,
                DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
                Timeout = TimeSpan.FromSeconds(16), MaxResponseContentBufferSize = 4 * 1024 * 1024
            };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"DaysCounter2/{AppVersion} (+https://github.com/Ace-tyl/DaysCounter2)");
            http.DefaultRequestHeaders.Accept.ParseAdd("text/html, application/xhtml+xml, application/json, */*");
            site = create(address.Site, http);
        }

        private Task<SitePage> Get(CancellationToken ct) => site.ReadAsync(Address.Path, Address.SitePassword, ct);

        public async Task ReadAsync(CancellationToken ct, bool retry)
        {
            try
            {
                SitePage result;
                try { result = await Get(ct).ConfigureAwait(false); }
                catch (Exception ex) when (retry && !ct.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
                {
                    await Task.Delay(800, ct).ConfigureAwait(false);
                    result = await Get(ct).ConfigureAwait(false);
                }
                // Validate before recording a page as writable. A failed read is never an empty record.
                Version = result.Text.Length == 0 ? null : new SyncVersion(Address.Decode(result.Text), Address.ToString());
                page = result;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (SitePasswordException) { throw new SyncAddressException(SyncProblem.Password); }
            catch (SiteOccupiedException) { throw new SyncAddressException(SyncProblem.Occupied); }
            catch (SyncAddressException) { throw; }
            catch (Exception) { throw new SyncAddressException(SyncProblem.Unavailable); }
        }

        public async Task ProbeAsync(CancellationToken ct)
        {
            try { await ReadAsync(ct, retry: true).ConfigureAwait(false); }
            catch (SyncAddressException) { Address.Status = SyncStatus.Failed; }
        }

        private async Task<SitePage> RecheckAsync(CancellationToken ct)
        {
            try { return await Get(ct).ConfigureAwait(false); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception) { throw new SyncAddressException(SyncProblem.Unavailable); }
        }

        public async Task<bool> ReplaceAsync(string text, CancellationToken ct, Func<bool>? stillCurrent = null)
        {
            if (page == null) return false;
            // Re-read before posting, and pass the site's freshest conditional-write token.
            SitePage before = await RecheckAsync(ct);
            if (before.Text != page.Text || stillCurrent?.Invoke() == false) return false;
            ct.ThrowIfCancellationRequested();
            await site.WriteAsync(Address.Path, Address.SitePassword, before, text, ct).ConfigureAwait(false);
            // A successful HTTP status alone does not prove that the page was saved.
            return (await RecheckAsync(ct).ConfigureAwait(false)).Text == text;
        }

        public void Dispose() => http.Dispose();
    }

    public async Task<SyncAddress> CheckAddressAsync(string site, string pageName, string password, CancellationToken ct)
    {
        SyncAddress address;
        try { address = await Task.Run(() => SyncAddress.Create(site, pageName, password), ct); }
        finally { password = string.Empty; }
        ct.ThrowIfCancellationRequested();
        using var client = Connect(address);
        await client.ReadAsync(ct, retry: false);
        return address;
    }

    public async Task<bool> ReleaseAsync(SyncAddress address, string password, CancellationToken ct)
    {
        // Reconfirm the original page password locally before making any request.
        try
        {
            if (!await Task.Run(() => address.MatchesPassword(password), ct))
                throw new SyncAddressException(SyncProblem.Password);
        }
        finally { password = string.Empty; }
        await syncGate.WaitAsync(ct);
        try
        {
            if (Addresses.Contains(address)) SetAddresses(Addresses.Where(a => a != address));
            using var client = Connect(address);
            await client.ReadAsync(ct, retry: false);
            return client.Version == null || await client.ReplaceAsync("", ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return false; }
        finally { syncGate.Release(); }
    }

    // A newer edit may already have queued its own sync while we waited for an
    // in-flight write to finish. Only the most recent queued snapshot needs a turn.
    public Task<SyncConflict?> AutoSyncAsync(CancellationToken ct) => Synchronize(null, null, ct, data);
    public Task<SyncConflict?> SyncAsync(CancellationToken ct) => Synchronize(null, null, ct);
    public Task<SyncConflict?> ResolveAsync(SyncConflict conflict, SyncVersion chosen, CancellationToken ct) =>
        Synchronize(conflict, chosen, ct);

    private async Task<SyncConflict?> Synchronize(SyncConflict? previous, SyncVersion? choice, CancellationToken ct, WorkspaceFile? expected = null)
    {
        await syncGate.WaitAsync(ct);
        try
        {
            if (expected != null && (deleted || data != expected)) return null;
            Load();
            if (Addresses.Count == 0) return null;
            LastSyncChanged = false;
            foreach (var address in Addresses) address.Status = SyncStatus.Syncing;
            SetActivity(SyncActivity.Syncing);
            CheckFile();
            // Always compare again on resolution. A device can edit while the dialog is open.
            for (int attempt = 0; attempt < 2; attempt++)
            {
                WorkspaceFile initial = data;
                var clients = Addresses.Select(Connect).ToList();
                try
                {
                    // A file workspace may contain many addresses. Bound the number
                    // of concurrent requests while still checking independent mirrors.
                    foreach (var batch in clients.Chunk(4))
                    {
                        ct.ThrowIfCancellationRequested();
                        await Task.WhenAll(batch.Select(c => c.ProbeAsync(ct)));
                    }
                    ct.ThrowIfCancellationRequested();
                    if (deleted || data != initial) return null;
                    var mirrors = clients.Select(c => c.Version).OfType<SyncVersion>().ToList();
                    var local = new SyncVersion(initial, WorkspaceText.Get("Local")).ForSync(mirrors);
                    var heads = SyncVersion.Heads(mirrors.Prepend(local));
                    SyncConflict Review(SyncConflict pending)
                    {
                        foreach (var page in clients.Where(c => c.Readable))
                            page.Address.Status = page.Version != null && heads.Any(page.Version.SameAs)
                                ? SyncStatus.Latest : SyncStatus.Outdated;
                        SetActivity(SyncActivity.Conflict);
                        return pending;
                    }

                    SyncVersion winner;
                    if (previous != null && choice != null)
                    {
                        // Recheck even if every other branch disappeared while the user
                        // was reviewing the preview. Never apply a stale confirmation.
                        if (!previous.Matches(heads, local))
                            return Review(new SyncConflict(heads, local));
                        winner = new SyncVersion(previous.Merge(choice), WorkspaceText.Get("Local"));
                        if (previous.Stage(choice, winner) is { } next) return Review(next);
                    }
                    else if (heads.Count > 1)
                    {
                        var conflict = new SyncConflict(heads, local);
                        var merged = conflict.TryAutoMerge(initial.MergeBase);
                        if (merged == null) return Review(conflict);
                        winner = new SyncVersion(merged, WorkspaceText.Get("Local"));
                    }
                    else winner = heads[0];

                    if (!winner.SameAs(local))
                    {
                        // The shared snapshot is also used for uploads. Restore private
                        // deletions only on the local copy, without rolling its clock back.
                        var saved = new WorkspaceFile
                        {
                            Events = winner.Events,
                            Timestamp = Math.Max(initial.Timestamp, winner.Data.Timestamp),
                            DeletedUuids = [.. initial.DeletedUuids, .. winner.Data.DeletedUuids],
                            SyncServers = initial.SyncServers
                        };
                        Store(saved);
                        LastSyncChanged = true;
                    }
                    WorkspaceFile sending = data;
                    bool changed = false;
                    bool StillCurrent()
                    {
                        if (deleted || data != sending) return false;
                        CheckFile();
                        return true;
                    }
                    foreach (var client in clients.Where(c => c.Readable))
                    {
                        if (deleted || data != sending) return null;
                        if (client.Version?.SameAs(winner) == true)
                        {
                            client.Address.Status = SyncStatus.Latest;
                            continue;
                        }
                        client.Address.Status = SyncStatus.Syncing;
                        try
                        {
                            bool written = await client.ReplaceAsync(client.Address.Encode(winner.Data), ct, StillCurrent);
                            if (deleted || data != sending) return null;
                            client.Address.Status = written ? SyncStatus.Latest : SyncStatus.Outdated;
                            LastSyncChanged |= written;
                            changed |= !written;
                        }
                        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                        catch (SyncAddressException) { client.Address.Status = SyncStatus.Failed; }
                        catch (Exception) { client.Address.Status = SyncStatus.Outdated; }
                    }
                    if (!changed)
                    {
                        if (deleted || data != sending) return null;
                        if (winner.Data.DeletedUuids.Count > 0 && Addresses.All(a => a.Status == SyncStatus.Latest))
                        {
                            string fingerprint = winner.Fingerprint(winner.Live.Keys);
                            if (data.MergeBase != fingerprint)
                                Store(WorkspaceFile.From(data, Addresses, fingerprint));
                        }
                        ReportResult(syncFinished: true);
                        return null;
                    }
                    previous = null;
                    choice = null;
                }
                finally
                {
                    foreach (var client in clients) client.Dispose();
                }
            }
            ReportResult(syncFinished: true);
            return null;
        }
        catch
        {
            if (Activity == SyncActivity.Syncing)
            {
                foreach (var address in Addresses.Where(a => a.Status == SyncStatus.Syncing))
                    address.Status = SyncStatus.Outdated;
                SetActivity(ct.IsCancellationRequested ? SyncActivity.Pending : SyncActivity.Failed);
            }
            throw;
        }
        finally { syncGate.Release(); }
    }
}
