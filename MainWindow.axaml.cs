using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DaysCounter2.Utils;
using MsBox.Avalonia;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;

namespace DaysCounter2
{
    public sealed class DisplayedEvent : INotifyPropertyChanged
    {
        public string uuid => correspondEvent.uuid;
        public string name => correspondEvent.name;
        public long delta { get; private set; }
        public string timerText { get; private set; } = "";
        public string destinationText { get; private set; } = "";
        public SolidColorBrush brush { get; } = new();
        public IBrush foreground { get; private set; } = Brushes.Black;
        public SolidColorBrush destinationForeground { get; } = new();
        public InlineCollection nameInlines { get; } = [];
        public Event correspondEvent { get; }
        public event PropertyChangedEventHandler? PropertyChanged;

        internal DisplayedEvent(Event ev, int index, int length)
        {
            correspondEvent = ev;
            if (length == 0)
            {
                nameInlines.Add(new Run(ev.name));
                return;
            }
            if (index > 0) nameInlines.Add(new Run(ev.name[..index]));
            nameInlines.Add(new Run(ev.name.Substring(index, length)) { TextDecorations = TextDecorations.Underline });
            if (index + length < ev.name.Length) nameInlines.Add(new Run(ev.name[(index + length)..]));
        }

        internal void Refresh(MyDateTime now, long current, CultureInfo culture, Color listSurface, bool dark)
        {
            long destination = correspondEvent.GetDestinationJulian(now, current);
            delta = destination - current;
            var timer = EventPresentation.FormatTimer(delta, culture);
            if (timerText != timer)
            {
                timerText = timer;
                PropertyChanged?.Invoke(this, new(nameof(timerText)));
            }
            var mode = (DestinationShowingModes)App.settings.destinationShowingMode;
            var target = mode == DestinationShowingModes.None || mode == DestinationShowingModes.FutureOnly && delta < 0
                ? "" : EventPresentation.GetDestinationText(destination, culture, Lang.Resources.ui_outOfRange, App.settings);
            if (destinationText != target)
            {
                destinationText = target;
                PropertyChanged?.Invoke(this, new(nameof(destinationText)));
            }
            brush.Color = EventPresentation.GetBackground(correspondEvent, delta, App.settings);
            var surface = ColorSelector.Overlay(brush.Color, listSurface);
            var (normal, muted) = EventPresentation.GetEventTextColors(surface, dark);
            destinationForeground.Color = muted;
            if (foreground != normal)
            {
                foreground = normal;
                PropertyChanged?.Invoke(this, new(nameof(foreground)));
            }
        }

        internal static int Compare(DisplayedEvent a, DisplayedEvent b)
        {
            if ((a.delta < 0) != (b.delta < 0)) return a.delta < 0 ? 1 : -1;
            if (a.delta == b.delta) return a.name.CompareTo(b.name);
            return a.delta < 0 ? b.delta.CompareTo(a.delta) : a.delta.CompareTo(b.delta);
        }
    }

    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer refreshTimer = new();
        private WorkspaceManager workspaces = null!;
        private readonly WorkspaceAutoSync autoSync;
        private List<Event> events => workspaces?.Current.Events ?? [];
        private readonly EventSearch eventSearch = new();
        private IReadOnlyList<(Event Event, int Index, int Length)>? matches;
        private readonly List<DisplayedEvent> displayedEvents = [];
        private readonly Flyout workspacePicker = new();
        private readonly Button clearSearch;
        private CultureInfo culture = CultureInfo.InvariantCulture;
        private DateTimeOffset lastListTime;
        string? pressedEventUuid;

        public MainWindow()
        {
            InitializeComponent();
            clearSearch = HomeControls.AddClearButton(SearchBox, 30);
            autoSync = new WorkspaceAutoSync(DisplayWorkspace, ShowSyncStatus, ShowError,
                (workspace, conflict) => WorkspaceViews.ConflictAsync(this, workspace, conflict));
            TimerList.AddHandler(PointerPressedEvent, TimerList_PointerPressed, RoutingStrategies.Tunnel);
        }

        private void Window_Loaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            workspaces = new WorkspaceManager(App.appDataPath, App.settings, App.fileName == "" ? null : App.appFilePath);
            bool ready = true;
            try { workspaces.Initialize(); }
            catch (Exception ex) when (EventFile.IsFileError(ex))
            {
                ready = false;
                ShowError(WorkspaceText.Get("FileError"));
            }
            refreshTimer.Tick += RefreshTimer;
            refreshTimer.Interval = TimeSpan.FromMilliseconds(1000 - DateTimeOffset.Now.Millisecond);
            refreshTimer.Start();
            ApplyLanguage();
            DisplayWorkspace();
            if (ready) autoSync.Activate(workspaces.Current);
            StartUpdateCheck();
        }

        private void ApplyLanguage()
        {
            culture = CultureInfo.CreateSpecificCulture(Lang.Resources.Culture.Name);
            SearchBox.Watermark = Lang.Resources.ui_search;
            NewEventButton.Content = Lang.Resources.ui_new;
            EditButton.Content = Lang.Resources.ui_edit;
            ImportButton.Content = Lang.Resources.ui_import;
            SettingsButton.Content = Lang.Resources.ui_settings;
            UpdateSelectionButtons();
            var clear = HomeText.Get("clearSearch");
            AutomationProperties.SetName(clearSearch, clear);
            ToolTip.SetTip(clearSearch, clear);
            ToolTip.SetTip(WorkspaceButton, HomeText.Get("switchWorkspace"));
            ToolTip.SetTip(SyncButton, HomeText.Get("syncNow"));
            UpdateWorkspaceLabel();
            UpdateEmptyListText();
            RefreshUpdateStatusLanguage();
        }

        private void UpdateEmptyListText() =>
            EmptyListText.Text = HomeText.Get(events.Count == 0 ? "noEvents" : "noMatches");

        private void UpdateWorkspaceLabel() =>
            AutomationProperties.SetName(WorkspaceButton, $"{HomeText.Get("switchWorkspace")} · {workspaces.Current.Name}");

        private void DisplayWorkspace()
        {
            var current = workspaces.Current;
            App.appFilePath = current.FilePath;
            App.fileName = current.IsFile ? Path.GetFileNameWithoutExtension(current.FilePath) : "";
            Title = current.IsFile ? $"{App.appName} - {App.fileName} ({current.FilePath})" : current.Name;
            TitleText.Text = current.IsFile ? App.fileName : current.Name;
            UpdateWorkspaceLabel();
            TimerList.SelectedIndex = -1;
            pressedEventUuid = null;
            RefreshWindow();
        }

        private void ShowSyncStatus(string status)
        {
            SyncStatusText.Text = status;
            SyncButton.IsVisible = status.Length > 0;
            SyncButton.IsEnabled = workspaces.Current.Activity != SyncActivity.Syncing && TimerList.SelectedItems?.Count is not > 1;
            AutomationProperties.SetName(SyncButton, $"{HomeText.Get("syncNow")} · {status}");
        }

        private void SyncButton_Click(object? sender, RoutedEventArgs e) => autoSync.SyncNow();

        private void WorkspaceButton_Click(object? sender, RoutedEventArgs e)
        {
            if (workspacePicker.IsOpen) return;
            workspacePicker.Content = new ScrollViewer
            {
                MaxHeight = 360, Width = 360, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = HomeControls.WorkspaceOptions(workspaces, SwitchWorkspace, 40)
            };
            workspacePicker.ShowAt(WorkspaceButton);
        }

        private void SwitchWorkspace(Workspace next)
        {
            workspacePicker.Hide();
            if (workspaces.Current == next) return;
            try { workspaces.Select(next); }
            catch (Exception ex) when (EventFile.IsFileError(ex))
            {
                ShowError(WorkspaceText.Get("FileError"));
                return;
            }
            SearchBox.Clear();
            DisplayWorkspace();
            autoSync.Activate(next);
        }

        private async void ShowError(string message) =>
            await MessageBoxManager.GetMessageBoxStandard(App.appName, message).ShowWindowDialogAsync(this);

        private void SaveEvents(List<Event> updated)
        {
            try
            {
                workspaces.Current.SaveEvents(updated);
                DisplayWorkspace();
            }
            catch (Exception ex) when (EventFile.IsFileError(ex)) { ShowError(WorkspaceText.Get("FileError")); }
        }

        private async void RefreshTimer(object? sender, EventArgs e)
        {
            var now = DateTimeOffset.Now;
            refreshTimer.Interval = TimeSpan.FromMilliseconds(1000 - now.Millisecond);
            RefreshWindow(now);
            if (!workspacePicker.IsOpen && !OwnedWindows.Any() && TimerList.SelectedItems?.Count is not > 1)
            {
                if (workspaces.Current.Activity != SyncActivity.Syncing &&
                    workspaces.LunarNotices.Pending(events) is { Length: > 0 } changes)
                {
                    await WorkspaceViews.ShowLunarChangesAsync(this, workspaces, changes);
                    return;
                }
                TryPromptUpdate();
                if (!promptingUpdate) autoSync.PollIfDue();
            }
        }

        public void RefreshWindow()
        {
            RefreshWindow(DateTimeOffset.Now);
        }

        public void RefreshWindow(DateTimeOffset now) => RefreshWindow(now, refreshPaused: false);

        private void RefreshWindow(DateTimeOffset now, bool refreshPaused)
        {
            CurrentTimeText.Text = Lang.Resources.ui_currentTime
                + EventPresentation.FormatDateTime(now.LocalDateTime, culture, Lang.Resources.ui_outOfRange, App.settings);

            if (TimerList.SelectedItems?.Count > 1)
            {
                // Translate the frozen countdown without advancing it during multi-selection.
                if (!refreshPaused) return;
                now = lastListTime;
            }
            else lastListTime = now;

            MyDateTime myNow = new(now);
            long myNowJulian = myNow.GetJulianSecond();
            var results = eventSearch.Filter(events, SearchBox.Text);
            bool rebuild = !ReferenceEquals(matches, results);
            if (rebuild)
            {
                matches = results;
                displayedEvents.Clear();
                foreach (var (ev, index, length) in results)
                    displayedEvents.Add(new DisplayedEvent(ev, index, length));
                EmptyListText.IsVisible = results.Count == 0;
                if (results.Count == 0) UpdateEmptyListText();
            }

            Color listSurface = EventPresentation.GetSurfaceColor(this, TimerList.Background);
            bool dark = ActualThemeVariant == ThemeVariant.Dark;
            // Most ticks only change the timer text. Rebind the list only when the
            // matching events or their order change (e.g. a recurrence rolls over).
            bool reorder = false;
            for (int i = 0; i < displayedEvents.Count; i++)
            {
                var row = displayedEvents[i];
                row.Refresh(myNow, myNowJulian, culture, listSurface, dark);
                if (i > 0 && DisplayedEvent.Compare(displayedEvents[i - 1], row) > 0)
                    reorder = true;
            }
            if (!rebuild && !reorder) return;
            if (reorder) displayedEvents.Sort(DisplayedEvent.Compare);
            var selected = (TimerList.SelectedItem as DisplayedEvent)?.uuid;
            TimerList.ItemsSource = displayedEvents.ToArray();
            TimerList.SelectedIndex = selected == null ? -1 : displayedEvents.FindIndex(row => row.uuid == selected);
            if (TimerList.SelectedIndex == -1) UpdateExportButtonContent(displayedEvents.Count);
        }

        private async void NewEventButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            EventEditor editor = new();
            await editor.ShowDialog(this);
            if (editor.savedEvent != null)
            {
                SaveEvents([.. events, editor.savedEvent]);
            }
        }

        void UpdateExportButtonContent(int items)
        {
            if (items == 0)
            {
                ExportButton.Content = Lang.Resources.ui_export;
                ExportButton.IsEnabled = false;
            }
            else if (items == 1)
            {
                ExportButton.Content = Lang.Resources.ui_export;
                ExportButton.IsEnabled = true;
            }
            else
            {
                ExportButton.Content = DisplayNumbers.Counts(Lang.Resources.ui_export_number, items);
                ExportButton.IsEnabled = true;
            }
        }

        private async void TimerList_PointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (e.GetCurrentPoint(TimerList).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
            {
                return;
            }

            var item = (e.Source as Control)?.FindAncestorOfType<ListBoxItem>(includeSelf: true);
            var clickedEvent = item?.DataContext as DisplayedEvent;
            string? previousEventUuid = pressedEventUuid;
            pressedEventUuid = clickedEvent?.uuid;

            // A refresh may replace the row between clicks, so compare the events by UUID.
            if (e.ClickCount != 2 || clickedEvent == null || clickedEvent.uuid != previousEventUuid)
            {
                return;
            }

            pressedEventUuid = null;
            e.Handled = true;
            var details = new EventDetailWindow(clickedEvent.correspondEvent,
                () => EventPresentation.GetSurfaceColor(this, TimerList.Background));
            await details.ShowDialog(this);
        }

        private void TimerList_SelectionChanged(object? sender, SelectionChangedEventArgs e) => UpdateSelectionButtons();

        private void UpdateSelectionButtons()
        {
            SyncButton.IsEnabled = workspaces?.Current.Activity != SyncActivity.Syncing && TimerList.SelectedItems?.Count is not > 1;
            if (TimerList.SelectedItems == null || TimerList.SelectedIndex == -1)
            {
                DeleteButton.IsEnabled = false;
                EditButton.IsEnabled = false;
                DeleteButton.Content = Lang.Resources.ui_delete;
                UpdateExportButtonContent(displayedEvents.Count);
            }
            else
            {
                DeleteButton.IsEnabled = true;
                if (TimerList.SelectedItems.Count == 1)
                {
                    EditButton.IsEnabled = true;
                    DeleteButton.Content = Lang.Resources.ui_delete;
                    UpdateExportButtonContent(1);
                }
                else
                {
                    EditButton.IsEnabled = false;
                    DeleteButton.Content = DisplayNumbers.Counts(Lang.Resources.ui_delete_number, TimerList.SelectedItems.Count);
                    UpdateExportButtonContent(TimerList.SelectedItems.Count);
                }
            }
        }

        private async void DeleteButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (TimerList.SelectedItems == null)
            {
                return;
            }
            var selectedUuids = TimerList.SelectedItems.Cast<DisplayedEvent>().Select(e => e.uuid).ToHashSet();
            int selectedItemsCount = selectedUuids.Count;
            string question = selectedItemsCount == 1 ? Lang.Resources.ui_delete_warn
                : DisplayNumbers.Counts(Lang.Resources.ui_delete_warn_multi, selectedItemsCount);
            if (!await WorkspaceViews.ConfirmAsync(this, question)) return;
            SaveEvents(events.Where(ev => !selectedUuids.Contains(ev.uuid)).ToList());
        }

        private async void EditButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (TimerList.SelectedItem == null)
            {
                return;
            }
            string selectedUuid = ((DisplayedEvent)TimerList.SelectedItem).uuid;
            var original = events.Find(ev => ev.uuid == selectedUuid);
            if (original == null) return;
            EventEditor editor = new(original);
            await editor.ShowDialog(this);
            if (editor.savedEvent != null)
            {
                var updated = events.Where(e => e.uuid != selectedUuid).ToList();
                updated.Add(editor.savedEvent);
                SaveEvents(updated);
            }
        }

        private async void SettingsButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            var previousMode = App.settings.updateMode;
            var appearance = (App.settings.languageId, App.settings.windowFont);
            autoSync.EnterSettings();
            var old = workspaces.Current;
            var previousEvents = events;
            SettingsWindow settingsWindow = new(workspaces);
            bool saved = await settingsWindow.ShowDialog<bool>(this);
            if (saved && appearance != (App.settings.languageId, App.settings.windowFont) && App.Current is App app)
            {
                app.ApplyAppearance();
                ApplyLanguage();
            }
            if (old != workspaces.Current || previousEvents != events)
            {
                if (old != workspaces.Current) SearchBox.Clear();
                DisplayWorkspace();
            }
            else if (saved) RefreshWindow(DateTimeOffset.Now, refreshPaused: true);
            autoSync.Activate(workspaces.Current);
            if (previousMode != App.settings.updateMode) StartUpdateCheck();
        }

        private void Window_Closed(object? sender, EventArgs e)
        {
            refreshTimer.Stop();
            autoSync.Stop();
            FinishUpdates();
        }

        private void SearchBox_TextChanged(object? sender, TextChangedEventArgs e)
        {
            TimerList.SelectedIndex = -1;
            pressedEventUuid = null;
            RefreshWindow();
        }

        static FilePickerFileType Dc2eFileType = new("Days Counter 2 Events")
        {
            Patterns = ["*.dc2e"]
        };

        private async void ExportButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            List<Event> exportedEvents = [];
            if (TimerList.SelectedItems == null || TimerList.SelectedIndex == -1)
            {
                foreach (var item in TimerList.Items)
                {
                    if (item == null)
                    {
                        continue;
                    }
                    exportedEvents.Add(((DisplayedEvent)item).correspondEvent);
                }
            }
            else
            {
                foreach (var item in TimerList.SelectedItems)
                {
                    if (item == null)
                    {
                        continue;
                    }
                    exportedEvents.Add(((DisplayedEvent)item).correspondEvent);
                }
            }
            if (exportedEvents.Count == 0)
            {
                return;
            }
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Lang.Resources.ui_export_to,
                SuggestedFileName = Lang.Resources.ui_export_defaultFilename,
                DefaultExtension = "dc2e",
                FileTypeChoices = [Dc2eFileType]
            });
            if (file != null)
            {
                try
                {
                    using var stream = await file.OpenWriteAsync();
                    EventFile.WriteExport(stream, exportedEvents);
                }
                catch (Exception ex) when (EventFile.IsFileError(ex))
                {
                    ShowError(WorkspaceText.Get("FileError"));
                    return;
                }
                finally { file.Dispose(); }
                var msgbox = MessageBoxManager.GetMessageBoxStandard(Lang.Resources.ui_export_complete_title,
                    DisplayNumbers.Counts(Lang.Resources.ui_export_complete, exportedEvents.Count));
                await msgbox.ShowWindowDialogAsync(this);
            }
        }

        private async void ImportButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            var file = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Lang.Resources.ui_import_from,
                AllowMultiple = false,
                FileTypeFilter = [Dc2eFileType]
            });
            if (file != null && file.Count > 0)
            {
                List<Event> newEvents;
                try
                {
                    using var selected = file[0];
                    using var stream = await selected.OpenReadAsync();
                    newEvents = EventFile.ReadImport(stream);
                }
                catch (Exception ex) when (EventFile.IsFileError(ex))
                {
                    ShowError(WorkspaceText.Get("FileError"));
                    return;
                }
                var eventUuids = events.Select(e => e.uuid).ToHashSet();
                List<Event> willInsertEvents = [];
                foreach (var ev in newEvents)
                {
                    if (!eventUuids.Contains(ev.uuid))
                    {
                        willInsertEvents.Add(ev);
                    }
                }
                if (willInsertEvents.Count == 0)
                {
                    var msgbox = MessageBoxManager.GetMessageBoxStandard(Lang.Resources.ui_import,
                        DisplayNumbers.Counts(Lang.Resources.ui_import_wasted, newEvents.Count));
                    await msgbox.ShowWindowDialogAsync(this);
                }
                else
                {
                    var msgbox = MessageBoxManager.GetMessageBoxStandard(Lang.Resources.ui_import,
                        DisplayNumbers.Counts(Lang.Resources.ui_import_warn, willInsertEvents.Count, newEvents.Count - willInsertEvents.Count), MsBox.Avalonia.Enums.ButtonEnum.OkCancel);
                    var msgboxResult = await msgbox.ShowWindowDialogAsync(this);
                    if (msgboxResult == MsBox.Avalonia.Enums.ButtonResult.Ok)
                    {
                        var activeIds = events.Select(e => e.uuid).ToHashSet();
                        SaveEvents([.. events, .. willInsertEvents.Where(e => activeIds.Add(e.uuid))]);
                    }
                }
            }
        }
    }
}
