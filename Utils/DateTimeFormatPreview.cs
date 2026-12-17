using System;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;

namespace DaysCounter2.Utils;

internal static class DateTimeFormatPreview
{
    // Preview the draft directly. The normal display path recovers from invalid
    // saved formats by resetting the setting, which is inappropriate during editing.
    internal static string? Format(DateTime now, CultureInfo culture, DisplayCalendarTypes calendar, string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern)) return null;
        var formatter = CalendarDateFormatter.For(culture, calendar);
        try
        {
            if (formatter.InRange(now)) return formatter.Format(now, pattern);
            // Validate the pattern even if the device clock lies outside the calendar.
            _ = formatter.Format(new DateTime(2000, 1, 1), pattern);
            return Lang.Resources.ResourceManager.GetString(nameof(Lang.Resources.ui_outOfRange), culture);
        }
        catch (FormatException) { return null; }
    }

    internal static void Attach(TextBox input, ComboBox calendar, ComboBox language, TextBlock preview, Button save)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        void Refresh()
        {
            var selected = language.SelectedItem as LanguageData ?? LanguageManager.languages[0];
            var text = Format(DateTime.Now, CultureInfo.GetCultureInfo(selected.id),
                (DisplayCalendarTypes)calendar.SelectedIndex, input.Text);
            preview.Text = text ?? HomeText.Get("invalidFormat");
            save.IsEnabled = text != null;
            if (text == null)
            {
                preview.ClearValue(TextBlock.FlowDirectionProperty);
                input.BorderBrush = Brushes.IndianRed;
                preview.Foreground = Brushes.IndianRed;
            }
            else
            {
                preview.FlowDirection = selected.flowDirection;
                input.ClearValue(TemplatedControl.BorderBrushProperty);
                preview.ClearValue(TextBlock.ForegroundProperty);
            }
        }

        input.TextChanging += (_, _) => Refresh();
        calendar.SelectionChanged += (_, _) => Refresh();
        language.SelectionChanged += (_, _) => Refresh();
        timer.Tick += (_, _) =>
        {
            if (save.IsEnabled && preview.IsEffectivelyVisible) Refresh();
        };
        preview.AttachedToVisualTree += (_, _) => { Refresh(); timer.Start(); };
        preview.DetachedFromVisualTree += (_, _) => timer.Stop();
        Refresh();
    }
}
