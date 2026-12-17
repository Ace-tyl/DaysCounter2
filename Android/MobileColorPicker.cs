using System;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using DaysCounter2.Utils;

namespace DaysCounter2.Mobile;

internal sealed class MobileColorPicker : UserControl
{
    internal MobileColorPicker(Color initial, Action<Color> apply, Action cancel)
    {
        var content = new StackPanel { Spacing = 12, Margin = new Thickness(16) };
        var swatch = CreateSwatch(56, out var preview);
        var hex = MobileApp.WithFontSize(new TextBlock
        {
            FlowDirection = FlowDirection.LeftToRight,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        }, 14);
        var red = CreateChannel("R", initial.R, out var redRow);
        var green = CreateChannel("G", initial.G, out var greenRow);
        var blue = CreateChannel("B", initial.B, out var blueRow);
        var opacity = CreateChannel("A", initial.A, out var opacityRow);

        Color SelectedColor() => Color.FromArgb(
            (byte)Math.Round(opacity.Value),
            (byte)Math.Round(red.Value),
            (byte)Math.Round(green.Value),
            (byte)Math.Round(blue.Value));

        void UpdatePreview()
        {
            Color color = SelectedColor();
            preview.Background = new SolidColorBrush(color);
            hex.Text = $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";
        }

        foreach (var slider in new[] { red, green, blue, opacity })
        {
            slider.ValueChanged += (_, _) => UpdatePreview();
        }

        var title = MobileApp.WithFontSize(new TextBlock
        {
            Text = Lang.Resources.color_title,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        }, 22);
        var reset = new Button
        {
            Content = MobileApp.ButtonText(Lang.Resources.settings_default),
            MinHeight = 44,
            HorizontalAlignment = HorizontalAlignment.Right,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        reset.Click += (_, _) =>
        {
            red.Value = initial.R;
            green.Value = initial.G;
            blue.Value = initial.B;
            opacity.Value = initial.A;
        };
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("3*,2*"), ColumnSpacing = 8 };
        header.Children.Add(title);
        Grid.SetColumn(reset, 1);
        header.Children.Add(reset);

        var cancelButton = new Button { Content = MobileApp.ButtonText(MobileText.Cancel) };
        var selectButton = new Button { Content = MobileApp.ButtonText(Lang.Resources.color_select) };
        selectButton.Classes.Add("accent");
        cancelButton.Click += (_, _) => cancel();
        selectButton.Click += (_, _) => apply(SelectedColor());
        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 8 };
        foreach (var button in new[] { cancelButton, selectButton })
        {
            button.MinHeight = 48;
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.VerticalAlignment = VerticalAlignment.Stretch;
            actions.Children.Add(button);
        }
        Grid.SetColumn(selectButton, 1);

        content.Children.Add(header);
        content.Children.Add(swatch);
        content.Children.Add(hex);
        content.Children.Add(redRow);
        content.Children.Add(greenRow);
        content.Children.Add(blueRow);
        content.Children.Add(opacityRow);
        content.Children.Add(actions);

        var card = new Border
        {
            Child = new ScrollViewer
            {
                Content = content,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            },
            Margin = new Thickness(16),
            CornerRadius = new CornerRadius(16),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 460,
        };
        var overlay = new Grid
        {
            Background = new SolidColorBrush(Color.FromArgb(124, 0, 0, 0)),
        };
        overlay.Children.Add(card);
        overlay.PointerPressed += (_, args) =>
        {
            if (ReferenceEquals(args.Source, overlay))
            {
                args.Handled = true;
                cancel();
            }
        };
        Content = overlay;

        void UpdateTheme()
        {
            bool dark = ActualThemeVariant == ThemeVariant.Dark;
            card.Background = new SolidColorBrush(dark ? Color.FromRgb(33, 33, 33) : Colors.White);
            card.BorderBrush = new SolidColorBrush(dark ? Color.FromRgb(76, 76, 76) : Color.FromRgb(222, 222, 222));
        }

        ActualThemeVariantChanged += (_, _) => UpdateTheme();
        UpdateTheme();
        UpdatePreview();
    }

    internal static Control CreateSwatch(double height, out Border sample)
    {
        var contrast = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            Height = height,
            ClipToBounds = true,
        };
        var light = new Border { Background = Brushes.White };
        var dark = new Border { Background = new SolidColorBrush(Color.FromRgb(40, 40, 40)) };
        Grid.SetColumn(dark, 1);
        contrast.Children.Add(light);
        contrast.Children.Add(dark);
        sample = new Border();
        Grid.SetColumnSpan(sample, 2);
        contrast.Children.Add(sample);
        return new Border
        {
            Child = contrast,
            BorderBrush = new SolidColorBrush(Color.FromRgb(130, 130, 130)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
        };
    }

    private static Slider CreateChannel(string name, byte initial, out Grid row)
    {
        static string ChannelText(double channel) =>
            DisplayNumbers.Format(((int)Math.Round(channel)).ToString(CultureInfo.CurrentCulture));

        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 255,
            Value = initial,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            SmallChange = 1,
            LargeChange = 16,
            MinHeight = 44,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(slider, name);
        var label = new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center };
        var value = new TextBlock
        {
            Text = ChannelText(initial),
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // Reserve room for all three digits so the slider stays in place while dragging.
        value.MinWidth = value.FontSize * 2.3;
        value.PropertyChanged += (_, args) =>
        {
            if (args.Property == TextBlock.FontSizeProperty)
            {
                value.MinWidth = value.FontSize * 2.3;
            }
        };
        slider.ValueChanged += (_, args) => value.Text = ChannelText(args.NewValue);
        row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = 8,
            FlowDirection = FlowDirection.LeftToRight,
        };
        row.Children.Add(label);
        Grid.SetColumn(slider, 1);
        row.Children.Add(slider);
        Grid.SetColumn(value, 2);
        row.Children.Add(value);
        return slider;
    }
}
