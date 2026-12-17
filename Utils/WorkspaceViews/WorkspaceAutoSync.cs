using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace DaysCounter2.Utils;

// Keep requests tied to the workspace which owns the edit. Opening settings only
// defers modal prompts. It must never cancel the read, write or verification.
internal sealed class WorkspaceAutoSync(Action refresh, Action<string> showStatus,
    Action<string> showError, Func<Workspace, SyncConflict, Task> resolve, TimeProvider? timeProvider = null)
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    private readonly Dictionary<Workspace, SyncRequest> running = new();
    private long lastFinished;
    private TimeSpan pollDelay;
    private int quietRounds;
    private Workspace? active;
    private CancellationTokenSource lifetime = new();
    private bool inSettings;
    private Workspace? deferredConflict;

    private sealed class SyncRequest(CancellationToken token)
    {
        internal CancellationToken Token { get; } = token;
        internal bool NeedsAnotherPass { get; set; }
    }

    public void EnterSettings() => inSettings = true;

    // Called by the existing UI clock, which stops when Android goes into the background.
    public void PollIfDue()
    {
        if (active == null || inSettings || active.Addresses.Count == 0
            || active.Activity is not (SyncActivity.Complete or SyncActivity.Partial or SyncActivity.Failed))
            return;
        if (clock.GetElapsedTime(lastFinished) >= pollDelay) Run();
    }

    private void StateChanged()
    {
        if (active is { Activity: SyncActivity.Complete or SyncActivity.Partial or SyncActivity.Failed })
        {
            // Count from completion, using monotonic time. A successful download or
            // repair restarts the fast interval. Repeated failures also back off.
            quietRounds = active.LastSyncChanged || inSettings ? 0 : Math.Min(4, quietRounds + 1);
            int seconds = quietRounds switch { 0 or 1 => 60, 2 => 120, 3 => 240, _ => 300 };
            // Spread simultaneous clients across a small window, capped at five minutes.
            pollDelay = TimeSpan.FromSeconds(Random.Shared.Next(9 * seconds / 10, Math.Min(300, 11 * seconds / 10) + 1));
            lastFinished = clock.GetTimestamp();
        }
        UpdateStatus();
    }

    public void ResumeHome()
    {
        if (active != null && !inSettings && active.Activity != SyncActivity.Syncing)
            Run(resetDelay: true);
    }

    public void SyncNow()
    {
        if (!inSettings && active?.Activity != SyncActivity.Syncing)
            Run(resetDelay: true, manual: true);
    }

    public void Activate(Workspace workspace)
    {
        inSettings = false;
        bool changed = active != workspace;
        if (changed)
        {
            Detach();
            if (lifetime.IsCancellationRequested)
            {
                lifetime.Dispose();
                lifetime = new CancellationTokenSource();
            }
            active = workspace;
            workspace.AutoSyncRequested += Request;
            workspace.SyncStateChanged += StateChanged;
        }
        UpdateStatus();
        bool retryConflict = deferredConflict == workspace && workspace.Activity == SyncActivity.Conflict;
        deferredConflict = null;
        if (changed || retryConflict) Run(resetDelay: true);
    }

    private void Detach()
    {
        if (active == null) return;
        active.AutoSyncRequested -= Request;
        active.SyncStateChanged -= StateChanged;
        active = null;
    }

    public void Stop()
    {
        Detach();
        deferredConflict = null;
        lifetime.Cancel();
    }

    private void UpdateStatus()
    {
        string? key = active?.Activity switch
        {
            SyncActivity.Pending => "SyncPending",
            SyncActivity.Syncing => "Syncing",
            SyncActivity.Complete => "SyncComplete",
            SyncActivity.Partial => "SyncPartial",
            SyncActivity.Failed => "SyncError",
            SyncActivity.Conflict => "SyncNeedsReview",
            _ => null
        };
        string text = key == null ? "" : WorkspaceText.Get(key);
        if (active is { Activity: SyncActivity.Complete, LastSuccessfulSync: { } finished })
        {
            var local = TimeZoneInfo.ConvertTime(finished, clock.LocalTimeZone);
            text += " · " + DisplayNumbers.Format(local.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
        }
        showStatus(text);
    }

    private void Request() => Run(resetDelay: true, queueEdit: true);

    private void Run(bool resetDelay = false, bool manual = false, bool queueEdit = false)
    {
        var workspace = active;
        if (workspace == null || workspace.Addresses.Count == 0 || lifetime.IsCancellationRequested)
            return;
        if (running.TryGetValue(workspace, out var pending) && !pending.Token.IsCancellationRequested)
        {
            // A save can invalidate the snapshot in flight. Coalesce saves into one
            // follow-up pass, while repeated clicks and polling can use the current run.
            if (queueEdit)
            {
                quietRounds = 0;
                pending.NeedsAnotherPass = true;
            }
            return;
        }
        if (resetDelay) quietRounds = 0;
        var request = new SyncRequest(lifetime.Token);
        running[workspace] = request;
        RunRequest(workspace, request, manual);
    }

    private async void RunRequest(Workspace workspace, SyncRequest request, bool manual)
    {
        var token = request.Token;
        var before = workspace.Events;
        bool Current() => workspace == active && !token.IsCancellationRequested;
        try
        {
            do
            {
                request.NeedsAnotherPass = false;
                try
                {
                    var conflict = await (manual ? workspace.SyncAsync(token) : workspace.AutoSyncAsync(token));
                    if (conflict != null && Current() && !request.NeedsAnotherPass)
                    {
                        if (inSettings) deferredConflict = workspace;
                        else await resolve(workspace, conflict);
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                catch (Exception ex)
                {
                    if (Current() && !inSettings && !request.NeedsAnotherPass)
                        showError(WorkspaceText.Get(EventFile.IsFileError(ex) ? "FileError" : "SyncFailed"));
                }
                manual = false;
            } while (request.NeedsAnotherPass && !token.IsCancellationRequested && workspace.Addresses.Count > 0);
        }
        finally
        {
            if (running.TryGetValue(workspace, out var latest) && latest == request)
                running.Remove(workspace);
            if (Current() && !inSettings && workspace.Events != before) refresh();
        }
    }
}
