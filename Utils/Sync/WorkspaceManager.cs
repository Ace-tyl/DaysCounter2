using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace DaysCounter2.Utils;

internal sealed class WorkspaceManager
{
    public const string DefaultName = "Days Counter 2";
    public const string DefaultFile = "days_counter_database.json";
    private readonly string folder;
    private readonly SettingsManager settings;
    private readonly List<Workspace> locals = [];
    public IReadOnlyList<Workspace> LocalWorkspaces => locals;
    public Workspace? OpenFile { get; }
    public Workspace Current { get; private set; }
    internal ChineseLunisolar.LunarMigrationNotices LunarNotices { get; }
    public Workspace Default => locals[0];
    public IEnumerable<Workspace> Choices => OpenFile == null ? locals : locals.Prepend(OpenFile);

    public WorkspaceManager(string folder, SettingsManager settings, string? openedFile = null)
    {
        this.folder = folder;
        LunarNotices = new(folder);
        this.settings = settings;
        settings.workspaces ??= [];
        locals.Add(new Workspace(DefaultName, Path.Combine(folder, DefaultFile), isDefault: true));
        foreach (var item in settings.workspaces)
        {
            // Never treat arbitrary paths in settings as workspaces we may delete.
            if (item != null && !string.IsNullOrWhiteSpace(item.name) && item.file == FileName(item.name)
                && !NameInUse(item.name))
                locals.Add(new Workspace(item.name, Path.Combine(folder, item.file)));
        }
        if (openedFile != null)
        {
            string fullPath = Path.GetFullPath(openedFile);
            OpenFile = new Workspace(Path.GetFileName(fullPath), fullPath, isFile: true);
        }
        Current = OpenFile ?? locals.Find(w => w.Name == settings.currentWorkspace) ?? Default;
    }

    private static string FileName(string name) =>
        "workspace-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name))).ToLowerInvariant() + ".json";
    private bool NameInUse(string name) => Choices.Any(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase));

    public void Initialize()
    {
        EventFile.BackupLegacy(Default.FilePath);
        Current.Load();
    }

    public void SaveSettings()
    {
        settings.workspaces = locals.Skip(1).Select(w => new WorkspaceEntry
        {
            name = w.Name, file = Path.GetFileName(w.FilePath)
        }).ToList();
        EventFile.AtomicWrite(Path.Combine(folder, "settings.json"), stream =>
            new DataContractJsonSerializer(typeof(SettingsManager)).WriteObject(stream, settings));
    }

    public Workspace Add(string name)
    {
        name = name.Trim();
        if (name.Length == 0 || NameInUse(name)) throw new ArgumentException(nameof(name));
        var workspace = new Workspace(name, Path.Combine(folder, FileName(name)));
        workspace.Create();
        locals.Add(workspace);
        try { SaveSettings(); }
        catch
        {
            locals.Remove(workspace);
            File.Delete(workspace.FilePath);
            throw;
        }
        return workspace;
    }

    public void Delete(Workspace workspace)
    {
        int index = locals.IndexOf(workspace);
        if (index <= 0) throw new ArgumentException(nameof(workspace));
        if (workspace == Current) Default.Load();
        string? removed = null;
        if (File.Exists(workspace.FilePath))
        {
            removed = workspace.FilePath + ".deleting";
            File.Move(workspace.FilePath, removed);
        }
        locals.RemoveAt(index);
        string prior = settings.currentWorkspace;
        if (prior == workspace.Name) settings.currentWorkspace = "";
        try { SaveSettings(); }
        catch
        {
            locals.Insert(index, workspace);
            settings.currentWorkspace = prior;
            if (removed != null) File.Move(removed, workspace.FilePath);
            throw;
        }
        workspace.MarkDeleted();
        if (Current == workspace) Current = Default;
        if (removed != null) File.Delete(removed);
    }

    public void Select(Workspace workspace) => Select(workspace, settings.languageId, settings.windowFont);

    public void Select(Workspace workspace, string languageId, string windowFont)
    {
        if (!Choices.Contains(workspace)) throw new ArgumentException(nameof(workspace));
        workspace.Load();
        var prior = (settings.currentWorkspace, settings.languageId, settings.windowFont);
        if (!workspace.IsFile) settings.currentWorkspace = workspace.IsDefault ? "" : workspace.Name;
        settings.languageId = languageId;
        settings.windowFont = windowFont;
        try { SaveSettings(); }
        catch
        {
            (settings.currentWorkspace, settings.languageId, settings.windowFont) = prior;
            throw;
        }
        Current = workspace;
    }
}
