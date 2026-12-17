using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using static DaysCounter2.Utils.WorkspaceText;
using R = DaysCounter2.Lang.Resources;

namespace DaysCounter2.Utils;

internal static partial class WorkspaceViews
{
    internal static async Task ConflictAsync(Control host, Workspace workspace, SyncConflict conflict)
    {
        var dialog = new Dialog(host, Get("SyncConflict"), 840, 600);
        var versions = Selector();
        var choices = new List<SyncVersion>();
        var preview = new StackPanel { Spacing = 10 };
        var stageNotice = Label("");
        bool stageOnly = false;
        var mode = Selector();
        mode.MinHeight = dialog.Mobile ? 48 : 40;
        mode.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
        var panel = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                Label(workspace.Name, true),
                Field(dialog, Get("Version"), versions),
                stageNotice,
                mode,
                preview
            }
        };
        var export = ActionButton(Get("ExportVersion"));
        var merge = ActionButton(Get("UseVersion"), primary: true);
        string VersionTitle(SyncVersion version)
        {
            if (conflict.IsStaged && conflict.Local.SameAs(version)) return Get("StagedVersion");
            string sources = string.Join(", ", version.Sources);
            if (version.Timestamp == DateTimeOffset.UnixEpoch) return sources;
            string time = version.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff");
            return $"{DisplayNumbers.Format(time, R.Culture)}  ·  {sources}";
        }
        SyncVersion Selected() => choices[versions.SelectedIndex];

        void DrawPreview()
        {
            preview.Children.Clear();
            if (versions.SelectedIndex < 0 || versions.SelectedIndex >= choices.Count) return;
            var chosen = Selected();
            bool canMerge = conflict.CanMerge(chosen);
            merge.IsEnabled = mode.IsVisible = canMerge;
            if (!canMerge || mode.SelectedIndex == 1)
            {
                AddEvents(Get("AllEvents"), chosen.Events);
                return;
            }
            var merged = conflict.Merge(chosen).Events;
            if (mode.SelectedIndex == 2)
                AddEvents(Get("MergedEvents"), merged);
            else
            {
                // A conflicting UUID can be replaced without changing the event. Match each
                // occurrence once so two identical events still count as two.
                var unmatched = conflict.LocalEvents.GroupBy(SyncVersion.ContentOf)
                    .ToDictionary(group => group.Key, group => new Queue<Event>(group));
                var added = new List<Event>();
                foreach (var ev in merged)
                    if (!unmatched.TryGetValue(SyncVersion.ContentOf(ev), out var items) || !items.TryDequeue(out _))
                        added.Add(ev);
                AddEvents(Get("Added"), added);
                AddEvents(Get("Removed"), unmatched.Values.SelectMany(events => events).ToList());
            }
        }

        void AddEvents(string title, List<Event> events)
        {
            preview.Children.Add(Label($"{title} ({DisplayNumbers.Format(events.Count.ToString())})", true));
            foreach (var ev in events)
            {
                var row = new StackPanel { Spacing = 2 };
                row.Children.Add(Label(ev.name));
                var info = Label(EventSummary(ev));
                info.Opacity = 0.76;
                row.Children.Add(info);
                preview.Children.Add(new Border
                {
                    Padding = new Thickness(10, 3), Child = row,
                    BorderThickness = new Thickness(4, 0, 0, 0),
                    BorderBrush = ev.customizeColor ? new SolidColorBrush(ev.color) : Brushes.Gray
                });
            }
        }

        void RefreshVersions()
        {
            versions.SelectedIndex = -1;
            stageOnly = conflict.Versions.Count(conflict.CanMerge) > 1;
            stageNotice.IsVisible = stageOnly || conflict.IsStaged;
            stageNotice.Text = stageOnly ? Get("MergeOneVersion") : Get("SaveStaged");
            choices = conflict.Versions.ToList();
            if (!choices.Any(conflict.Local.SameAs)) choices.Insert(0, conflict.Local);
            versions.ItemsSource = choices.Select(VersionTitle).ToArray();
            mode.ItemsSource = new[]
            {
                Get(conflict.IsStaged ? "StagedChanges" : "Changes"), Get("AllEvents"), Get("MergedEvents")
            };
            mode.SelectedIndex = 0;
            versions.SelectedIndex = Math.Max(0, choices.FindIndex(conflict.CanMerge));
        }
        versions.SelectionChanged += (_, _) => DrawPreview();
        mode.SelectionChanged += (_, _) => DrawPreview();
        RefreshVersions();

        export.Click += async (_, _) =>
        {
            var chosen = Selected();
            var storage = TopLevel.GetTopLevel(dialog)?.StorageProvider;
            if (storage?.CanSave != true)
            {
                dialog.Message(Get("FileError"));
                return;
            }
            try
            {
                using var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = R.ui_export_to, SuggestedFileName = R.ui_export_defaultFilename,
                    DefaultExtension = "dc2e", FileTypeChoices =
                    [
                        new FilePickerFileType("Days Counter 2 (.dc2e)")
                        {
                            Patterns = ["*.dc2e"], MimeTypes = ["application/octet-stream", "application/json"]
                        }
                    ]
                });
                if (file == null) return;
                using (var stream = await file.OpenWriteAsync())
                    EventFile.WriteExport(stream, chosen.Events);
                dialog.Message(DisplayNumbers.Counts(R.ui_export_complete, chosen.Events.Count));
            }
            catch (OperationCanceledException) { }
            catch (Exception) { dialog.Message(Get("FileError")); }
        };

        async Task<bool> ConfirmMergeAsync(SyncVersion chosen)
        {
            var confirm = new Dialog(dialog.Host, Get("UseVersion"), 640, stageNotice.IsVisible ? 340 : 270, canResize: false);
            var body = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    Label(workspace.Name, true), Label(VersionTitle(chosen)),
                    Label(Get(stageOnly ? "ConfirmStage" : "ConfirmVersion"), true), Label(Get("MergeRules"))
                }
            };
            if (stageNotice.IsVisible) body.Children.Add(Label(stageNotice.Text!));
            bool accepted = false;
            await confirm.ShowAsync(dialog.Host, body,
                ActionButton(Get("Yes"), () => { accepted = true; confirm.Close(); }, primary: true),
                ActionButton(Get("No"), confirm.Close));
            return accepted;
        }

        merge.Click += async (_, _) =>
        {
            var chosen = Selected();
            if (!conflict.CanMerge(chosen) || !await ConfirmMergeAsync(chosen)) return;
            dialog.Busy(true, stageOnly ? null : Get("Syncing"));
            try
            {
                var remaining = await workspace.ResolveAsync(conflict, chosen, dialog.Token);
                dialog.Busy(false);
                if (remaining == null)
                {
                    dialog.Close();
                    return;
                }
                conflict = remaining;
                dialog.Message(Get(remaining.IsStaged ? "StageAdded" : "VersionChanged"));
                RefreshVersions();
            }
            catch (Exception ex) when (EventFile.IsFileError(ex)) { dialog.Busy(false, Get("FileError")); }
            catch (Exception) { dialog.Busy(false, Get("SyncFailed")); }
        };
        await dialog.ShowAsync(host, panel, export, merge, dialog.CloseButton());
    }

    private static string EventSummary(Event ev)
    {
        // Calendar conversion may fill in a missing time zone on legacy dates.
        // Preview must not mutate a version before it is selected or exported.
        var t = ev.dateTime.Clone();
        if (t.year is < EventDateFields.FirstGregorianYear or > EventDateFields.LastGregorianYear)
            return R.ui_event_detail_time_out_of_range;
        var (year, month, day) = EventDateFields.FromDate(t, ev.calendar);
        string monthLabel = month == 0
            ? string.Format(R.editor_month_leap, ChineseLunisolar.LunisolarDateTime.GetLeapMonth(year)).Trim()
            : month.ToString("00");
        var delta = t.timeZoneDelta ?? (int)TimeZoneInfo.Local.BaseUtcOffset.TotalMinutes;
        long absoluteMinutes = Math.Abs((long)delta);
        string time = FormattableString.Invariant(
            $"{year:D4}-{monthLabel}-{day:00} {t.hour:00}:{t.minute:00}:{t.second:00} UTC{(delta < 0 ? "-" : "+")}{absoluteMinutes / 60:00}:{absoluteMinutes % 60:00}");
        string calendar = ev.calendar switch
        {
            CalendarTypes.ChineseLunisolar => R.editor_calendar_lunisolar,
            CalendarTypes.UmmAlQura => R.editor_calendar_alhijri,
            CalendarTypes.Persian => R.editor_calendar_persian,
            CalendarTypes.Hebrew => R.editor_calendar_hebrew,
            _ => R.editor_calendar_gregorian,
        };
        string unit = ev.loopType switch
        {
            LoopTypes.Seconds => R.editor_loop_second,
            LoopTypes.Minutes => R.editor_loop_minute,
            LoopTypes.Hours => R.editor_loop_hour,
            LoopTypes.Days => R.editor_loop_day,
            LoopTypes.Months => R.editor_loop_month,
            LoopTypes.Years => R.editor_loop_year,
            _ => "",
        };
        string summary = ev.loopType == LoopTypes.None ? time + "  ·  " + calendar
            : $"{time}  ·  {calendar}  ·  {R.editor_loop} {ev.loopValue} {unit}";
        return DisplayNumbers.Format(summary, R.Culture);
    }
}
