using System.Runtime.CompilerServices;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.Json;
using DaysCounter2.Utils;
using DaysCounter2.Utils.Sync;

// Offline by design. Never load an application profile or a real sync site.
var scratch = Directory.CreateTempSubdirectory("dayscounter2-sync-");
try
{
    LanguageChecks.Run();
    CalendarFormatChecks.Run();
    CalendarSystemChecks.Run();
    IndianNationalChecks.Run();
    EthiopianChecks.Run();
    HistoricalLunisolarChecks.Run();
    await LunarMigrationChecks.RunAsync(scratch.FullName);
    CheckClockOffsets();
    SearchChecks.Run();
    await UpdateChecks.RunAsync(scratch.FullName);
    CheckFiles(scratch.FullName);
    CheckWorkspaces(scratch.FullName);
    CheckAppearanceSettings(scratch.FullName);
    CheckVersions();
    CheckCredentials();
    await ProviderChecks.RunAsync();
    await CheckAddingAsync(scratch.FullName);
    await CheckLocalDeletionsAsync(scratch.FullName);
    await CheckSyncAsync(scratch.FullName);
    await CheckMergeAsync(scratch.FullName);
    await CheckStagingAsync(scratch.FullName);
    await CheckExternalSyncAsync(scratch.FullName);
    CheckAutoSync(scratch.FullName);
    ManualSyncChecks.Run(scratch.FullName);
    CheckPolling(scratch.FullName);
    Console.WriteLine("All offline sync checks passed.");
}
finally
{
    scratch.Delete(recursive: true);
}

static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? message = null)
{
    if (!condition) throw new InvalidOperationException(message);
}

static T Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T error) { return error; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}");
}

static Event MakeEvent(string name) => new()
{
    name = name, dateTime = new MyDateTime(2028, 2, 29, 12, 34, 56, 345),
    loopValue = 2, loopType = LoopTypes.Years, calendar = CalendarTypes.Persian,
    customizeColor = true, color_a = 127, color_b = 153, color_g = 86, color_r = 11
};

static void CheckClockOffsets()
{
    // New York, including the two distinct occurrences of 01:30 in November.
    var summer = new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.FromHours(-4));
    var now = new MyDateTime(summer);
    var current = now.GetJulianSecond();
    var upcoming = new Event { dateTime = new MyDateTime(2026, 7, 1, 12, 30, 0, -240) };
    Check(upcoming.GetDelta(now, current) == 1800);
    upcoming.loopType = LoopTypes.Days;
    Check(upcoming.GetDelta(now, current) == 1800);

    var saved = new Event { dateTime = new MyDateTime(2026, 7, 1, 12, 30, 0, -300) };
    var original = JsonSerializer.Serialize(saved, EventFile.Json);
    Check(saved.GetDelta(now, current) == 5400);
    Check(JsonSerializer.Serialize(saved, EventFile.Json) == original);

    var spring = new DateTimeOffset(2026, 3, 8, 1, 59, 59, TimeSpan.FromHours(-5));
    var afterJump = spring.AddSeconds(1).ToOffset(TimeSpan.FromHours(-4));
    Check(new MyDateTime(afterJump).GetJulianSecond() - new MyDateTime(spring).GetJulianSecond() == 1);
    var first = new DateTimeOffset(2026, 11, 1, 1, 30, 0, TimeSpan.FromHours(-4));
    var second = first.AddHours(1).ToOffset(TimeSpan.FromHours(-5));
    Check(new MyDateTime(second).GetJulianSecond() - new MyDateTime(first).GetJulianSecond() == 3600);
    foreach (var clock in new[] { summer, spring, afterJump, first, second, summer.ToOffset(TimeSpan.FromMinutes(630)) })
    {
        var date = EventDateFields.NewEventDate(clock);
        Check(date.timeZoneDelta == clock.Offset.TotalMinutes);
        Check((date.year, date.month, date.day) == (clock.Year, clock.Month, clock.Day));
        Check((date.hour, date.minute, date.second) == (0, 0, 0));
        Check(new MyDateTime(clock).GetJulianSecond() == new MyDateTime(clock.ToUniversalTime()).GetJulianSecond());
    }
    Console.WriteLine("PASS countdown, recurrence, editor defaults, DST transitions and unchanged saved offsets");
}

static void CheckFiles(string folder)
{
    var first = MakeEvent("节日 <&> 🌙");
    var deleted = MakeEvent("Removed");
    var path = Path.Combine(folder, "legacy.json");
    var oldCodec = new DataContractJsonSerializer(typeof(List<Event>));
    using (var output = File.Create(path)) oldCodec.WriteObject(output, new List<Event> { first, deleted });
    byte[] original = File.ReadAllBytes(path);
    EventFile.BackupLegacy(path);
    EventFile.BackupLegacy(path);
    Check(File.ReadAllBytes(Directory.GetFiles(folder, "*.format1.bak").Single()).SequenceEqual(original));
    var recovered = EventFile.Read(new MemoryStream(original), out bool legacy);
    Check(legacy && recovered.Events.Count == 2);
    var saved = recovered.Events[0];
    Check(saved.name == first.name && saved.uuid == first.uuid && saved.color == first.color);
    Check(saved.calendar == first.calendar && saved.dateTime.timeZoneDelta == 345 && saved.loopValue == 2);

    var page = new SyncAddress { Site = "note.ms", PageName = "private-page", Key = new byte[32] };
    var local = WorkspaceFile.From(new EventSnapshot
    {
        Events = [first], DeletedUuids = [deleted.uuid], Timestamp = 42
    }, [page]);
    string json = JsonSerializer.Serialize(local, EventFile.Json);
    using var v2 = new MemoryStream(Encoding.UTF8.GetBytes(json));
    var current = EventFile.Read(v2, out legacy);
    Check(!legacy && current.Timestamp == 42 && current.DeletedUuids.SetEquals([deleted.uuid]));
    Check(current.SyncServers.Single().Key.SequenceEqual(page.Key));
    Check(current.SyncServers.Single().PageName == page.PageName && current.Events.Single().uuid == first.uuid);
    v2.Position = 0;
    Check(EventFile.ReadImport(v2).Single().uuid == first.uuid);
    // Imports of a contradictory live/deleted record skip that ID, never delete anything locally.
    var invalid = new EventSnapshot { Events = [first, deleted], DeletedUuids = [deleted.uuid] };
    using var overlap = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(invalid, EventFile.Json));
    Check(EventFile.ReadImport(overlap).Single().uuid == first.uuid);
    overlap.Position = 0;
    Throws<InvalidDataException>(() => EventFile.Read(overlap, out _));

    // Saving over a longer format 2 document must truncate every byte of its previous credentials.
    EventFile.WriteExport(v2, [first]);
    string export = Encoding.UTF8.GetString(v2.ToArray());
    Check(export.StartsWith('[') && !export.Contains(page.PageName) && !export.Contains(Convert.ToBase64String(page.Key)));
    Check(!export.Contains(deleted.uuid) && !export.Contains("syncServers"));
    v2.Position = 0;
    var imported = (List<Event>)oldCodec.ReadObject(v2)!;
    Check(imported.Single().uuid == first.uuid && imported[0].color == first.color);
    Throws<IOException>(() => EventFile.AtomicWrite(path, stream =>
    {
        stream.WriteByte(1);
        throw new IOException("Simulated interrupted write");
    }));
    Check(File.ReadAllBytes(path).SequenceEqual(original) && Directory.GetFiles(folder, "*.tmp").Length == 0);
    Console.WriteLine("PASS format 1 backup, format 2, import filtering, legacy export and atomic replacement");
}

static void CheckVersions()
{
    var a = MakeEvent("A");
    var b = MakeEvent("B");
    var c = MakeEvent("C");
    static SyncVersion Node(long time, List<Event> events, params string[] deleted) =>
        new(new EventSnapshot { Timestamp = time, Events = events, DeletedUuids = [.. deleted] }, $"t{time}");
    var ancestor = Node(1, [a]);
    var left = Node(2, [a, b]);
    var right = Node(2, [a, c]);
    var merged = Node(2, [c, b], a.uuid);
    Check(ancestor.CanReach(left) && !left.CanReach(ancestor));
    Check(!left.CanReach(right) && !right.CanReach(left));
    Check(SyncVersion.Heads([ancestor, left, right]).Count == 2);
    Check(SyncVersion.Heads([right, merged, left, ancestor]).Single() == merged);
    Check(merged.SameAs(Node(2, [b, c], a.uuid)));
    Check(SyncVersion.Heads([merged, Node(2, [b, c], a.uuid)]).Single().Sources.Count == 2);
    Check(!merged.CanReach(Node(3, [a, b, c]))); // deleted UUID cannot reappear
    Check(!left.CanReach(Node(3, [b]))); // disappearance without a tombstone
    Check(!left.CanReach(Node(1, [a, b, c]))); // clock regression
    var changed = MakeEvent("Changed under the old ID");
    changed.uuid = a.uuid;
    Check(!ancestor.CanReach(Node(2, [changed])));
    var competing = Node(4, [c], a.uuid);
    var conflict = new SyncConflict([left, competing], left);
    Check(conflict.TryAutoMerge(null) == null);
    Check(!conflict.CanMerge(left) && conflict.CanMerge(competing));
    Throws<ArgumentException>(() => conflict.Merge(left));
    var winner = new SyncVersion(conflict.Merge(competing), "Combined");
    Check(winner.Data.Timestamp > competing.Data.Timestamp);
    Check(winner.Events.Select(e => e.uuid).ToHashSet().SetEquals([b.uuid, c.uuid]));
    Check(winner.Data.DeletedUuids.SetEquals([a.uuid]));
    Check(left.CanReach(winner) && competing.CanReach(winner));
    Check(SyncVersion.Heads([left, competing, winner]).Single() == winner);
    var simple = new SyncConflict([left, right], left).TryAutoMerge(null)!;
    Check(simple.Events.Count == 3 && simple.Timestamp > 2);
    Check(new SyncConflict([left, Node(3, [a])], left).TryAutoMerge(null) == null);
    Check(new SyncConflict([left, Node(3, [changed, c])], left).TryAutoMerge(null) == null);
    Check(new SyncConflict([left, right], ancestor).TryAutoMerge(null)!.Events.Count == 3);
    Console.WriteLine("PASS equal timestamps, duplicate snapshots, branch, convergence, regression and resolution");
}

static void CheckCredentials()
{
    const string name = "Case";
    const string password = "test-password";
    Throws<ArgumentException>(() => SyncAddress.Create("note.ms", "123", password));
    Throws<ArgumentException>(() => SyncAddress.Create("note.ms", name, "1234567"));
    var page = SyncAddress.Create("note.ms", name, password);
    var same = SyncAddress.Create("note.ms", name, password);
    var wrong = SyncAddress.Create("note.ms", name, "different-password");
    var otherCase = new SyncAddress { Site = page.Site, PageName = "case", Key = page.Key };
    Check(page.Path != name && page.Path == same.Path && page.Path == wrong.Path && page.Path != otherCase.Path);
    Check(same.Key.SequenceEqual(page.Key) && !wrong.Key.SequenceEqual(page.Key));
    Check(page.SitePassword != password && page.SitePassword == same.SitePassword);
    var entry = MakeEvent("Secret title");
    var local = WorkspaceFile.From(new EventSnapshot { Timestamp = 123, Events = [entry] }, [page]);
    Check(!JsonSerializer.Serialize(local, EventFile.Json).Contains(password));
    Check(!JsonSerializer.Serialize<EventSnapshot>(local, EventFile.Json).Contains("syncServers"));
    string text = page.Encode(local);
    Check(text != page.Encode(local) && !text.Contains(entry.name));
    Check(same.Decode(text).Events.Single().uuid == entry.uuid);
    Check(Throws<SyncAddressException>(() => wrong.Decode(text)).Reason == SyncProblem.Password);
    Check(Throws<SyncAddressException>(() => page.Decode("other note")).Reason == SyncProblem.Occupied);
    char other = text[30] == 'A' ? 'B' : 'A';
    Throws<SyncAddressException>(() => page.Decode(text[..30] + other + text[31..]));
    Console.WriteLine("PASS path derivation, password checks, encryption and tamper detection");
}

static WorkspaceFile OnDisk(Workspace workspace)
{
    using var input = File.OpenRead(workspace.FilePath);
    var result = EventFile.Read(input, out bool legacy);
    Check(!legacy);
    return result;
}

static void CheckWorkspaces(string folder)
{
    string path = Path.Combine(folder, WorkspaceManager.DefaultFile);
    var old = MakeEvent("Original");
    var removed = MakeEvent("Deleted");
    using (var file = File.Create(path)) EventFile.WriteExport(file, [old, removed]);
    var manager = new WorkspaceManager(folder, new SettingsManager());
    manager.Initialize();
    var primary = manager.Default;
    Check(primary == manager.Current && primary.Events.Count == 2);
    Check(File.ReadAllBytes(path + ".format1.bak").SequenceEqual(File.ReadAllBytes(path)));
    Throws<ArgumentException>(() => manager.Delete(primary));
    Throws<ArgumentException>(() => manager.Add(primary.Name));

    var edit = MakeEvent("Edited");
    primary.SaveEvents([edit]);
    var current = OnDisk(primary);
    Check(current.Timestamp > 0 && current.Events.Single().uuid == edit.uuid);
    Check(current.DeletedUuids.SetEquals([old.uuid, removed.uuid]));
    Check(!File.ReadAllText(path).Contains(removed.name));
    primary.SaveEvents([edit, old]);
    var restored = OnDisk(primary);
    Check(restored.Timestamp > current.Timestamp && restored.DeletedUuids.SetEquals(current.DeletedUuids));
    Check(restored.Events.Single(x => x.name == old.name).uuid != old.uuid);

    var second = manager.Add("Work");
    Throws<ArgumentException>(() => manager.Add(" Work "));
    manager.Select(second);
    second.SaveEvents([removed]);
    Check(OnDisk(primary).Events.Count == 2 && OnDisk(second).Events.Single().uuid == removed.uuid);
    var codec = new DataContractJsonSerializer(typeof(SettingsManager));
    SettingsManager settings;
    using (var file = File.OpenRead(Path.Combine(folder, "settings.json")))
        settings = (SettingsManager)codec.ReadObject(file)!;
    Check(settings.workspaces.Single().name == second.Name && settings.currentWorkspace == second.Name);
    Check(settings.workspaces.Single().file == Path.GetFileName(second.FilePath));

    string external = Path.Combine(folder, "external.dc2e");
    using (var file = File.Create(external)) EventFile.WriteExport(file, [edit]);
    var fileSession = new WorkspaceManager(folder, settings, external);
    fileSession.Initialize();
    Check(fileSession.Choices.First() == fileSession.Current && fileSession.Current.IsFile);
    Check(fileSession.Current.Name.Contains(external));
    var originalCulture = DaysCounter2.Lang.Resources.Culture;
    try
    {
        foreach (string id in new[] { "zh-CN", "ar", "" })
        {
            DaysCounter2.Lang.Resources.Culture = System.Globalization.CultureInfo.GetCultureInfo(id);
            Check(fileSession.Current.Name == WorkspaceText.Get("FileWorkspace", external));
            Check(fileSession.LocalWorkspaces.Last().Name == "Work");
        }
    }
    finally { DaysCounter2.Lang.Resources.Culture = originalCulture; }
    fileSession.Current.SaveEvents([]);
    Check(OnDisk(fileSession.Current).DeletedUuids.SetEquals([edit.uuid]));
    fileSession.Select(fileSession.Default);
    Check(fileSession.Current.IsDefault && fileSession.Current.Events.Count == 2);

    // A stale second window should not silently overwrite another writer.
    fileSession.Current.SaveEvents([]);
    Throws<IOException>(() => primary.SaveEvents([old]));
    Check(OnDisk(primary).Events.Count == 0);
    manager.Delete(second);
    Check(manager.Current == primary && !File.Exists(second.FilePath));
    Console.WriteLine("PASS migration, tombstones, settings, workspace isolation and stale-window protection");
}

static void CheckAppearanceSettings(string folder)
{
    var profile = Directory.CreateDirectory(Path.Combine(folder, "appearance")).FullName;
    var preferences = new SettingsManager();
    var owner = new WorkspaceManager(profile, preferences);
    owner.Select(owner.Default, "ar", "Arial");
    string config = Path.Combine(profile, "settings.json");
    using (var file = File.OpenRead(config))
    {
        var saved = (SettingsManager)new DataContractJsonSerializer(typeof(SettingsManager)).ReadObject(file)!;
        Check(saved.languageId == "ar" && saved.windowFont == "Arial");
    }
    File.Move(config, config + ".bak");
    Directory.CreateDirectory(config); // Make the next atomic replacement fail.
    var error = Throws<Exception>(() => owner.Select(owner.Default, "zh-CN", ""));
    Check(error is IOException or UnauthorizedAccessException);
    Check(preferences.languageId == "ar" && preferences.windowFont == "Arial");
    Console.WriteLine("PASS language and font persistence and rollback on failure");
}

static async Task CheckAddingAsync(string folder)
{
    var page = new MemorySite();
    var workspace = new Workspace("Candidate", Path.Combine(folder, "candidate.json"), createSite: (_, _) => page);
    Task<SyncAddress> Probe(string password = "test-password") =>
        workspace.CheckAddressAsync("note.ms", "page", password, CancellationToken.None);
    async Task ExpectError(SyncProblem expected, string password = "test-password")
    {
        try { await Probe(password); }
        catch (SyncAddressException error) when (error.Reason == expected) { return; }
        throw new InvalidOperationException($"Expected {expected}");
    }
    var address = await Probe();
    page.Text = address.Encode(new EventSnapshot { Events = [MakeEvent("Existing")] });
    Check((await Probe()).Key.SequenceEqual(address.Key));
    await ExpectError(SyncProblem.Password, "different-password");
    page.Text = "Other application";
    await ExpectError(SyncProblem.Occupied);
    page.FailReads = 1;
    await ExpectError(SyncProblem.Unavailable);
    Check(page.Writes == 0 && workspace.Addresses.Count == 0 && !File.Exists(workspace.FilePath));
    Console.WriteLine("PASS add address checks are read-only and distinguish occupied, wrong password and offline");
}

static async Task CheckSyncAsync(string folder)
{
    // Two separate pages on one provider must remain independent.
    const string password = "test-password";
    var addresses = SyncAddress.Sites.Append(SyncAddress.Sites[0])
        .Select((site, i) => SyncAddress.Create(site, $"test-{i}", password)).ToArray();
    var live = addresses[0];
    var backup = addresses[1];
    var broken = addresses[2];
    var offline = addresses[3];
    var pages = addresses.ToDictionary(a => a.Path, _ => new MemorySite());
    var workspace = new Workspace("Local", Path.Combine(folder, "sync.json"), createSite: (_, _) => new MemoryPages(pages));
    var host = pages[live.Path];
    var mirror = pages[backup.Path];
    var invalid = pages[broken.Path];
    var unreachable = pages[offline.Path];
    var ct = CancellationToken.None;

    var a = MakeEvent("First");
    var b = MakeEvent("Second");
    workspace.SaveEvents([a]);
    workspace.SetAddresses(addresses);
    Throws<ArgumentException>(() => workspace.SetAddresses([live, live]));
    var first = OnDisk(workspace);
    Check(first.SyncServers.Count == addresses.Length);
    var second = new EventSnapshot { Timestamp = first.Timestamp + 1, Events = [a, b] };
    host.Text = live.Encode(second);
    mirror.Text = backup.Encode(first);
    invalid.Text = "Occupied by a different app";
    unreachable.FailReads = 2;
    Check(await workspace.SyncAsync(ct) == null);
    Check(workspace.Events.Count == 2 && OnDisk(workspace).Timestamp == second.Timestamp);
    Check(live.Status == SyncStatus.Latest && host.Writes == 0);
    Check(backup.Status == SyncStatus.Latest && mirror.Writes == 1 && backup.Decode(mirror.Text).Events.Count == 2);
    Check(broken.Status == SyncStatus.Failed && invalid.Reads == 1 && invalid.Writes == 0);
    Check(offline.Status == SyncStatus.Failed && unreachable.Reads == 2 && unreachable.Writes == 0);

    invalid.Text = host.Text; // valid format, encrypted under the wrong key
    unreachable.FailReads = 1;
    workspace.SaveEvents([a]);
    Check(live.Status == SyncStatus.Outdated && backup.Status == SyncStatus.Outdated);
    Check(await workspace.SyncAsync(ct) == null);
    Check(offline.Status == SyncStatus.Latest && unreachable.Writes == 1);
    Check(offline.Decode(unreachable.Text).DeletedUuids.SetEquals([b.uuid]));
    Check(invalid.Writes == 0 && broken.Status == SyncStatus.Failed);
    int priorReads = unreachable.Reads, priorWrites = unreachable.Writes;
    string previousText = unreachable.Text;
    foreach (var wrong in new[] { "", "test-Password" })
    {
        try
        {
            await workspace.ReleaseAsync(offline, wrong, ct);
            throw new InvalidOperationException("Release accepted an incorrect password");
        }
        catch (SyncAddressException ex) when (ex.Reason == SyncProblem.Password) { }
        Check(unreachable.Reads == priorReads && unreachable.Writes == priorWrites && unreachable.Text == previousText);
        Check(workspace.Addresses.Contains(offline) && OnDisk(workspace).SyncServers.Count == addresses.Length);
    }
    Check(!await workspace.ReleaseAsync(broken, password, ct) && invalid.Writes == 0);
    Check(await workspace.ReleaseAsync(offline, password, ct) && unreachable.Text == "");
    Check(unreachable.Writes == priorWrites + 1 && !File.ReadAllText(workspace.FilePath).Contains(password));
    Check(OnDisk(workspace).SyncServers.Count == 2);

    workspace.SetAddresses([live]);
    var c = MakeEvent("C");
    workspace.SaveEvents([a, c]);
    host.IgnoreWrites = true;
    Check(await workspace.SyncAsync(ct) == null && live.Status != SyncStatus.Latest);
    Check(live.Decode(host.Text).Events.Count == 1 && workspace.Events.Count == 2);
    host.IgnoreWrites = false;
    int writes = host.Writes;
    host.OnRead = n =>
    {
        if (n == 2) host.Text = "Another writer changed the page";
    };
    host.Reads = 0;
    Check(await workspace.SyncAsync(ct) == null && host.Writes == writes);
    host.OnRead = null;
    Check(live.Status == SyncStatus.Failed && workspace.Events.Count == 2);

    var d = MakeEvent("D");
    var changedA = MakeEvent("Different data under the same UUID");
    changedA.uuid = a.uuid;
    var other = new EventSnapshot { Timestamp = OnDisk(workspace).Timestamp, Events = [changedA, d] };
    host.Text = live.Encode(other);
    var conflict = await workspace.SyncAsync(ct) ?? throw new Exception("Expected simultaneous edits");
    Check(conflict.Versions.Count == 2 && host.Writes == writes && OnDisk(workspace).Events.Last().uuid == c.uuid);
    // Changes while the conflict window is open invalidate the offered choice.
    var chosen = conflict.Versions.Single(x => x.Events.Any(e => e.uuid == d.uuid));
    host.Text = live.Encode(new EventSnapshot { Timestamp = other.Timestamp + 1, Events = [d], DeletedUuids = [a.uuid, b.uuid] });
    var refreshed = await workspace.ResolveAsync(conflict, chosen, ct) ?? throw new Exception("Expected new conflict");
    Check(host.Writes == writes);
    chosen = refreshed.Versions.Single(x => x.Events.Any(e => e.uuid == d.uuid));
    Check(await workspace.ResolveAsync(refreshed, chosen, ct) == null);
    var resolved = OnDisk(workspace);
    Check(resolved.Events.Select(e => e.uuid).ToHashSet().SetEquals([c.uuid, d.uuid]));
    Check(resolved.DeletedUuids.SetEquals([a.uuid, b.uuid]));
    Check(live.Decode(host.Text).Timestamp == resolved.Timestamp && live.Status == SyncStatus.Latest);
    Check(await workspace.SyncAsync(ct) == null && host.Writes == writes + 1);
    Console.WriteLine("PASS pull and repair, retry, release, rejected writes, conflict refresh and convergence");
}

static async Task CheckLocalDeletionsAsync(string folder)
{
    var ct = CancellationToken.None;
    var address = new SyncAddress { Site = "note.ms", PageName = "local-deletions", Key = new byte[32] };
    var mirror = new SyncAddress { Site = "Jian.la", PageName = "another-copy", Key = new byte[32] };
    var page = new MemorySite();
    var other = new MemorySite();
    string path = Path.Combine(folder, "local-deletions.json");
    Workspace Open() => new("History", path, createSite: (site, _) => site == address.Site ? page : other);
    var workspace = Open();
    var a = MakeEvent("Shared");
    var b = MakeEvent("Created and removed before linking");
    var c = MakeEvent("Local addition");
    var d = MakeEvent("Remote addition");
    workspace.SaveEvents([a, b]);
    workspace.SaveEvents([a, c]);
    workspace.SetAddresses([address]);
    var local = OnDisk(workspace);
    page.Text = address.Encode(new EventSnapshot { Timestamp = local.Timestamp, Events = [a, d] });
    Check(await workspace.SyncAsync(ct) == null && workspace.Activity == SyncActivity.Complete);
    var combined = address.Decode(page.Text);
    Check(page.Writes == 1 && combined.DeletedUuids.Count == 0);
    Check(combined.Events.Select(e => e.uuid).ToHashSet().SetEquals([a.uuid, c.uuid, d.uuid]));
    Check(OnDisk(workspace).DeletedUuids.SetEquals([b.uuid]));
    workspace = Open();
    workspace.Load();
    Check(await workspace.AutoSyncAsync(ct) == null && !workspace.LastSyncChanged && page.Writes == 1);

    // A local create/delete can advance the clock without changing any shared event.
    var transient = MakeEvent("Only on this device");
    workspace.SaveEvents([a, c, d, transient]);
    workspace.SaveEvents([a, c, d]);
    Check(await workspace.AutoSyncAsync(ct) == null && !workspace.LastSyncChanged && page.Writes == 1);
    var extra = MakeEvent("Already in the older remote snapshot");
    page.Text = address.Encode(new EventSnapshot { Timestamp = combined.Timestamp + 1, Events = [a, c, d, extra] });
    Check(await workspace.SyncAsync(ct) == null && workspace.Events.Count == 4 && page.Writes == 1);
    page.Text = address.Encode(new EventSnapshot { Timestamp = OnDisk(workspace).Timestamp + 1, Events = [a, c, d, extra] });
    Check(await workspace.SyncAsync(ct) == null && page.Writes == 1);
    Check(OnDisk(workspace).DeletedUuids.SetEquals([b.uuid, transient.uuid]));

    // The other mirror still has B. Do not hide its deletion or resurrect it.
    workspace.SetAddresses([.. workspace.Addresses, mirror]);
    other.Text = mirror.Encode(new EventSnapshot { Timestamp = OnDisk(workspace).Timestamp + 1, Events = [a, b, c, d, extra] });
    var conflict = await workspace.SyncAsync(ct) ?? throw new Exception("Expected live vs deleted conflict");
    Check(page.Writes == 1 && other.Writes == 0 && workspace.Events.All(e => e.uuid != b.uuid));
    Check(await workspace.ResolveAsync(conflict, conflict.Versions.Single(conflict.CanMerge), ct) == null);
    Check(address.Decode(page.Text).DeletedUuids.SetEquals([b.uuid]) && mirror.Decode(other.Text).DeletedUuids.SetEquals([b.uuid]));
    Check(OnDisk(workspace).DeletedUuids.SetEquals([b.uuid, transient.uuid]));
    Check(await workspace.SyncAsync(ct) == null && !workspace.LastSyncChanged && other.Writes == 1);

    // A fresh installation can already have deleted a test event before joining
    // a workspace. It should pull an older snapshot without republishing it.
    var fresh = new Workspace("Fresh", Path.Combine(folder, "fresh.json"), createSite: (_, _) => page);
    var test = MakeEvent("Temporary");
    fresh.SaveEvents([test]);
    fresh.SaveEvents([]);
    fresh.SetAddresses([address]);
    int writes = page.Writes;
    string encrypted = page.Text;
    Check(await fresh.AutoSyncAsync(ct) == null && fresh.Events.Count == 4 && page.Text == encrypted);
    Check(OnDisk(fresh).DeletedUuids.SetEquals([b.uuid, test.uuid]));

    // Independent additions remain mergeable after each device has accumulated
    // different private deletions and both have one previously synced deletion.
    var e = MakeEvent("First computer");
    var f = MakeEvent("Second computer");
    workspace.SaveEvents([.. workspace.Events, e]);
    fresh.SaveEvents([.. fresh.Events, f]);
    Check(await workspace.SyncAsync(ct) == null && await fresh.AutoSyncAsync(ct) == null);
    Check(await workspace.AutoSyncAsync(ct) == null && await fresh.SyncAsync(ct) == null);
    Check(page.Writes == writes + 2 && fresh.Events.Count == 6 && workspace.Events.Count == 6);
    Check(OnDisk(fresh).DeletedUuids.SetEquals([b.uuid, test.uuid]));
    Check(OnDisk(workspace).DeletedUuids.SetEquals([b.uuid, transient.uuid]));
    Check(address.Decode(page.Text).DeletedUuids.SetEquals([b.uuid]));
    Check(mirror.Decode(other.Text).DeletedUuids.SetEquals([b.uuid]));
    Check(!fresh.LastSyncChanged && await workspace.SyncAsync(ct) == null && !workspace.LastSyncChanged);
    Console.WriteLine("PASS local deletions, empty workspace, clock skew, restart, two devices and a mirror still carrying the original");
}

static async Task CheckMergeAsync(string folder)
{
    var ct = CancellationToken.None;
    var page = new MemorySite();
    Workspace Open(string name) => new(name, Path.Combine(folder, name + ".json"), createSite: (_, _) => page);
    var left = Open("left");
    var right = Open("right");
    SyncAddress Address() => new() { Site = "note.ms", PageName = "merge", Key = new byte[32] };
    var shared = MakeEvent("Shared");
    var a = MakeEvent("Same title");
    var b = MakeEvent("Same title");
    left.SetAddresses([Address()]);
    right.SetAddresses([Address()]);
    left.SaveEvents([shared]);
    Check(await left.SyncAsync(ct) == null && await right.SyncAsync(ct) == null);
    left.SaveEvents([a, shared]);
    right.SaveEvents([shared, b]);
    Check(await right.SyncAsync(ct) == null);
    var before = new SyncVersion(OnDisk(left), "local");
    var remote = new SyncVersion(Address().Decode(page.Text), "remote");
    Check(await left.AutoSyncAsync(ct) == null && left.LastSyncChanged && left.Activity == SyncActivity.Complete);
    var after = new SyncVersion(OnDisk(left), "combined");
    Check(before.CanReach(after) && remote.CanReach(after));
    Check(after.Live.Keys.ToHashSet().SetEquals([shared.uuid, a.uuid, b.uuid]));
    Check(after.SameAs(new SyncVersion(Address().Decode(page.Text), "remote")));
    int writes = page.Writes;
    Check(await right.SyncAsync(ct) == null && right.Events.Count == 3);
    Check(await left.SyncAsync(ct) == null && !left.LastSyncChanged && page.Writes == writes);

    // A previous deletion must not prevent subsequent independent additions
    // from merging, even across an offline restart.
    left.SaveEvents([shared, b]);
    Check(await left.SyncAsync(ct) == null && await right.SyncAsync(ct) == null);
    var baseline = OnDisk(left);
    Check(baseline.MergeBase?.Length == 64 && baseline.MergeBase == OnDisk(right).MergeBase);
    Check(!JsonSerializer.Serialize<EventSnapshot>(baseline, EventFile.Json).Contains("mergeBase"));
    var c = MakeEvent("Left add");
    var d = MakeEvent("Right add");
    left.SaveEvents([b, shared, c]);
    right.SaveEvents([d, b, shared]);
    left = Open("left");
    left.Load();
    Check(await right.SyncAsync(ct) == null && await left.AutoSyncAsync(ct) == null);
    Check(left.Events.Count == 4 && OnDisk(left).DeletedUuids.SetEquals([a.uuid]));
    Check(await right.SyncAsync(ct) == null && right.Events.Count == 4);

    // Both editors replace the same UUID, so both branches contain an identical
    // new tombstone. Neither replacement is safe to discard or silently accept.
    var editLeft = MakeEvent("Left revision");
    var editRight = MakeEvent("Right revision");
    left.SaveEvents([b, c, d, editLeft]);
    right.SaveEvents([b, c, d, editRight]);
    Check(await right.SyncAsync(ct) == null);
    writes = page.Writes;
    var conflict = await left.SyncAsync(ct) ?? throw new Exception("Expected concurrent edit conflict");
    var choice = conflict.Versions.Single(conflict.CanMerge);
    var preview = conflict.Merge(choice);
    Check(preview.Events.Count == 5 && preview.DeletedUuids.SetEquals([a.uuid, shared.uuid]));
    Check(page.Writes == writes && left.Events.Count == 4);
    Check(await left.ResolveAsync(conflict, choice, ct) == null && page.Writes == writes + 1);
    Check(await right.SyncAsync(ct) == null && page.Writes == writes + 1);
    Check(right.Events.Select(e => e.uuid).ToHashSet().SetEquals(preview.Events.Select(e => e.uuid)));
    Check(new SyncVersion(OnDisk(right), "r").SameAs(new SyncVersion(OnDisk(left), "l")));
    Console.WriteLine("PASS two-device addition, same names, previous deletions, offline restart and simultaneous edits");
}

static async Task CheckStagingAsync(string folder)
{
    var ct = CancellationToken.None;
    var a = MakeEvent("Local");
    var b = MakeEvent("First mirror");
    var c = MakeEvent("Second mirror");
    b.uuid = c.uuid = a.uuid;
    var addresses = SyncAddress.Sites.Take(2).Select(site =>
        new SyncAddress { Site = site, PageName = "staging", Key = new byte[32] }).ToArray();
    var pages = addresses.ToDictionary(address => address.Path, _ => new MemorySite());
    var workspace = new Workspace("Three", Path.Combine(folder, "three.json"), createSite: (_, _) => new MemoryPages(pages));
    workspace.SetAddresses(addresses);
    workspace.SaveEvents([a]);
    var local = OnDisk(workspace);
    var first = pages[addresses[0].Path];
    var second = pages[addresses[1].Path];
    string FirstText() => addresses[0].Encode(new EventSnapshot { Timestamp = local.Timestamp + 1, Events = [b] });
    first.Text = FirstText();
    second.Text = addresses[1].Encode(new EventSnapshot { Timestamp = local.Timestamp + 2, Events = [c] });
    byte[] bytes = File.ReadAllBytes(workspace.FilePath);
    void NoCommit()
    {
        Check(first.Writes == 0 && second.Writes == 0);
        Check(File.ReadAllBytes(workspace.FilePath).SequenceEqual(bytes));
        Check(workspace.Events.Single().uuid == a.uuid && workspace.Activity == SyncActivity.Conflict);
    }
    async Task<SyncConflict> Start()
    {
        var conflict = await workspace.SyncAsync(ct) ?? throw new Exception("Expected three heads");
        Check(conflict.Versions.Count == 3 && !conflict.IsStaged);
        var chosen = conflict.Versions.Single(v => v.Events.Single().name == b.name);
        var next = await workspace.ResolveAsync(conflict, chosen, ct) ?? throw new Exception("Expected staging");
        Check(next.IsStaged && next.Versions.Count == 2 && next.LocalEvents.Count == 2);
        NoCommit();
        return next;
    }

    // Discarding a partial merge must not change the next attempt. Losing a
    // previously accepted head must also invalidate the entire preview.
    await Start();
    var staged = await Start();
    first.Text = "unreadable";
    var changed = await workspace.ResolveAsync(staged, staged.Versions.Single(staged.CanMerge), ct);
    Check(changed is { IsStaged: false });
    NoCommit();
    second.Text = "";
    Check(await workspace.ResolveAsync(changed!, changed!.Versions.Single(changed.CanMerge), ct) != null);
    NoCommit();

    first.Text = FirstText();
    second.Text = addresses[1].Encode(new EventSnapshot { Timestamp = local.Timestamp + 2, Events = [c] });
    staged = await Start();
    var final = staged.Versions.Single(staged.CanMerge);
    var preview = staged.Merge(final);
    Check(await workspace.ResolveAsync(staged, final, ct) == null);
    var stored = OnDisk(workspace);
    Check(stored.Events.Count == 3 && stored.DeletedUuids.SetEquals([a.uuid]));
    Check(stored.Events.Select(e => e.name).ToHashSet().SetEquals([a.name, b.name, c.name]));
    Check(stored.Events.Select(e => e.uuid).SequenceEqual(preview.Events.Select(e => e.uuid)));
    Check(stored.SyncServers.Count == 2 && stored.Timestamp > local.Timestamp + 2);
    foreach (var address in addresses)
        Check(new SyncVersion(stored, "local").SameAs(new SyncVersion(address.Decode(pages[address.Path].Text), "mirror")));
    Check(await workspace.SyncAsync(ct) == null && first.Writes == 1 && second.Writes == 1);
    Console.WriteLine("PASS three conflicting payloads, deferred commit, cancellation, missing heads and mirror convergence");
}

static async Task CheckExternalSyncAsync(string folder)
{
    var local = new Workspace("Default", Path.Combine(folder, WorkspaceManager.DefaultFile));
    local.SaveEvents([MakeEvent("Local only")]);
    byte[] before = File.ReadAllBytes(local.FilePath);
    var ct = CancellationToken.None;
    var page = new MemorySite();
    var address = new SyncAddress { Site = "note.ms", PageName = "external-only", Key = new byte[32] };
    var original = MakeEvent("External only");
    original.dateTime.timeZoneDelta = null;
    var now = new MyDateTime(2026, 10, 5);
    original.GetDestinationJulian(now, now.GetJulianSecond());
    Check(original.dateTime.timeZoneDelta == null);
    var added = MakeEvent("Remote addition");
    string path = Path.Combine(folder, "linked.dc2e");
    var record = WorkspaceFile.From(new EventSnapshot { Events = [original], Timestamp = 5 }, [address]);
    File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(record, EventFile.Json));
    page.Text = address.Encode(new EventSnapshot { Events = [original, added], Timestamp = 6 });
    var file = new Workspace("External", path, isFile: true, createSite: (_, _) => page);
    file.Load();
    Check(file.Addresses.Single().Path == address.Path);
    Check(await file.SyncAsync(ct) == null && file.Events.Count == 2 && page.Writes == 0);
    Check(OnDisk(file).Timestamp == 6 && OnDisk(file).SyncServers.Single().PageName == address.PageName);
    file.SaveEvents([added]);
    // A second edit during the pre-write check must prevent the older upload.
    page.OnRead = n => { if (n == 3) file.SaveEvents([]); };
    Check(await file.SyncAsync(ct) == null && page.Writes == 0);
    Check(await file.SyncAsync(ct) == null && page.Writes == 1);
    var final = address.Decode(page.Text);
    Check(final.Events.Count == 0 && final.DeletedUuids.SetEquals([added.uuid, original.uuid]));
    Check(before.SequenceEqual(File.ReadAllBytes(local.FilePath)));
    Console.WriteLine("PASS external format 2 auto-sync, legacy time zone, concurrent edits and local isolation");
}

static void CheckAutoSync(string folder)
{
    // With synchronous in-memory requests the controller runs to completion on
    // the caller thread. No real profile, HTTP client, or UI dispatcher is needed.
    var page = new MemorySite();
    var ws = new Workspace("Auto", Path.Combine(folder, "auto.json"), createSite: (_, _) => page);
    var address = new SyncAddress { Site = "note.ms", PageName = "auto-page", Key = new byte[32] };
    ws.SetAddresses([address]);
    var remoteEvent = MakeEvent("Other device");
    page.Text = address.Encode(new EventSnapshot { Events = [remoteEvent], Timestamp = 5 });
    int refreshes = 0;
    var states = new List<string>();
    var errors = new List<string>();
    var auto = new WorkspaceAutoSync(() => refreshes++, states.Add, errors.Add,
        (_, _) => throw new InvalidOperationException("Unexpected conflict"));

    auto.Activate(ws);
    Check(page.Reads == 1 && page.Writes == 0 && refreshes == 1);
    Check(ws.Events.Single().uuid == remoteEvent.uuid && ws.Activity == SyncActivity.Complete);

    // Enter settings during a read. The pending write and read-back must still finish.
    page.OnRead = _ => auto.EnterSettings();
    var edit = MakeEvent("New revision");
    ws.SaveEvents([edit]);
    Check(page.Writes == 1 && address.Status == SyncStatus.Latest);
    var stored = address.Decode(page.Text);
    Check(stored.Events.Single().uuid == edit.uuid && stored.DeletedUuids.SetEquals([remoteEvent.uuid]));
    Check(states.Contains(WorkspaceText.Get("Syncing")) &&
        states.Last().StartsWith(WorkspaceText.Get("SyncComplete") + " · ", StringComparison.Ordinal));
    int reads = page.Reads;
    page.OnRead = null;
    auto.Activate(ws);
    Check(page.Reads == reads); // closing settings doesn't duplicate the completed edit

    page.Text = "foreign content";
    ws.SaveEvents([]);
    Check(ws.Activity == SyncActivity.Failed && page.Writes == 1 && page.Text == "foreign content");
    page.Text = "";
    auto.ResumeHome();
    Check(ws.Activity == SyncActivity.Complete && page.Writes == 2);
    Check(address.Decode(page.Text).DeletedUuids.SetEquals([remoteEvent.uuid, edit.uuid]));

    var other = new Workspace("No addresses", Path.Combine(folder, "plain.json"));
    auto.Activate(other);
    Check(states.Last() == "" && errors.Count == 0);
    ws.SaveEvents([MakeEvent("Inactive")]);
    Check(page.Writes == 2);
    auto.Stop();
    Console.WriteLine("PASS automatic pull on open, edit during settings, status, recovery on resume and workspace isolation");
}

static void CheckPolling(string folder)
{
    var page = new MemorySite();
    var workspace = new Workspace("Polling", Path.Combine(folder, "poll.json"), createSite: (_, _) => page);
    var address = new SyncAddress { Site = "note.ms", PageName = "periodic", Key = new byte[32] };
    workspace.SetAddresses([address]);
    var clock = new PollClock();
    var errors = new List<string>();
    int refreshes = 0;
    var sync = new WorkspaceAutoSync(() => refreshes++, _ => { }, errors.Add,
        (_, _) => throw new InvalidOperationException("Unexpected conflict"), clock);
    sync.Activate(workspace);
    Check(page.Writes == 1 && workspace.LastSyncChanged);

    void NextRead(int minimum, int maximum)
    {
        int reads = page.Reads;
        for (int elapsed = 1; elapsed <= maximum; elapsed++)
        {
            clock.Advance(1);
            sync.PollIfDue();
            if (page.Reads == reads) continue;
            Check(elapsed >= minimum);
            return;
        }
        throw new Exception("Missed the polling deadline");
    }
    NextRead(54, 66);
    NextRead(54, 66);
    NextRead(108, 132);
    NextRead(216, 264);
    NextRead(270, 300);
    NextRead(270, 300);
    Check(page.Writes == 1 && refreshes == 0);

    // A local edit bypasses the longest delay. A remote change resets it too.
    var first = MakeEvent("Local");
    workspace.SaveEvents([first]);
    Check(page.Writes == 2);
    NextRead(54, 66);
    NextRead(54, 66);
    var second = MakeEvent("Remote");
    page.Text = address.Encode(new EventSnapshot
    {
        Events = [first, second], Timestamp = OnDisk(workspace).Timestamp + 1
    });
    NextRead(108, 132);
    Check(refreshes == 1 && workspace.Events.Count == 2 && page.Writes == 2);
    NextRead(54, 66);

    // Long reads, settings, and a closed window must not spawn a second request.
    int count = page.Reads;
    sync.EnterSettings();
    clock.Advance(600);
    sync.PollIfDue();
    Check(page.Reads == count);
    sync.Activate(workspace);
    page.OnRead = _ => { clock.Advance(600); sync.PollIfDue(); };
    sync.PollIfDue();
    sync.PollIfDue();
    Check(page.Reads == count + 1);
    page.OnRead = null;
    page.Text = "unrecognized content";
    NextRead(108, 132);
    NextRead(216, 264);
    NextRead(270, 300);
    Check(workspace.Activity == SyncActivity.Failed && page.Writes == 2 && page.Text == "unrecognized content");
    count = page.Reads;
    sync.Stop();
    clock.Advance(600);
    sync.PollIfDue();
    Check(page.Reads == count && errors.Count == 0);
    Console.WriteLine("PASS polling backoff, jitter bounds, change reset, no overlap and shutdown");
}

sealed class PollClock : TimeProvider
{
    private long seconds;
    public override long TimestampFrequency => 1;
    public override long GetTimestamp() => seconds;
    public void Advance(int amount) => seconds += amount;
}

sealed class MemoryPages(Dictionary<string, MemorySite> pages) : ISyncSite
{
    public Task<SitePage> ReadAsync(string path, string password, CancellationToken ct) =>
        pages[path].ReadAsync(path, password, ct);

    public Task WriteAsync(string path, string password, SitePage previous, string text, CancellationToken ct) =>
        pages[path].WriteAsync(path, password, previous, text, ct);
}

sealed class MemorySite : ISyncSite
{
    public string Text = "";
    public int Reads, Writes, FailReads;
    public bool IgnoreWrites;
    public Action<int>? OnRead;

    public Task<SitePage> ReadAsync(string path, string password, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ++Reads;
        OnRead?.Invoke(Reads);
        if (FailReads > 0)
        {
            --FailReads;
            throw new HttpRequestException("Offline");
        }
        return Task.FromResult(new SitePage(Text, Reads.ToString()));
    }

    public Task WriteAsync(string path, string password, SitePage previous, string text, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ++Writes;
        if (previous.Text != Text || previous.Token != Reads.ToString()) throw new Exception("Stale write");
        if (!IgnoreWrites) Text = text;
        return Task.CompletedTask;
    }
}
