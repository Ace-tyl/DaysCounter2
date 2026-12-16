using System;
using System.Threading;
using System.Threading.Tasks;

namespace DaysCounter2.Utils;

// Keep requests tied to the workspace which owns the edit. Opening settings only
// defers modal prompts. It must never cancel the read, write or verification.
internal sealed class WorkspaceAutoSync(Action refresh, Action<string> showStatus,
    Action<string> showError, Func<Workspace, SyncConflict, Task> resolve, TimeProvider? timeProvider = null)
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    private long lastFinished;
    private TimeSpan pollDelay;
    private int quietRounds;
    private Workspace? active;
    private CancellationTokenSource lifetime = new();
    private bool inSettings, deferredConflict;
    private int requestId;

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
            Request();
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
        bool retryConflict = deferredConflict && workspace.Activity == SyncActivity.Conflict;
        deferredConflict = false;
        if (changed || retryConflict) Request();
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
        showStatus(key == null ? "" : WorkspaceText.Get(key));
    }

    private void Request()
    {
        quietRounds = 0;
        Run();
    }

    private async void Run()
    {
        var workspace = active;
        if (workspace == null || workspace.Addresses.Count == 0) return;
        int id = ++requestId;
        var token = lifetime.Token;
        var before = workspace.Events;
        bool Current() => id == requestId && workspace == active && !token.IsCancellationRequested;
        try
        {
            var conflict = await workspace.AutoSyncAsync(token);
            if (conflict != null && Current())
            {
                if (inSettings) deferredConflict = true;
                else await resolve(workspace, conflict);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (Current() && !inSettings)
                showError(WorkspaceText.Get(EventFile.IsFileError(ex) ? "FileError" : "SyncFailed"));
        }
        finally
        {
            if (Current() && !inSettings && workspace.Events != before) refresh();
        }
    }
}
