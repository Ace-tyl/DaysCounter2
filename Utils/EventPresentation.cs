using Avalonia.Media;
using Avalonia.Styling;
using System;
using System.Globalization;

namespace DaysCounter2.Utils
{
    internal static class EventPresentation
    {
        private const string DefaultDateTimeFormat = "yyyy-MM-dd HH:mm:ss";
        private static readonly UmAlQuraCalendar PublishedUmmAlQuraCalendar = new();
        private static readonly CultureInfo UmmAlQuraCulture = CreateCalendarCulture("ar-SA", PublishedUmmAlQuraCalendar);
        private static readonly CultureInfo PersianCulture = CreateCalendarCulture("fa", new PersianCalendar());
        private static readonly CultureInfo HebrewCulture = CreateCalendarCulture("he", new HebrewCalendar());

        internal static string FormatDateTime(DateTime dateTime, CultureInfo culture, string outOfRangeText)
        {
            SettingsManager settings = App.settings;
            DisplayCalendarTypes displayCalendar = (DisplayCalendarTypes)settings.dateTimeCalendar;
            if (displayCalendar == DisplayCalendarTypes.UmmAlQura
                && (dateTime < PublishedUmmAlQuraCalendar.MinSupportedDateTime
                    || dateTime > PublishedUmmAlQuraCalendar.MaxSupportedDateTime))
            {
                return outOfRangeText;
            }

            CultureInfo usedCulture = displayCalendar switch
            {
                DisplayCalendarTypes.Gregorian => WithGregorianCalendar(culture),
                DisplayCalendarTypes.UmmAlQura => UmmAlQuraCulture,
                DisplayCalendarTypes.Persian => PersianCulture,
                DisplayCalendarTypes.Hebrew => HebrewCulture,
                _ => culture,
            };

            try
            {
                try
                {
                    return dateTime.ToString(settings.dateTimeFormat, usedCulture);
                }
                catch (FormatException)
                {
                    settings.dateTimeFormat = DefaultDateTimeFormat;
                    return dateTime.ToString(DefaultDateTimeFormat, usedCulture);
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                return outOfRangeText;
            }
        }

        internal static string GetDestinationText(long destinationJulian, CultureInfo culture, string outOfRangeText)
        {
            return Event.GetDestinationDateTime(destinationJulian) is DateTime destination
                ? FormatDateTime(destination, culture, outOfRangeText)
                : outOfRangeText;
        }

        internal static Color GetBackground(Event ev, long delta)
        {
            SettingsManager settings = App.settings;
            Color background = delta > 0 ? settings.futureColor : settings.pastColor;
            BackgroundGradientModes mode = (BackgroundGradientModes)settings.backgroundGradientMode;

            if (mode is BackgroundGradientModes.Logarithm or BackgroundGradientModes.Linear)
            {
                double days = Math.Abs(delta / 86400.0);
                double low = settings.backgroundGradientLow;
                double high = settings.backgroundGradientHigh;

                if (low == high)
                {
                    background = days < low ? background : settings.distantColor;
                }
                else
                {
                    double ratio = mode == BackgroundGradientModes.Logarithm
                        ? Math.Log(days / low, high / low)
                        : (days - low) / (high - low);
                    background = ColorSelector.Interpolate(background, settings.distantColor, ratio);
                }
            }

            return ev.customizeColor ? ColorSelector.Overlay(ev.color, background) : background;
        }

        internal static Color GetSurfaceColor(Avalonia.Controls.Window window, IBrush? panelBackground = null)
        {
            Color themeSurface = window.ActualThemeVariant == ThemeVariant.Dark ? Colors.Black : Colors.White;
            Color windowSurface = OverlayBrush(window.Background, themeSurface);
            return OverlayBrush(panelBackground, windowSurface);
        }

        internal static double RelativeLuminance(Color color)
        {
            return 0.2126 * LinearChannel(color.R) + 0.7152 * LinearChannel(color.G) + 0.0722 * LinearChannel(color.B);
        }

        internal static bool UseLightText(double luminance)
        {
            // At this luminance, black and white provide the same contrast.
            return luminance < 0.179;
        }

        internal static double LinearChannel(byte channel)
        {
            double srgb = channel / 255.0;
            return srgb <= 0.04045 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }

        private static Color OverlayBrush(IBrush? brush, Color surface)
        {
            if (brush is not ISolidColorBrush solid)
            {
                return surface;
            }

            Color color = solid.Color;
            byte alpha = (byte)Math.Round(color.A * solid.Opacity);
            return ColorSelector.Overlay(Color.FromArgb(alpha, color.R, color.G, color.B), surface);
        }

        private static CultureInfo CreateCalendarCulture(string name, Calendar calendar)
        {
            CultureInfo culture = CultureInfo.CreateSpecificCulture(name);
            culture.DateTimeFormat.Calendar = calendar;
            return culture;
        }

        private static CultureInfo WithGregorianCalendar(CultureInfo culture)
        {
            if (culture.DateTimeFormat.Calendar is GregorianCalendar
                { CalendarType: GregorianCalendarTypes.Localized })
            {
                return culture;
            }

            CultureInfo copy = (CultureInfo)culture.Clone();
            copy.DateTimeFormat.Calendar = new GregorianCalendar();
            return copy;
        }
    }
}
