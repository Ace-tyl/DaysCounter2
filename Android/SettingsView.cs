using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using DaysCounter2.Utils;
using DaysCounter2.Utils.Updates;

namespace DaysCounter2.Mobile;

internal sealed class SettingsView : UserControl
{
    private const decimal GradientMaximum = 10_000_000;
    private readonly Grid root = new();
    private readonly Grid page;
    private MobileColorPicker? activePicker;

    internal SettingsView(SettingsManager settings, WorkspaceManager workspaces, Action saved, Action cancel)
    {
        var defaults = new SettingsManager();
        var updates = Choose(settings.updateMode, UpdateText.Get("Auto"), UpdateText.Get("CheckOnly"), UpdateText.Get("Off"));
        AutomationProperties.SetName(updates, UpdateText.Get("Title"));
        var destination = Choose(settings.destinationShowingMode,
            Lang.Resources.settings_destination_always,
            Lang.Resources.settings_destination_future,
            Lang.Resources.settings_destination_none);
        var calendar = Choose(settings.dateTimeCalendar,
            Lang.Resources.editor_calendar_gregorian,
            Lang.Resources.editor_calendar_alhijri,
            Lang.Resources.editor_calendar_persian,
            Lang.Resources.editor_calendar_hebrew);
        var format = new TextBox
        {
            Text = settings.dateTimeFormat,
            MinHeight = 48,
            VerticalContentAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.LeftToRight,
            TextWrapping = TextWrapping.Wrap,
        };
        AutomationProperties.SetName(calendar, Lang.Resources.editor_calendar);
        AutomationProperties.SetName(format, Lang.Resources.settings_dateTimeFormat);

        var gradientMode = Choose(settings.backgroundGradientMode,
            Lang.Resources.settings_gradient_disabled,
            Lang.Resources.settings_gradient_logarithm,
            Lang.Resources.settings_gradient_linear);
        var gradientLow = GradientInput(settings.backgroundGradientLow, defaults.backgroundGradientLow);
        var gradientHigh = GradientInput(settings.backgroundGradientHigh, defaults.backgroundGradientHigh);
        var gradientRangeForm = Stack(6, new TextBlock
        {
            Text = Lang.Resources.settings_gradient_range,
            TextWrapping = TextWrapping.Wrap,
        }, gradientLow, gradientHigh);
        AutomationProperties.SetName(gradientMode, Lang.Resources.settings_gradient);
        AutomationProperties.SetName(gradientLow, $"{Lang.Resources.settings_gradient_range} ↓");
        AutomationProperties.SetName(gradientHigh, $"{Lang.Resources.settings_gradient_range} ↑");
        var gradientRange = new GradientRange(gradientLow, gradientHigh);

        Color futureColor = settings.futureColor;
        Color pastColor = settings.pastColor;
        Color distantColor = settings.distantColor;
        var future = ColorButton(Lang.Resources.settings_color_future, () => futureColor,
            color => futureColor = color, out var futureSwatch);
        var past = ColorButton(Lang.Resources.settings_color_past, () => pastColor,
            color => pastColor = color, out var pastSwatch);
        var distant = ColorButton(Lang.Resources.settings_color_distant, () => distantColor,
            color => distantColor = color, out var distantSwatch);

        void UpdateGradient()
        {
            bool enabled = gradientMode.SelectedIndex != (int)BackgroundGradientModes.Disabled;
            gradientRangeForm.IsVisible = enabled;
            distant.IsVisible = enabled;
            decimal minimum = gradientMode.SelectedIndex == (int)BackgroundGradientModes.Logarithm ? 0.1m : 0;
            gradientLow.Minimum = minimum;
            gradientHigh.Minimum = minimum;
            if (gradientLow.Value < minimum)
            {
                gradientLow.Value = minimum;
            }
            if (gradientHigh.Value < minimum)
            {
                gradientHigh.Value = minimum;
            }
            if (gradientLow.Value > gradientHigh.Value)
            {
                gradientHigh.Value = gradientLow.Value;
            }
        }

        gradientMode.SelectionChanged += (_, _) => UpdateGradient();
        UpdateGradient();

        int languageIndex = LanguageManager.languages.FindIndex(item => item.id == settings.languageId);
        var language = Choose(languageIndex, LanguageManager.languages,
            item => new TextBlock { Text = item.name, FlowDirection = item.flowDirection });
        AutomationProperties.SetName(language, Lang.Resources.settings_language);

        var fonts = FontManager.Current.SystemFonts.Select(item => item.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        int fontIndex = fonts.FindIndex(name => string.Equals(name, settings.windowFont, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(settings.windowFont) && fontIndex < 0)
        {
            fontIndex = fonts.Count;
            fonts.Add(settings.windowFont);
        }
        var font = Choose(fontIndex + 1, [Lang.Resources.settings_font_default, .. fonts]);
        AutomationProperties.SetName(font, Lang.Resources.settings_font);

        var choices = workspaces.Choices.ToList();
        var selector = Choose(choices.IndexOf(workspaces.Current), choices,
            item => new TextBlock { Text = item?.Name ?? "" });
        AutomationProperties.SetName(selector, WorkspaceText.Get("CurrentWorkspace"));
        var sync = FooterButton(WorkspaceText.Get("OnlineSync"));
        var edit = FooterButton(WorkspaceText.Get("EditWorkspaces"));
        var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 8 };
        buttons.Children.Add(sync);
        Grid.SetColumn(edit, 1);
        buttons.Children.Add(edit);
        var error = new TextBlock { Text = MobileText.FileError, TextWrapping = TextWrapping.Wrap, IsVisible = false };
        Workspace Selected() => selector.SelectedItem as Workspace ?? workspaces.Current;
        selector.SelectionChanged += (_, _) => error.IsVisible = false;
        edit.Click += async (_, _) =>
        {
            var previous = Selected();
            await WorkspaceViews.EditWorkspacesAsync(root, workspaces);
            choices = workspaces.Choices.ToList();
            selector.ItemsSource = choices;
            selector.SelectedItem = choices.Contains(previous) ? previous : workspaces.Current;
        };
        sync.Click += async (_, _) =>
        {
            try
            {
                Selected().Load();
                await WorkspaceViews.OnlineSyncAsync(root, Selected());
            }
            catch (Exception e) when (EventFile.IsFileError(e)) { error.IsVisible = true; }
        };

        var form = Stack(24,
            Setting(Lang.Resources.settings_language, language,
                () => language.SelectedIndex = 0),
            Setting(Lang.Resources.settings_font, font,
                () => font.SelectedIndex = 0),
            Setting(WorkspaceText.Get("CurrentWorkspace"), Stack(8, selector, buttons, error),
                () => selector.SelectedItem = workspaces.Default),
            Setting(Lang.Resources.settings_color, Stack(8, future, past, distant),
                () =>
                {
                    futureColor = defaults.futureColor;
                    pastColor = defaults.pastColor;
                    distantColor = defaults.distantColor;
                    futureSwatch.Background = new SolidColorBrush(futureColor);
                    pastSwatch.Background = new SolidColorBrush(pastColor);
                    distantSwatch.Background = new SolidColorBrush(distantColor);
                }),
            Setting(Lang.Resources.settings_gradient, Stack(8, gradientMode, gradientRangeForm),
                () =>
                {
                    gradientMode.SelectedIndex = defaults.backgroundGradientMode;
                    gradientHigh.Value = (decimal)defaults.backgroundGradientHigh;
                    gradientLow.Value = (decimal)defaults.backgroundGradientLow;
                }),
            Setting(Lang.Resources.settings_destination, destination,
                () => destination.SelectedIndex = defaults.destinationShowingMode),
            Setting(Lang.Resources.settings_dateTimeFormat, Stack(8, calendar, format),
                () =>
                {
                    format.Text = defaults.dateTimeFormat;
                    calendar.SelectedIndex = defaults.dateTimeCalendar;
                },
                Lang.Resources.settings_dateTimeFormat_helpUrl),
            Setting(UpdateText.Get("Title"), updates, () => updates.SelectedIndex = defaults.updateMode));
        form.Margin = new Thickness(16, 6, 16, 20);

        var heading = MobileApp.WithFontSize(new TextBlock
        {
            Text = Lang.Resources.ui_settings,
            Margin = new Thickness(16, 12, 16, 8),
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        }, 25);
        var cancelButton = FooterButton(MobileText.Cancel);
        var save = FooterButton(Lang.Resources.settings_save);
        save.Classes.Add("accent");
        cancelButton.Click += (_, _) => cancel();
        save.Click += (_, _) =>
        {
            if (!IsDateFormatValid(format.Text))
            {
                return;
            }

            settings.destinationShowingMode = (byte)destination.SelectedIndex;
            settings.dateTimeCalendar = (byte)calendar.SelectedIndex;
            settings.dateTimeFormat = format.Text!;
            settings.futureColor = futureColor;
            settings.pastColor = pastColor;
            settings.distantColor = distantColor;
            gradientRange.Commit();
            settings.backgroundGradientMode = (byte)gradientMode.SelectedIndex;
            settings.backgroundGradientLow = (double)(gradientLow.Value ?? (decimal)defaults.backgroundGradientLow);
            settings.backgroundGradientHigh = Math.Max(settings.backgroundGradientLow,
                (double)(gradientHigh.Value ?? (decimal)defaults.backgroundGradientHigh));
            settings.languageId = LanguageManager.languages[language.SelectedIndex].id;
            settings.windowFont = font.SelectedIndex > 0 ? fonts[font.SelectedIndex - 1] : defaults.windowFont;
            settings.updateMode = (byte)updates.SelectedIndex;
            try { workspaces.Select(Selected()); }
            catch (Exception e) when (EventFile.IsFileError(e))
            {
                error.IsVisible = true;
                error.BringIntoView();
                return;
            }
            saved();
        };
        void UpdateFormat()
        {
            save.IsEnabled = IsDateFormatValid(format.Text);
            if (save.IsEnabled)
            {
                format.ClearValue(TemplatedControl.BorderBrushProperty);
            }
            else
            {
                format.BorderBrush = Brushes.IndianRed;
            }
        }
        format.TextChanged += (_, _) => UpdateFormat();
        UpdateFormat();

        var actions = new Grid
        {
            Margin = new Thickness(16, 6, 16, 12),
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 8,
        };
        actions.Children.Add(cancelButton);
        Grid.SetColumn(save, 1);
        actions.Children.Add(save);

        page = MobileApp.FormLayout(form, heading, actions);
        root.Children.Add(page);
        Content = root;
    }

    internal bool DismissOverlay()
    {
        if (WorkspaceViews.TryGoBack(root)) return true;
        if (activePicker == null)
        {
            return false;
        }
        root.Children.Remove(activePicker);
        activePicker = null;
        page.IsEnabled = true;
        return true;
    }

    private Button ColorButton(string label, Func<Color> readColor, Action<Color> updateColor, out Border preview)
    {
        var sample = MobileColorPicker.CreateSwatch(24, out var swatch);
        swatch.Background = new SolidColorBrush(readColor());
        preview = swatch;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,56"), ColumnSpacing = 10 };
        grid.Children.Add(new TextBlock
        {
            Text = label,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        });
        Grid.SetColumn(sample, 1);
        sample.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(sample);
        var button = new Button
        {
            Content = grid,
            MinHeight = 48,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) =>
        {
            activePicker = new MobileColorPicker(readColor(), color =>
            {
                updateColor(color);
                swatch.Background = new SolidColorBrush(color);
                DismissOverlay();
            }, () => DismissOverlay());
            page.IsEnabled = false;
            root.Children.Add(activePicker);
        };
        return button;
    }

    private static Control Setting(string title, Control input, Action reset, string? helpUrl = null)
    {
        var heading = MobileApp.WithFontSize(new TextBlock
        {
            Text = title,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        }, 17);
        Control label = heading;
        if (Uri.TryCreate(helpUrl, UriKind.Absolute, out var uri))
        {
            label = new HyperlinkButton
            {
                Content = heading,
                NavigateUri = uri,
                MinHeight = 44,
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            AutomationProperties.SetName(label, title);
        }
        var defaultButton = new Button
        {
            Content = MobileApp.ButtonText(Lang.Resources.settings_default),
            MinHeight = 44,
            HorizontalAlignment = HorizontalAlignment.Right,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        defaultButton.Click += (_, _) => reset();
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("3*,2*"), ColumnSpacing = 8 };
        header.Children.Add(label);
        Grid.SetColumn(defaultButton, 1);
        header.Children.Add(defaultButton);
        return Stack(6, header, input);
    }

    private static ComboBox Choose(int index, params string[] items) =>
        Choose(index, items, item => new TextBlock { Text = item });

    private static ComboBox Choose<T>(int index, IReadOnlyList<T> items, Func<T, TextBlock> show)
    {
        var template = new FuncDataTemplate<T>((item, _) =>
        {
            // Avalonia clears the item while recycling an off-screen ComboBox row.
            if (item is null) return null;
            var label = show(item);
            label.TextWrapping = TextWrapping.Wrap;
            return label;
        });
        var box = new ComboBox
        {
            ItemsSource = items,
            ItemTemplate = template,
            SelectionBoxItemTemplate = template,
            SelectedIndex = Math.Clamp(index, 0, items.Count - 1),
            MinHeight = 48,
            MaxDropDownHeight = 360,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        // Match the popup to the field width so its labels wrap on narrow screens.
        box.TemplateApplied += (_, args) =>
        {
            if (args.NameScope.Find<Popup>("PART_Popup") is { } popup)
            {
                popup.Bind(Layoutable.MaxWidthProperty, new Binding("Bounds.Width") { Source = box });
            }
        };
        return box;
    }

    private static NumericUpDown GradientInput(double value, double defaultValue) => new()
    {
        Minimum = 0,
        Maximum = GradientMaximum,
        Increment = 0.1m,
        TextConverter = DisplayNumbers.InputConverter(Lang.Resources.Culture, "0.0"),
        Value = (decimal)Math.Clamp(double.IsFinite(value) ? value : defaultValue, 0, (double)GradientMaximum),
        FormatString = "0.0",
        ClipValueToMinMax = true,
        MinHeight = 48,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Center,
    };

    private static Button FooterButton(string caption) => new()
    {
        Content = MobileApp.ButtonText(caption),
        MinHeight = 48,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Stretch,
    };

    private static StackPanel Stack(double spacing, params Control[] children)
    {
        var stack = new StackPanel { Spacing = spacing };
        foreach (var child in children)
        {
            stack.Children.Add(child);
        }
        return stack;
    }

    private static bool IsDateFormatValid(string? format)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return false;
        }
        try
        {
            _ = DateTime.Now.ToString(format, CultureInfo.CurrentCulture);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
