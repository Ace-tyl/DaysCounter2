using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
#if !ANDROID
using MsBox.Avalonia;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Models;
#endif
using static DaysCounter2.Utils.WorkspaceText;

namespace DaysCounter2.Utils;

internal static partial class WorkspaceViews
{
    internal static bool TryGoBack(Grid root)
    {
        if (root.Children.LastOrDefault() is not Dialog dialog)
            return false;
        dialog.Dismiss();
        return true;
    }

    // A desktop dialog owns its child windows. Mobile dialogs are stacked over the
    // existing page, so returning to a form preserves selection and unsaved input.
    private sealed class Dialog : Grid
    {
        private readonly Window? window;
        private readonly Grid? overlayHost;
        private readonly TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenSource lifetime = new();
        private readonly TextBlock message = Label("");
        private readonly StackPanel body = new() { Spacing = 10 };
        private ListBox? selectionList;
        private Control? emptyMessage;
        private const double MinimumListHeight = 110;
        private bool blockClose;

        internal bool Mobile => overlayHost != null;
        internal bool RequireAction { get; set; }
        internal Control? Header { get; set; }
        internal Control Host => (Control?)window ?? overlayHost!;
        internal CancellationToken Token => lifetime.Token;
        internal bool IsClosed => lifetime.IsCancellationRequested;

        internal Dialog(Control host, string title, double width, double height, bool canResize = true)
        {
            message.IsVisible = false;
            if (host is Window parent)
            {
                window = new Window
                {
                    Title = title, Width = width, Height = height, CanResize = canResize,
                    MinWidth = Math.Min(width, 440), MinHeight = Math.Min(height, 175),
                    WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
                    FontSize = 18, FontFamily = parent.FontFamily, FlowDirection = parent.FlowDirection,
                    Content = this
                };
                window.Closing += (_, args) =>
                {
                    bool direct = args.CloseReason is WindowCloseReason.WindowClosing or WindowCloseReason.Undefined;
                    args.Cancel |= blockClose || (RequireAction && direct);
                };
                window.KeyDown += (_, e) =>
                {
                    if (e.Key == Key.Escape && !e.Handled)
                    {
                        Dismiss();
                        e.Handled = true;
                    }
                };
            }
            else
            {
                overlayHost = (Grid)host;
                KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
                void SetSurface() => Background = ActualThemeVariant == ThemeVariant.Dark
                    ? new SolidColorBrush(Color.FromRgb(31, 35, 42)) : Brushes.White;
                ActualThemeVariantChanged += (_, _) => SetSurface();
                SetSurface();
                var heading = Label(title, true);
                void UpdateTitleSize() => heading.FontSize = TextElement.GetFontSize(this) * 1.55;
                PropertyChanged += (_, e) =>
                {
                    if (e.Property == TextElement.FontSizeProperty) UpdateTitleSize();
                };
                UpdateTitleSize();
                body.Children.Add(heading);
            }
            body.Children.Add(message);
        }

        internal void Message(string? text)
        {
            message.Text = text;
            message.IsVisible = !string.IsNullOrEmpty(text);
            if (message.IsVisible)
                message.BringIntoView();
        }

        internal void Busy(bool busy, string? text = null)
        {
            blockClose = busy;
            IsEnabled = !busy;
            Message(text);
        }

        internal void Dismiss()
        {
            if (!RequireAction) Close();
        }

        internal void Close()
        {
            if (blockClose || IsClosed) return;
            RequireAction = false;
            if (window != null)
                window.Close();
            else
                closed.TrySetResult();
        }

        internal ListBox SelectionList(string title, Control? empty = null)
        {
            emptyMessage = empty;
            selectionList = new ListBox { Height = MinimumListHeight };
            selectionList.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            selectionList.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
            AutomationProperties.SetName(selectionList, title);
            return selectionList;
        }

        internal async Task ShowAsync(Control host, Control content, params Button[] actions)
        {
            var footer = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
            int columns = Mobile ? Math.Min(2, actions.Length) : actions.Length;
            for (int i = 0; i < columns; i++)
                footer.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            for (int i = 0; i < actions.Length; i++)
            {
                if (i % columns == 0)
                    footer.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                actions[i].MinHeight = Mobile ? 48 : 40;
                SetColumn(actions[i], i % columns);
                SetRow(actions[i], i / columns);
                if (i == actions.Length - 1 && i % columns == 0)
                    SetColumnSpan(actions[i], columns);
                footer.Children.Add(actions[i]);
            }

            if (Mobile && Header != null) body.Children.Add(Header);
            body.Children.Add(content);
            var layout = new Grid
            {
                Margin = Mobile ? new Thickness(16, 12) : new Thickness(10),
                RowDefinitions = new RowDefinitions("*,Auto"),
                RowSpacing = 10
            };
            if (Mobile) layout.MaxWidth = 640;
            var scroll = new ScrollViewer
            {
                Content = body,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            if (!Mobile && Header != null)
            {
                layout.RowDefinitions.Insert(0, new RowDefinition(GridLength.Auto));
                layout.Children.Add(Header);
                SetRow(scroll, 1);
            }
            layout.Children.Add(scroll);
            SetRow(footer, layout.RowDefinitions.Count - 1);
            layout.Children.Add(footer);
            Children.Add(layout);
            // On a short display the buttons must remain reachable even with large fonts.
            layout.LayoutUpdated += (_, _) =>
            {
                if (layout.Bounds.Height <= 0) return;
                bool shortPage = layout.Bounds.Height < footer.DesiredSize.Height + 135;
                if (shortPage && footer.Parent == layout)
                {
                    layout.Children.Remove(footer);
                    body.Children.Add(footer);
                }
                else if (!shortPage && footer.Parent == body)
                {
                    body.Children.Remove(footer);
                    layout.Children.Add(footer);
                }
                // A ScrollViewer measures its children with unbounded height. Give the list
                // the remaining viewport so only its rows scroll, unless the page is tiny.
                if (selectionList != null)
                {
                    double otherContent = body.DesiredSize.Height - selectionList.DesiredSize.Height;
                    double minimum = Math.Max(MinimumListHeight, emptyMessage?.DesiredSize.Height ?? 0);
                    selectionList.Height = Math.Max(minimum, scroll.Bounds.Height - otherContent);
                }
            };

            try
            {
                if (window != null)
                    await window.ShowDialog((Window)host);
                else
                {
                    var previous = overlayHost!.Children.LastOrDefault();
                    bool wasEnabled = previous?.IsEnabled == true;
                    if (wasEnabled) previous!.IsEnabled = false;
                    overlayHost.Children.Add(this);
                    await closed.Task;
                    overlayHost.Children.Remove(this);
                    if (wasEnabled) previous!.IsEnabled = true;
                }
            }
            finally
            {
                lifetime.Cancel();
                lifetime.Dispose();
            }
        }

        internal Button CloseButton() => ActionButton(Get("Close"), Close);
    }

    private static TextBlock Label(string text, bool heading = false) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
        FontWeight = heading ? FontWeight.SemiBold : FontWeight.Normal
    };

    private static Button ActionButton(string text, Action? action = null, bool primary = false)
    {
        var button = new Button
        {
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center
        };
        if (action != null)
            button.Click += (_, _) => action();
        if (primary) button.Classes.Add("accent");
        AutomationProperties.SetName(button, text);
        return button;
    }

    private static Control Field(Dialog dialog, string title, Control input)
    {
        AutomationProperties.SetName(input, title);
        input.MinHeight = dialog.Mobile ? 48 : 40;
        input.HorizontalAlignment = HorizontalAlignment.Stretch;
        var label = Label(title, dialog.Mobile);
        if (dialog.Mobile)
            return new StackPanel { Spacing = 6, Children = { label, input } };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("190,*"), ColumnSpacing = 10 };
        row.Children.Add(label);
        Grid.SetColumn(input, 1);
        row.Children.Add(input);
        return row;
    }

    private static ComboBox Selector()
    {
        var box = new ComboBox
        {
            VerticalContentAlignment = VerticalAlignment.Center, MaxDropDownHeight = 350,
        };
        WrappedSelector.Configure<string>(box, text => Label(text));
        return box;
    }

    internal static Task ShowDateTimeFormatHelpAsync(Control host, LanguageData? language, int calendarIndex)
    {
        // Use the same draft as the preview. Opening help must not apply unsaved settings.
        language ??= LanguageManager.languages[0];
        var culture = CultureInfo.GetCultureInfo(language.id);
        var resources = Lang.Resources.ResourceManager;
        string title = resources.GetString(nameof(Lang.Resources.settings_dateTimeFormat), culture)!;
        string close = resources.GetString("workspace_Close", culture)!;
        var dialog = new Dialog(host, title, 1000, 720) { FlowDirection = language.flowDirection };
        if (dialog.Host is Window window) window.MinHeight = 320;
        var calendar = Selector();
        calendar.ItemsSource = Enum.GetValues<DisplayCalendarTypes>().OrderBy(DisplayCalendars.IndexOf)
            .Select(kind => CalendarDateFormatter.For(culture, kind).Name).ToArray();
        calendar.SelectedIndex = DisplayCalendars.IndexOf(DisplayCalendars.FromIndex(calendarIndex));
        dialog.Header = Field(dialog, resources.GetString(nameof(Lang.Resources.editor_calendar), culture)!, calendar);
        var content = DateTimeFormatHelp.Create(culture, calendar, dialog.Mobile);
        return dialog.ShowAsync(host, content, ActionButton(close, dialog.Close));
    }

    internal static async Task<bool> ConfirmAsync(Control host, string question)
    {
        string title = Lang.Resources.ui_delete_warn_title;
        string yes = Get("Yes"), no = Get("No");
#if !ANDROID
        if (host is Window owner)
        {
            // The standard YesNo box has fixed English labels.
            var box = MessageBoxManager.GetMessageBoxCustom(new MessageBoxCustomParams
            {
                ContentTitle = title, ContentMessage = question,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = owner.FontFamily,
                CanResize = false, Width = 360, SizeToContent = SizeToContent.Height, MaxHeight = 480,
                ButtonDefinitions =
                [
                    new ButtonDefinition { Name = yes },
                    new ButtonDefinition { Name = no, IsCancel = true }
                ]
            });
            return await box.ShowWindowDialogAsync(owner) == yes;
        }
#endif
        var dialog = new Dialog(host, title, 520, 190);
        bool confirmed = false;
        await dialog.ShowAsync(host, Label(question),
            ActionButton(yes, () => { confirmed = true; dialog.Close(); }),
            ActionButton(no, dialog.Close));
        return confirmed;
    }
}
