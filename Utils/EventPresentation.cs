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

        internal static string FormatDateTime(DateTime dateTime, CultureInfo culture, string outOfRangeText, SettingsManager settings)
        {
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

        internal static string GetDestinationText(long destinationJulian, CultureInfo culture, string outOfRangeText, SettingsManager settings)
        {
            return Event.GetDestinationDateTime(destinationJulian) is DateTime destination
                ? FormatDateTime(destination, culture, outOfRangeText, settings)
                : outOfRangeText;
        }

        internal static Color GetBackground(Event ev, long delta, SettingsManager settings)
        {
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
                    background = Interpolate(background, settings.distantColor, ratio);
                }
            }

            return ev.customizeColor ? Overlay(ev.color, background) : background;
        }

        internal static Color GetSurfaceColor(Avalonia.Controls.Window window, IBrush? panelBackground = null)
        {
            Color themeSurface = window.ActualThemeVariant == ThemeVariant.Dark ? Colors.Black : Colors.White;
            Color windowSurface = OverlayBrush(window.Background, themeSurface);
            return OverlayBrush(panelBackground, windowSurface);
        }

        internal static (IBrush Foreground, Color Muted) GetEventTextColors(Color surface, bool darkTheme)
        {
            double luminance = 0.2126 * LinearChannel(surface.R) + 0.7152 * LinearChannel(surface.G) + 0.0722 * LinearChannel(surface.B);
            // Keep the theme's text color across the default gradients and switch on stronger custom colors.
            bool useLightText = luminance < (darkTheme ? 0.26 : 0.175);

            const double mutedContrast = 3.0;
            const double offset = 0.05;
            double gray = useLightText
                ? Math.Max(LinearChannel(211), mutedContrast * (luminance + offset) - offset)
                : Math.Min(LinearChannel(105), (luminance + offset) / mutedContrast - offset);
            double srgb = gray <= 0.0031308 ? 12.92 * gray : 1.055 * Math.Pow(gray, 1 / 2.4) - 0.055;
            byte channel = (byte)Math.Clamp(useLightText ? Math.Ceiling(srgb * 255) : Math.Floor(srgb * 255), 0, 255);
            return (useLightText ? Brushes.White : Brushes.Black, Color.FromRgb(channel, channel, channel));
        }

        private static double LinearChannel(byte channel)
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
            return Overlay(Color.FromArgb(alpha, color.R, color.G, color.B), surface);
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
        internal static string SelectUnit(string label, long amount)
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

        public static Color Interpolate(Color c1, Color c2, double p)
        {
            p = Math.Clamp(p, 0, 1);
            double a1 = c1.A, r1 = c1.R, g1 = c1.G, b1 = c1.B;
            double a2 = c2.A, r2 = c2.R, g2 = c2.G, b2 = c2.B;
            double rgb_sense;
            if (a1 < 0.01)
            {
                rgb_sense = 1;
            }
            else if (a2 < 0.01)
            {
                rgb_sense = 0;
            }
            else
            {
                rgb_sense = Math.Pow(p, a1 / a2);
            }
            double a3 = a1 + (a2 - a1) * p;
            double r3 = r1 + (r2 - r1) * rgb_sense;
            double g3 = g1 + (g2 - g1) * rgb_sense;
            double b3 = b1 + (b2 - b1) * rgb_sense;
            return Color.FromArgb((byte)Math.Round(a3), (byte)Math.Round(r3), (byte)Math.Round(g3), (byte)Math.Round(b3));
        }

        public static Color Overlay(Color foreground, Color background)
        {
            double foregroundAlpha = foreground.A / 255.0;
            double backgroundContribution = background.A / 255.0 * (1 - foregroundAlpha);
            double combinedAlpha = foregroundAlpha + backgroundContribution;
            if (combinedAlpha == 0)
            {
                return Colors.Transparent;
            }

            return Color.FromArgb(
                (byte)Math.Round(combinedAlpha * 255),
                BlendChannel(foreground.R, background.R),
                BlendChannel(foreground.G, background.G),
                BlendChannel(foreground.B, background.B));

            byte BlendChannel(byte front, byte back) =>
                (byte)Math.Round((front * foregroundAlpha + back * backgroundContribution) / combinedAlpha);
        }
    }
}
