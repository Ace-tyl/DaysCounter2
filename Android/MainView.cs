using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using TextResources = DaysCounter2.Lang.Resources;
using DaysCounter2.Utils;
using DaysCounter2.Utils.Updates;

namespace DaysCounter2.Mobile;

internal sealed class MainView : UserControl
{
    private static readonly FilePickerFileType EventFileType = new("Days Counter 2 (.dc2e)")
    {
        Patterns = ["*.dc2e"],
        MimeTypes = ["application/octet-stream", "application/json"],
    };

    private readonly WorkspaceManager workspaces;
    private readonly WorkspaceAutoSync autoSync;
    private readonly TextBlock syncStatus = MobileApp.WithFontSize(new TextBlock
    {
        TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Gray
    }, 13);
    private readonly Button syncButton = new()
    {
        IsVisible = false, Padding = new Thickness(0), MinHeight = 36,
        HorizontalAlignment = HorizontalAlignment.Left, HorizontalContentAlignment = HorizontalAlignment.Left,
        Background = Brushes.Transparent, BorderThickness = new Thickness(0)
    };
    private Action? exitSettings;
    private readonly SettingsManager settings;
    private List<Event> events => workspaces.Current.Events;
    private readonly HashSet<string> selected = [];
    private readonly Dictionary<string, EventRow> cards = [];
    private readonly Grid root = new();
    private readonly TextBlock nowLabel = MobileApp.WithFontSize(new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.7 }, 13);
    private readonly TextBox search = new();
    private readonly EventSearch eventSearch = new();
    private readonly Button clearSearch;
    private readonly StackPanel rows = new() { Spacing = 10, Margin = new Thickness(16, 4, 16, 12) };
    private readonly Button done = new() { MinHeight = 44 };
    private readonly TextBlock doneLabel = MobileApp.ButtonText(string.Empty);
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };

    private Control? overlay;
    private Button? updateButton;
    private bool updateNotice;
    private Control? page;
    private DateTimeOffset lastListSample;
    private DateTimeOffset? frozenClock;
    private Grid home = null!;

    internal MainView(MobileFiles files, SettingsManager settings)
    {
        MobileApp.WithFontSize(this, FontSize);
        this.settings = settings;
        workspaces = new WorkspaceManager(files.DataPath, settings);
        clearSearch = HomeControls.AddClearButton(search, 40);
        syncButton.Content = syncStatus;
        autoSync = new WorkspaceAutoSync(RefreshAfterSync, text =>
        {
            syncStatus.Text = text;
            syncButton.IsVisible = text.Length > 0;
            syncButton.IsEnabled = selected.Count == 0 && workspaces.Current.Activity != SyncActivity.Syncing;
            AutomationProperties.SetName(syncButton, $"{HomeText.Get("syncNow")} · {text}");
        }, message => ShowNotice(WorkspaceText.Get("OnlineSync"), message),
            (workspace, conflict) => WorkspaceViews.ConflictAsync(root, workspace, conflict));
        syncButton.Click += (_, _) => { if (CanSyncHome) autoSync.SyncNow(); };
        Content = root;
        bool ready = true;
        try { workspaces.Initialize(); }
        catch (Exception e) when (EventFile.IsFileError(e)) { ready = false; }
        BuildHome();
        if (!ready) ShowNotice(MobileText.Actions, MobileText.FileError);
        search.TextChanged += (_, _) => Refresh(force: true);
        ActualThemeVariantChanged += (_, _) => Refresh(force: true);
        timer.Tick += async (_, _) =>
        {
            Refresh();
            if (CanSyncHome && workspaces.Current.Activity != SyncActivity.Syncing &&
                workspaces.LunarNotices.Pending(events) is { Length: > 0 } changes)
            {
                await WorkspaceViews.ShowLunarChangesAsync(root, workspaces, changes);
                return;
            }
            if (CanSyncHome) autoSync.PollIfDue();
            UpdateTick?.Invoke();
            RefreshUpdateButton();
        };
        AttachedToVisualTree += (_, _) =>
        {
            Resume();
            if (ready) autoSync.Activate(workspaces.Current);
        };
        DetachedFromVisualTree += (_, _) =>
        {
            autoSync.Stop();
            Pause();
        };
    }

    private void BuildHome()
    {
        FlowDirection = LanguageManager.languages.Find(item => item.id == settings.languageId)?.flowDirection
            ?? FlowDirection.LeftToRight;
        FontFamily = string.IsNullOrWhiteSpace(settings.windowFont) ? FontFamily.Default : FontFamily.Parse(settings.windowFont);
        root.Children.Clear();
        // The heading can be either pinned or part of the scrolling event list.
        foreach (var control in new Control[] { done, nowLabel, syncButton, search, rows })
            if (control.Parent is Panel oldPanel)
                oldPanel.Children.Remove(control);

        var layout = home = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        var heading = new StackPanel { Spacing = 4, Margin = new Thickness(16, 14, 16, 10) };
        var titleRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        var title = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        title.Children.Add(MobileApp.WithFontSize(new TextBlock
        {
            Text = workspaces.Current.Name, FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
            MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis,
        }, 26));
        var chevron = new PathIcon
        {
            Width = 13, Height = 8, Opacity = 0.65, VerticalAlignment = VerticalAlignment.Center,
            Data = Geometry.Parse("M0,2 L2,0 7,5 12,0 14,2 7,9 Z")
        };
        Grid.SetColumn(chevron, 1);
        title.Children.Add(chevron);
        var workspaceButton = new Button
        {
            Content = title, Padding = new Thickness(0), MinHeight = 44, HorizontalAlignment = HorizontalAlignment.Left,
            Background = Brushes.Transparent, BorderThickness = new Thickness(0)
        };
        AutomationProperties.SetName(workspaceButton, $"{HomeText.Get("switchWorkspace")} · {workspaces.Current.Name}");
        workspaceButton.Click += (_, _) => ShowSheet(HomeText.Get("switchWorkspace"),
            HomeControls.WorkspaceOptions(workspaces, SwitchWorkspace, 48));
        titleRow.Children.Add(workspaceButton);
        done.Content = doneLabel;
        done.Click -= FinishSelection;
        done.Click += FinishSelection;
        Grid.SetColumn(done, 1);
        titleRow.Children.Add(done);
        heading.Children.Add(syncButton);
        heading.Children.Add(titleRow);
        heading.Children.Add(nowLabel);
        AutomationProperties.SetName(clearSearch, HomeText.Get("clearSearch"));
        search.Watermark = TextResources.ui_search;
        search.MinHeight = 44;
        search.Margin = new Thickness(0, 8, 0, 0);
        heading.Children.Add(search);
        home.Children.Add(heading);
        var feed = new StackPanel { Children = { rows } };
        var scroll = new ScrollViewer { Content = feed, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Grid.SetRow(scroll, 1);
        home.Children.Add(scroll);

        var actionButton = ActionButton("☰  " + MobileText.Actions, ShowMenu);
        AutomationProperties.SetName(actionButton, MobileText.Actions);
        actionButton.Margin = new Thickness(16, 8, 16, 12);
        Grid.SetRow(actionButton, 2);
        home.Children.Add(actionButton);
        layout.LayoutUpdated += (_, _) =>
        {
            if (layout.Bounds.Height <= 0) return;
            // Keep Actions accessible even with a large font or a short landscape viewport.
            bool compact = layout.Bounds.Height < heading.DesiredSize.Height + actionButton.DesiredSize.Height + 96;
            if (compact == (heading.Parent == feed)) return;
            bool restoreFocus = search.IsFocused;
            if (compact)
            {
                layout.Children.Remove(heading);
                feed.Children.Insert(0, heading);
            }
            else
            {
                feed.Children.Remove(heading);
                layout.Children.Insert(0, heading);
            }
            if (restoreFocus) search.Focus();
        };
        root.Children.Add(home);
        UpdateSelection();
        Refresh(force: true);
    }

    internal void Refresh() => Refresh(force: false);

    private bool CanSyncHome => page == null && overlay == null && selected.Count == 0
        && root.Children.LastOrDefault() == home;

    internal byte UpdateMode => settings.updateMode;
    internal bool CanInstallUpdate => timer.IsEnabled && CanSyncHome && workspaces.Current.Activity != SyncActivity.Syncing;
    internal bool CanPromptUpdate => CanInstallUpdate && !search.IsFocused;
    internal event Action? UpdateTick;
    internal Func<(string Label, Action? Click)>? UpdateMenu { get; set; }

    internal void CloseUpdateNotice()
    {
        if (updateNotice) CloseOverlay();
    }

    private void RefreshUpdateButton()
    {
        if (updateButton == null || UpdateMenu == null) return;
        var (label, click) = UpdateMenu();
        updateButton.IsEnabled = click != null;
        if (updateButton.Content is TextBlock text && text.Text != label)
        {
            text.Text = label;
            AutomationProperties.SetName(updateButton, label);
        }
    }

    internal void Resume()
    {
        Refresh();
        if (TopLevel.GetTopLevel(this) == null || timer.IsEnabled) return;
        timer.Start();
        // Cold starts sync on attachment. Resuming an already open home page
        // from the launcher doesn't attach the view again.
        if (CanSyncHome) autoSync.ResumeHome();
    }

    internal void Pause() => timer.Stop();

    private void Refresh(bool force)
    {
        DateTimeOffset clock = DateTimeOffset.Now;
        CultureInfo culture = TextResources.Culture ?? CultureInfo.InvariantCulture;
        nowLabel.Text = TextResources.ui_currentTime + EventPresentation.FormatDateTime(clock.LocalDateTime, culture,
            TextResources.ui_outOfRange, settings);

        if (page is EventDetailView detail)
        {
            detail.Refresh(clock, IsDark);
            return;
        }
        if (page != null || (!force && selected.Count > 0))
            return;

        clock = frozenClock ?? clock;
        lastListSample = clock;
        var now = new MyDateTime(clock);
        long current = now.GetJulianSecond();
        var matches = eventSearch.Filter(events, search.Text);
        var visible = new List<(Event Event, long Destination, long Delta)>(matches.Count);
        foreach (var (ev, _, _) in matches)
        {
            long destination = ev.GetDestinationJulian(now, current);
            visible.Add((ev, destination, destination - current));
        }

        var ordered = visible.OrderBy(item => item.Delta < 0).ThenBy(item => Math.Abs(item.Delta))
            .ThenBy(item => item.Event.name, StringComparer.CurrentCulture).ToList();
        if (ordered.Count == 0)
        {
            var message = HomeText.Get(events.Count == 0 ? "noEvents" : "noMatches");
            if (rows.Children.Count != 1 || rows.Children[0] is not TextBlock)
            {
                rows.Children.Clear();
                rows.Children.Add(new TextBlock
                {
                    Text = message, Opacity = 0.7, TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 28, 0, 16)
                });
            }
            else if (rows.Children[0] is TextBlock empty)
                empty.Text = message;
            return;
        }

        var visibleCards = new List<EventRow>(ordered.Count);
        foreach (var item in ordered)
        {
            if (!cards.TryGetValue(item.Event.uuid, out EventRow? row))
            {
                row = new EventRow(item.Event, TapEvent, HoldEvent);
                cards.Add(item.Event.uuid, row);
            }
            row.Update(item.Event, item.Destination, item.Delta, settings, culture, IsDark, selected.Contains(item.Event.uuid));
            visibleCards.Add(row);
        }
        if (!rows.Children.SequenceEqual(visibleCards))
        {
            rows.Children.Clear();
            foreach (EventRow card in visibleCards)
                rows.Children.Add(card);
        }
    }

    private bool IsDark => ActualThemeVariant == ThemeVariant.Dark;

    private void TapEvent(Event ev)
    {
        if (selected.Count > 0)
        {
            ToggleSelection(ev.uuid);
            return;
        }
        OpenPage(new EventDetailView(ev, settings, BackToHome, () => OpenEditor(ev)));
        Refresh();
    }

    private void HoldEvent(Event ev) => ToggleSelection(ev.uuid);

    private void ToggleSelection(string uuid)
    {
        if (!selected.Add(uuid))
            selected.Remove(uuid);
        UpdateSelection();
        if (selected.Count == 0)
            Refresh(force: true);
    }

    private void FinishSelection(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        selected.Clear();
        UpdateSelection();
        Refresh(force: true);
    }

    private void UpdateSelection()
    {
        frozenClock = selected.Count == 0 ? null : frozenClock ?? lastListSample;
        syncButton.IsEnabled = selected.Count == 0 && workspaces.Current.Activity != SyncActivity.Syncing;
        done.IsVisible = selected.Count > 0;
        doneLabel.Text = selected.Count > 0 ? $"{MobileText.Done} ({DisplayNumbers.Format(selected.Count.ToString())})" : MobileText.Done;
        AutomationProperties.SetName(done, doneLabel.Text);
        foreach (var (uuid, card) in cards)
            card.ShowSelection(selected.Contains(uuid));
    }

    private void OpenPage(Control next)
    {
        CloseOverlay();
        if (page != null)
            root.Children.Remove(page);
        page = next;
        home.IsVisible = false;
        root.Children.Add(next);
    }

    private void BackToHome()
    {
        if (page != null)
        {
            root.Children.Remove(page);
            page = null;
        }
        home.IsVisible = true;
        Refresh(force: true);
    }

    internal bool TryGoBack()
    {
        if (WorkspaceViews.TryGoBack(root)) return true;
        if (overlay != null)
        {
            CloseOverlay();
            return true;
        }
        if (page is SettingsView settingsView)
        {
            if (!settingsView.DismissOverlay()) exitSettings?.Invoke();
            return true;
        }
        if (page is EventEditorView editor && editor.DismissColorPicker())
            return true;
        if (page != null)
        {
            BackToHome();
            return true;
        }
        if (selected.Count > 0)
        {
            selected.Clear();
            UpdateSelection();
            Refresh(force: true);
            return true;
        }
        return false;
    }

    private void OpenEditor(Event? original)
    {
        OpenPage(new EventEditorView(original, settings.NewEventCalendar, saved =>
        {
            var updated = events.ToList();
            int index = original is null ? -1 : updated.FindIndex(ev => ev.uuid == original.uuid);
            if (index < 0)
                updated.Add(saved);
            else
                updated[index] = saved;
            if (!TrySaveEvents(updated))
                return;
            selected.Clear();
            UpdateSelection();
            BackToHome();
        }, BackToHome));
    }

    private void RefreshAfterSync()
    {
        cards.Clear();
        // Selection may have started while the page was downloading.
        selected.IntersectWith(events.Select(ev => ev.uuid));
        UpdateSelection();
        Refresh(force: true);
    }

    private void SwitchWorkspace(Workspace next)
    {
        CloseOverlay();
        if (next == workspaces.Current) return;
        try { workspaces.Select(next); }
        catch (Exception ex) when (EventFile.IsFileError(ex))
        {
            ShowNotice(HomeText.Get("switchWorkspace"), MobileText.FileError);
            return;
        }
        ReloadHome(switched: true);
    }

    private void ReloadHome(bool switched)
    {
        if (switched) search.Clear();
        selected.Clear();
        cards.Clear();
        page = null;
        BuildHome();
        autoSync.Activate(workspaces.Current);
        UpdateTick?.Invoke();
    }

    private void OpenSettings()
    {
        autoSync.EnterSettings();
        var previous = workspaces.Current;
        void Finish()
        {
            exitSettings = null;
            ReloadHome(previous != workspaces.Current);
        }
        exitSettings = Finish;
        OpenPage(new SettingsView(settings, workspaces, () =>
        {
            MobileApp.ResourcesForLanguage(settings);
            Finish();
        }, Finish));
    }

    private void ShowMenu()
    {
        if (overlay != null)
        {
            CloseOverlay();
            return;
        }
        List<Event> chosen = events.Where(ev => selected.Contains(ev.uuid)).ToList();
        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto"), ColumnSpacing = 8, RowSpacing = 8 };
        AddAction(TextResources.ui_new, () => OpenEditor(null), 0, 0);
        AddAction(TextResources.ui_edit, () => OpenEditor(chosen.Single()), 0, 1, chosen.Count == 1);
        AddAction(TextResources.ui_import, async () => await Import(), 1, 0);
        AddAction(TextResources.ui_export, async () => await Export(chosen), 1, 1,
            chosen.Count > 0 || eventSearch.Filter(events, search.Text).Count > 0);
        AddAction(TextResources.ui_settings, OpenSettings, 2, 0);
        AddAction(TextResources.ui_delete, () => ConfirmDelete(chosen), 2, 1, chosen.Count > 0);
        if (chosen.Count == 0 && UpdateMenu != null)
        {
            actions.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            updateButton = ActionButton("", () => { CloseOverlay(); UpdateMenu?.Invoke().Click?.Invoke(); });
            RefreshUpdateButton();
            Grid.SetRow(updateButton, 3);
            Grid.SetColumnSpan(updateButton, 2);
            actions.Children.Add(updateButton);
        }
        ShowSheet(MobileText.Actions, actions);

        void AddAction(string label, Action action, int row, int column, bool enabled = true)
        {
            var button = ActionButton(label, () => { CloseOverlay(); action(); });
            button.IsEnabled = enabled;
            Grid.SetRow(button, row);
            Grid.SetColumn(button, column);
            actions.Children.Add(button);
        }
    }

    private void ConfirmDelete(List<Event> chosen)
    {
        string message = chosen.Count == 1 ? TextResources.ui_delete_warn : DisplayNumbers.Counts(TextResources.ui_delete_warn_multi, chosen.Count);
        ShowNotice(TextResources.ui_delete_warn_title, message, () =>
        {
            var removed = chosen.Select(ev => ev.uuid).ToHashSet();
            if (TrySaveEvents(events.Where(ev => !removed.Contains(ev.uuid)).ToList()))
            {
                selected.Clear();
                UpdateSelection();
                Refresh(force: true);
            }
        }, TextResources.ui_delete);
    }

    private async Task Import()
    {
        IStorageProvider? storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage?.CanOpen != true)
        {
            ShowNotice(TextResources.ui_import, MobileText.FileError);
            return;
        }

        try
        {
            var picked = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = TextResources.ui_import_from, FileTypeFilter = [EventFileType, FilePickerFileTypes.All],
            });
            if (picked.Count == 0)
                return;
            using var file = picked[0];
            using Stream stream = await file.OpenReadAsync();
            List<Event> imported = EventFile.ReadImport(stream);
            var existing = events.Select(ev => ev.uuid).ToHashSet();
            List<Event> additions = imported
                .Where(ev => ev is not null && ev.dateTime?.IsValidData() == true && existing.Add(ev.uuid)).ToList();
            if (additions.Count == 0)
            {
                ShowNotice(TextResources.ui_import, DisplayNumbers.Counts(TextResources.ui_import_wasted, imported.Count));
                return;
            }
            ShowNotice(TextResources.ui_import, DisplayNumbers.Counts(TextResources.ui_import_warn, additions.Count, imported.Count - additions.Count), () =>
            {
                var activeIds = events.Select(e => e.uuid).ToHashSet();
                if (TrySaveEvents([..events, ..additions.Where(e => activeIds.Add(e.uuid))]))
                {
                    selected.Clear();
                    UpdateSelection();
                    Refresh(force: true);
                }
            }, TextResources.ui_import);
        }
        catch (Exception exception) when (IsFileException(exception))
        {
            ShowNotice(TextResources.ui_import, MobileText.FileError);
        }
    }

    private async Task Export(List<Event> chosen)
    {
        IStorageProvider? storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage?.CanSave != true)
        {
            ShowNotice(TextResources.ui_export, MobileText.FileError);
            return;
        }
        try
        {
            List<Event> exported = chosen.Count > 0 ? chosen :
                eventSearch.Filter(events, search.Text).Select(match => match.Event).ToList();
            if (exported.Count == 0)
                return;
            using var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = TextResources.ui_export_to, SuggestedFileName = TextResources.ui_export_defaultFilename,
                DefaultExtension = "dc2e", FileTypeChoices = [EventFileType],
            });
            if (file == null)
                return;
            using (Stream stream = await file.OpenWriteAsync())
                EventFile.WriteExport(stream, exported);
            ShowNotice(TextResources.ui_export_complete_title, DisplayNumbers.Counts(TextResources.ui_export_complete, exported.Count));
        }
        catch (Exception exception) when (IsFileException(exception))
        {
            ShowNotice(TextResources.ui_export, MobileText.FileError);
        }
    }

    private bool TrySaveEvents(List<Event> updated)
    {
        try
        {
            workspaces.Current.SaveEvents(updated);
            foreach (string uuid in cards.Keys.Except(events.Select(ev => ev.uuid)).ToArray())
                cards.Remove(uuid);
            return true;
        }
        catch (Exception exception) when (IsFileException(exception))
        {
            ShowNotice(MobileText.Actions, MobileText.FileError);
            return false;
        }
    }

    private static bool IsFileException(Exception exception) =>
        EventFile.IsFileError(exception);

    internal void ShowUpdateNotice(string message, Action? apply = null, string? applyLabel = null,
        Action? cancel = null, string? cancelLabel = null)
    {
        ShowNotice(UpdateText.Get("Title"), message, apply, applyLabel, cancel, cancelLabel);
        updateNotice = true;
    }

    private void ShowNotice(string title, string message, Action? apply = null, string? applyLabel = null,
        Action? cancel = null, string? cancelLabel = null)
    {
        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        if (apply != null)
            content.Children.Add(ActionButton(applyLabel ?? MobileText.Done, () => { CloseOverlay(); apply(); }));
        ShowSheet(title, content, cancel, cancelLabel);
    }

    private void ShowSheet(string title, Control content, Action? onCancel = null, string? cancelLabel = null)
    {
        CloseOverlay();
        var layer = new Grid();
        var backdrop = new Border { Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0)) };
        backdrop.Tapped += (_, _) => CloseOverlay();
        layer.Children.Add(backdrop);

        var stack = new StackPanel { Spacing = 12 };
        stack.Children.Add(MobileApp.WithFontSize(new TextBlock
        {
            Text = title, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap,
        }, 20));
        stack.Children.Add(content);
        var sheetContent = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), RowSpacing = 12, MaxHeight = 420 };
        sheetContent.Children.Add(new ScrollViewer
        {
            Content = stack, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        });
        var cancel = ActionButton(cancelLabel ?? MobileText.Cancel, () => { CloseOverlay(); onCancel?.Invoke(); });
        Grid.SetRow(cancel, 1);
        sheetContent.Children.Add(cancel);
        var sheet = new Border
        {
            VerticalAlignment = VerticalAlignment.Bottom, Padding = new Thickness(16),
            Background = IsDark ? new SolidColorBrush(Color.FromRgb(31, 35, 42)) : Brushes.White,
            CornerRadius = new CornerRadius(16, 16, 0, 0),
            Child = sheetContent,
        };
        layer.Children.Add(sheet);
        overlay = layer;
        root.Children.Add(layer);
    }

    private void CloseOverlay()
    {
        if (overlay == null)
            return;
        root.Children.Remove(overlay);
        overlay = null;
        updateNotice = false;
        updateButton = null;
    }

    internal static Button ActionButton(string text, Action action)
    {
        var button = new Button
        {
            Content = MobileApp.ButtonText(text),
            MinHeight = 46, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        AutomationProperties.SetName(button, text);
        button.Click += (_, _) => action();
        return button;
    }

    private sealed class EventRow : Border
    {
        private Event current;
        private readonly TextBlock name = MobileApp.WithFontSize(new TextBlock { FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }, 18);
        private readonly TextBlock timerText = MobileApp.WithFontSize(new TextBlock { TextWrapping = TextWrapping.Wrap }, 17);
        private readonly TextBlock target = MobileApp.WithFontSize(new TextBlock { TextWrapping = TextWrapping.Wrap }, 13);
        private readonly TextBlock check = MobileApp.WithFontSize(new TextBlock { Text = "✓", Margin = new Thickness(10, 0, 0, 0) }, 23);

        internal EventRow(Event ev, Action<Event> tap, Action<Event> hold)
        {
            current = ev;
            Padding = new Thickness(13, 11);
            CornerRadius = new CornerRadius(12);
            BorderThickness = new Thickness(2);
            var lines = new StackPanel { Spacing = 3, Children = { name, timerText, target } };
            // The whole card is a single gesture target, including its text.
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), IsHitTestVisible = false };
            grid.Children.Add(lines);
            Grid.SetColumn(check, 1);
            grid.Children.Add(check);
            Child = grid;
            Gestures.SetIsHoldingEnabled(this, true);
            Gestures.SetIsHoldWithMouseEnabled(this, true);
            // Android can report a tap on release after a stationary long press.
            // Reset on the next press, even if scrolling cancelled the previous hold.
            bool held = false;
            PointerPressed += (_, _) => held = false;
            Tapped += (_, args) =>
            {
                args.Handled = true;
                if (!held) tap(current);
            };
            Holding += (_, args) =>
            {
                args.Handled = true;
                if (args.HoldingState != HoldingState.Started || held) return;
                held = true;
                hold(current);
            };
        }

        internal void Update(Event ev, long destination, long delta, SettingsManager settings, CultureInfo culture, bool dark, bool selected)
        {
            current = ev;
            name.Text = ev.name;
            timerText.Text = EventPresentation.FormatTimer(delta, culture);
            target.IsVisible = settings.destinationShowingMode != (byte)DestinationShowingModes.None
                && (settings.destinationShowingMode != (byte)DestinationShowingModes.FutureOnly || delta >= 0);
            target.Text = target.IsVisible ? EventPresentation.GetDestinationText(destination, culture, TextResources.ui_outOfRange, settings) : "";
            Color baseColor = dark ? Color.FromRgb(31, 35, 42) : Color.FromRgb(244, 246, 249);
            Color surface = EventPresentation.Overlay(EventPresentation.GetBackground(ev, delta, settings), baseColor);
            Background = new SolidColorBrush(surface);
            var (foreground, muted) = EventPresentation.GetEventTextColors(surface, dark);
            name.Foreground = timerText.Foreground = check.Foreground = foreground;
            target.Foreground = new SolidColorBrush(muted);
            AutomationProperties.SetName(this, $"{ev.name}, {timerText.Text}");
            ShowSelection(selected);
        }

        internal void ShowSelection(bool selected)
        {
            check.IsVisible = selected;
            BorderBrush = selected ? check.Foreground : Brushes.Transparent;
        }
    }
}
