using System.Globalization;
using System.Runtime.CompilerServices;
using DaysCounter2.Lang;
using DaysCounter2.Utils;

internal static class ManualSyncChecks
{
    internal static void Run(string folder)
    {
        var previous = Resources.Culture;
        try
        {
            Resources.Culture = CultureInfo.InvariantCulture;
            CheckStatusAndEdits(folder);
            CheckWorkspaceSwitch(folder);
            CheckConflict(folder);
        }
        finally
        {
            Resources.Culture = previous;
        }
        Console.WriteLine("PASS manual synchronization, localized time, rapid clicks, queued edits and conflicts");
    }

    private static void CheckStatusAndEdits(string folder)
    {
        var clock = new SyncClock();
        var page = new MemorySite();
        var mirror = new MemorySite();
        var address = Address("manual");
        var backup = Address("manual-backup");
        var workspace = new Workspace("Manual", Path.Combine(folder, "manual.json"),
            createSite: (_, _) => new MemoryPages(new() { [address.Path] = page, [backup.Path] = mirror }),
            timeProvider: clock);
        workspace.SetAddresses([address, backup]);
        var states = new List<string>();
        var errors = new List<string>();
        var controller = Controller(states, errors, clock);
        controller.SyncNow();
        Check(states.Count == 0);

        controller.Activate(workspace);
        Check(workspace.LastSuccessfulSync == clock.GetUtcNow());
        Check(states.Last() == Complete("11:45:14"));

        int reads = page.Reads;
        clock.Advance(1);
        page.OnRead = _ =>
        {
            for (int click = 0; click < 8; click++)
                controller.SyncNow();
        };
        controller.SyncNow();
        page.OnRead = null;
        Check(page.Reads == reads + 1);
        Check(states.Last() == Complete("11:45:15"));

        var lastComplete = workspace.LastSuccessfulSync;
        clock.Advance(1);
        mirror.Text = "Foreign content";
        controller.SyncNow();
        Check(states.Last() == WorkspaceText.Get("SyncPartial"));
        Check(workspace.LastSuccessfulSync == lastComplete);
        workspace.SetAddresses([address]);
        Check(states.Last() == Complete("11:45:15"));
        Check(workspace.LastSuccessfulSync == lastComplete);

        var newest = MakeEvent("Latest edit");
        int writes = page.Writes;
        reads = page.Reads;
        page.OnRead = _ =>
        {
            page.OnRead = null;
            workspace.SaveEvents([MakeEvent("Superseded edit")]);
            workspace.SaveEvents([newest]);
            controller.SyncNow();
        };
        clock.Advance(1);
        controller.SyncNow();
        Check(page.Reads == reads + 4 && page.Writes == writes + 1);
        Check(address.Decode(page.Text).Events.Single().uuid == newest.uuid);
        Check(states.Last() == Complete("11:45:17"));
        Check(workspace.LastSuccessfulSync == clock.GetUtcNow());

        Resources.Culture = CultureInfo.GetCultureInfo("ar");
        clock.Advance(1);
        controller.SyncNow();
        Check(states.Last() == Complete("١١:٤٥:١٨"));
        Resources.Culture = CultureInfo.GetCultureInfo("fa-IR");
        clock.Advance(1);
        controller.SyncNow();
        Check(states.Last() == Complete("۱۱:۴۵:۱۹"));
        Resources.Culture = CultureInfo.InvariantCulture;

        var reopened = new Workspace(workspace.Name, workspace.FilePath);
        reopened.Load();
        Check(reopened.LastSuccessfulSync == null);
        workspace.SetAddresses([]);
        int readsWithNoAddresses = page.Reads;
        controller.SyncNow();
        Check(states.Last() == "" && page.Reads == readsWithNoAddresses);
        Check(errors.Count == 0);
        controller.Stop();
    }

    private static void CheckWorkspaceSwitch(string folder)
    {
        var clock = new SyncClock();
        var firstPage = new MemorySite();
        var secondPage = new MemorySite();
        var first = new Workspace("First", Path.Combine(folder, "manual-first.json"),
            createSite: (_, _) => firstPage, timeProvider: clock);
        var second = new Workspace("Second", Path.Combine(folder, "manual-second.json"),
            createSite: (_, _) => secondPage, timeProvider: clock);
        first.SetAddresses([Address("manual-first")]);
        second.SetAddresses([Address("manual-second")]);
        var states = new List<string>();
        var errors = new List<string>();
        var controller = Controller(states, errors, clock);
        controller.Activate(first);

        clock.Advance(1);
        firstPage.OnRead = _ =>
        {
            firstPage.OnRead = null;
            controller.Activate(second);
            clock.Advance(1);
        };
        controller.SyncNow();
        Check(states.Last() == Complete("11:45:15"));
        Check(second.LastSuccessfulSync == clock.GetUtcNow().AddSeconds(-1));
        Check(first.LastSuccessfulSync == clock.GetUtcNow());

        states.Clear();
        clock.Advance(1);
        controller.Activate(first);
        Check(states[0] == Complete("11:45:16"));
        Check(states.Last() == Complete("11:45:17"));
        Check(errors.Count == 0);
        controller.Stop();
    }

    private static void CheckConflict(string folder)
    {
        var clock = new SyncClock();
        var page = new MemorySite();
        var address = Address("manual-conflict");
        var workspace = new Workspace("Conflict", Path.Combine(folder, "manual-conflict.json"),
            createSite: (_, _) => page, timeProvider: clock);
        var local = MakeEvent("Local");
        workspace.SaveEvents([local]);
        workspace.SetAddresses([address]);
        var states = new List<string>();
        var errors = new List<string>();
        int prompts = 0;
        WorkspaceAutoSync? controller = null;
        controller = Controller(states, errors, clock, (owner, _) =>
        {
            Check(owner == workspace);
            int reads = page.Reads;
            prompts++;
            controller!.SyncNow();
            controller.SyncNow();
            Check(page.Reads == reads);
            return Task.CompletedTask;
        });
        controller.Activate(workspace);
        var lastComplete = workspace.LastSuccessfulSync;
        var opposing = MakeEvent("Remote").WithId(local.uuid);
        page.Text = address.Encode(new EventSnapshot
        {
            Events = [opposing], Timestamp = address.Decode(page.Text).Timestamp + 1
        });
        int writes = page.Writes;
        page.OnRead = _ =>
        {
            page.OnRead = null;
            controller.EnterSettings();
        };
        controller.SyncNow();
        Check(states.Last() == WorkspaceText.Get("SyncNeedsReview") && prompts == 0);
        Check(workspace.LastSuccessfulSync == lastComplete && page.Writes == writes);
        controller.SyncNow();
        Check(prompts == 0);
        controller.Activate(workspace);
        Check(prompts == 1);
        controller.SyncNow();
        Check(prompts == 2 && page.Writes == writes && errors.Count == 0);
        controller.Stop();
    }

    private static WorkspaceAutoSync Controller(List<string> states, List<string> errors, SyncClock clock,
        Func<Workspace, SyncConflict, Task>? resolve = null) => new(() => { }, states.Add, errors.Add,
        resolve ?? ((_, _) => throw new InvalidOperationException("Unexpected conflict")), clock);

    private static string Complete(string time) => WorkspaceText.Get("SyncComplete") + " · " + time;

    private static SyncAddress Address(string name) => new() { Site = "note.ms", PageName = name, Key = new byte[32] };

    private static Event MakeEvent(string name) => new() { name = name, dateTime = new MyDateTime(2028, 1, 1, timeZoneDelta: 0) };

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? message = null)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class SyncClock : TimeProvider
    {
        private DateTimeOffset current = new(2026, 12, 17, 3, 45, 14, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone { get; } =
            TimeZoneInfo.CreateCustomTimeZone("UTC+08", TimeSpan.FromHours(8), "UTC+08", "UTC+08");
        public override long TimestampFrequency => 1;
        public override long GetTimestamp() => current.ToUnixTimeSeconds();
        public override DateTimeOffset GetUtcNow() => current;
        internal void Advance(int seconds) => current = current.AddSeconds(seconds);
    }
}
