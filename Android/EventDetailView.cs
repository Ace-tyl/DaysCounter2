using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using DaysCounter2.Utils;
using TextResources = DaysCounter2.Lang.Resources;

namespace DaysCounter2.Mobile;

internal sealed class EventDetailView : UserControl
{
    private readonly Event ev;
    private readonly SettingsManager settings;
    private readonly Border surface = new();
    private readonly StackPanel timer = new() { Spacing = 10 };
    private readonly TextBlock title;
    private readonly TextBlock target = Text(15);
    private readonly TextBlock direction = Text(21);
    private readonly TextBlock days = Text(58);
    private readonly TextBlock subday = Text(25);

    internal EventDetailView(Event ev, SettingsManager settings, Action back, Action edit)
    {
        this.ev = ev;
        this.settings = settings;
        title = Text(26);
        title.Text = ev.name;
        title.FontWeight = FontWeight.SemiBold;

        var body = new StackPanel
        {
            Margin = new Thickness(20, 28, 20, 22), Spacing = 16,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { title, target, timer },
        };
        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 8, Margin = new Thickness(16, 8, 16, 12) };
        actions.Children.Add(MainView.ActionButton(TextResources.ui_event_detail_close, back));
        Button editButton = MainView.ActionButton(TextResources.ui_edit, edit);
        Grid.SetColumn(editButton, 1);
        actions.Children.Add(editButton);
        var layout = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        layout.Children.Add(new ScrollViewer
        {
            Content = body,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        });
        Grid.SetRow(actions, 1);
        layout.Children.Add(actions);
        surface.Child = layout;
        Content = surface;
    }

    internal void Refresh(DateTimeOffset clock, bool dark)
    {
        CultureInfo culture = TextResources.Culture ?? CultureInfo.InvariantCulture;
        MyDateTime now = new(clock.Year, clock.Month, clock.Day, clock.Hour, clock.Minute, clock.Second, (int)clock.Offset.TotalMinutes);
        long current = now.GetJulianSecond();
        long destination = ev.GetDestinationJulian(now, current);
        long delta = destination - current;
        long distance = Math.Abs(delta);
        bool past = delta < 0;

        target.Text = EventPresentation.GetDestinationText(destination, culture,
            TextResources.ui_event_detail_time_out_of_range, settings);
        direction.Text = past ? TextResources.ui_event_detail_past : TextResources.ui_event_detail_future;
        bool after = (past ? TextResources.ui_event_detail_past_position : TextResources.ui_event_detail_future_position) == "after";
        if (timer.Children.Count == 0 || (timer.Children[0] == direction) == after)
        {
            timer.Children.Clear();
            if (!after) timer.Children.Add(direction);
            timer.Children.Add(days);
            timer.Children.Add(subday);
            if (after) timer.Children.Add(direction);
        }

        days.Inlines!.Clear();
        AppendAmount(days, distance / 86400, TextResources.ui_event_detail_day, 24, culture);
        subday.Inlines!.Clear();
        AppendAmount(subday, distance / 3600 % 24, TextResources.ui_event_detail_hour, 15, culture);
        AppendAmount(subday, distance / 60 % 60, TextResources.ui_event_detail_minute, 15, culture);
        AppendAmount(subday, distance % 60, TextResources.ui_event_detail_second, 15, culture);

        Color themeColor = dark ? Color.FromRgb(31, 35, 42) : Color.FromRgb(244, 246, 249);
        Color background = EventPresentation.Overlay(EventPresentation.GetBackground(ev, delta, settings), themeColor);
        surface.Background = new SolidColorBrush(background);
        bool light = EventPresentation.UseLightText(EventPresentation.RelativeLuminance(background));
        IBrush foreground = light ? Brushes.White : Brushes.Black;
        title.Foreground = direction.Foreground = days.Foreground = subday.Foreground = foreground;
        target.Foreground = foreground;
        target.Opacity = 0.75;
    }

    private static TextBlock Text(double size) => MobileApp.WithFontSize(new TextBlock
    {
        TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
    }, size);

    private static void AppendAmount(TextBlock text, long amount, string unit, double unitSize, CultureInfo culture)
    {
        if (text.Inlines!.Count > 0)
            text.Inlines.Add(new Run("  "));
        text.Inlines.Add(new Run(amount.ToString(culture)) { FontWeight = FontWeight.SemiBold });
        text.Inlines.Add(new Run("\u202f" + EventPresentation.SelectUnit(unit, amount)) { FontSize = MobileApp.ScaledFontSize(unitSize) });
    }
}
