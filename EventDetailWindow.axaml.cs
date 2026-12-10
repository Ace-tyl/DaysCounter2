using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using DaysCounter2.Utils;
using System;
using System.Globalization;

namespace DaysCounter2
{
    public partial class EventDetailWindow : Window
    {
        private const int DirectionBeforeRow = 2;
        private const int DirectionAfterRow = 5;
        private const double DirectionRowHeight = 29;

        private readonly Event currentEvent;
        private readonly Func<Color>? getListSurface;
        private readonly SolidColorBrush listSurfaceBrush = new();
        private readonly CultureInfo culture;
        private readonly SolidColorBrush eventBrush = new();
        private readonly SolidColorBrush targetTimeBrush = new(Colors.Gray);
        private readonly double initialWidth;
        private readonly double initialHeight;
        private readonly double initialContentScale;
        private readonly DispatcherTimer refreshTimer = new() { Interval = TimeSpan.FromSeconds(1) };

        public EventDetailWindow(Event currentEvent, Func<Color>? getListSurface = null)
        {
            this.currentEvent = currentEvent;
            this.getListSurface = getListSurface;
            culture = CultureInfo.CreateSpecificCulture(App.settings.languageId);

            InitializeComponent();
            initialWidth = Width;
            initialHeight = Height;
            // The reference window is width-limited, with 10 units of margin on each side.
            initialContentScale = (initialWidth - 20) / DetailContent.Width;
            if (getListSurface is not null)
            {
                Background = listSurfaceBrush;
            }
            EventBackground.Background = eventBrush;
            TargetTimeText.Foreground = targetTimeBrush;
            Title = currentEvent.name;
            EventNameText.Text = currentEvent.name;
            ToolTip.SetTip(EventNameText, currentEvent.name);

            refreshTimer.Tick += (_, _) => RefreshDuration();
            Opened += (_, _) =>
            {
                RefreshDuration();
                refreshTimer.Start();
            };
            Closed += (_, _) => refreshTimer.Stop();
            SizeChanged += (_, args) => ResizeText(args.NewSize.Width, args.NewSize.Height);
        }

        private void RefreshDuration()
        {
            MyDateTime now = new(DateTime.Now, TimeZoneInfo.Local);
            long nowJulian = now.GetJulianSecond();
            long destinationJulian = currentEvent.GetDestinationJulian(now, nowJulian);
            long delta = destinationJulian - nowJulian;

            TargetTimeText.Text = EventPresentation.GetDestinationText(destinationJulian, culture,
                Lang.Resources.ui_event_detail_time_out_of_range);
            UpdateColors(EventPresentation.GetBackground(currentEvent, delta));
            UpdateDirection(delta < 0);

            long seconds = Math.Abs(delta);
            long days = seconds / 86400;
            long hours = seconds / 3600 % 24;
            long minutes = seconds / 60 % 60;
            seconds %= 60;

            ShowAmount(DayNumber, DayUnit, days, Lang.Resources.ui_event_detail_day);
            ShowAmount(HourNumber, HourUnit, hours, Lang.Resources.ui_event_detail_hour);
            ShowAmount(MinuteNumber, MinuteUnit, minutes, Lang.Resources.ui_event_detail_minute);
            ShowAmount(SecondNumber, SecondUnit, seconds, Lang.Resources.ui_event_detail_second);

            string duration = delta < 0 ? Lang.Resources.ui_timerAgo : Lang.Resources.ui_timerLater;
            ToolTip.SetTip(DaysText, string.Format(culture, duration, days, hours, minutes, seconds));
        }

        private void ResizeText(double width, double height)
        {
            double windowScale = Math.Min(width / initialWidth, height / initialHeight);
            if (windowScale <= 1)
            {
                ContentScale.MaxWidth = double.PositiveInfinity;
                ContentScale.MaxHeight = double.PositiveInfinity;
                CloseLabelScale.MaxWidth = CloseLabel.Width;
                return;
            }

            double relativeFontScale = 1 + (windowScale - 1) * 0.8;
            double contentScale = initialContentScale * relativeFontScale;
            ContentScale.MaxWidth = DetailContent.Width * contentScale;
            ContentScale.MaxHeight = DetailContent.Height * contentScale;
            CloseLabelScale.MaxWidth = CloseLabel.Width * relativeFontScale;
        }

        private void UpdateColors(Color eventColor)
        {
            eventBrush.Color = eventColor;
            Color listSurface = getListSurface?.Invoke() ?? EventPresentation.GetSurfaceColor(this);
            listSurfaceBrush.Color = listSurface;
            Color surface = ColorSelector.Overlay(eventColor, listSurface);
            double luminance = EventPresentation.RelativeLuminance(surface);
            bool useLightText = EventPresentation.UseLightText(luminance);
            targetTimeBrush.Color = ReadableGray(luminance, useLightText);

            IBrush foreground = useLightText ? Brushes.White : Brushes.Black;
            TextElement.SetForeground(DetailContent, foreground);
            CloseLabel.Foreground = foreground;
        }

        private static Color ReadableGray(double surfaceLuminance, bool useLightText)
        {
            const double contrast = 4.5;
            const double offset = 0.05;
            double gray = useLightText
                ? Math.Max(EventPresentation.LinearChannel(211), contrast * (surfaceLuminance + offset) - offset)
                : Math.Min(EventPresentation.LinearChannel(105), (surfaceLuminance + offset) / contrast - offset);

            double srgb = gray <= 0.0031308 ? gray * 12.92 : 1.055 * Math.Pow(gray, 1 / 2.4) - 0.055;
            byte channel = (byte)Math.Clamp(useLightText ? Math.Ceiling(srgb * 255) : Math.Floor(srgb * 255), 0, 255);
            return Color.FromRgb(channel, channel, channel);
        }

        private void UpdateDirection(bool isPast)
        {
            DirectionText.Text = isPast ? Lang.Resources.ui_event_detail_past : Lang.Resources.ui_event_detail_future;
            string position = isPast ? Lang.Resources.ui_event_detail_past_position : Lang.Resources.ui_event_detail_future_position;
            int row = position == "after" ? DirectionAfterRow : DirectionBeforeRow;
            if (Grid.GetRow(DirectionLine) != row)
            {
                DetailContent.RowDefinitions[DirectionBeforeRow].Height = new GridLength(row == DirectionBeforeRow ? DirectionRowHeight : 0);
                DetailContent.RowDefinitions[DirectionAfterRow].Height = new GridLength(row == DirectionAfterRow ? DirectionRowHeight : 0);
                Grid.SetRow(DirectionLine, row);
            }
        }

        private void ShowAmount(Run number, Run unit, long amount, string label)
        {
            number.Text = amount.ToString(culture);
            unit.Text = "\u202f" + SelectUnit(label, amount);
        }

        private static string SelectUnit(string label, long amount)
        {
            int firstSeparator = label.IndexOf('|');
            if (firstSeparator < 0)
            {
                return label;
            }

            int secondSeparator = label.IndexOf('|', firstSeparator + 1);
            if (secondSeparator < 0)
            {
                return amount == 1 ? label[..firstSeparator] : label[(firstSeparator + 1)..];
            }

            // Russian uses one, few, and many for integer counts. Teens use many.
            string many = label[(secondSeparator + 1)..];
            if (amount % 100 is >= 11 and <= 14)
            {
                return many;
            }

            return (amount % 10) switch
            {
                1 => label[..firstSeparator],
                >= 2 and <= 4 => label[(firstSeparator + 1)..secondSeparator],
                _ => many,
            };
        }

        private void CloseWindowButton_Click(object? sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
