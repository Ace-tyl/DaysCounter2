using System;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using DaysCounter2.Utils;

namespace DaysCounter2.Mobile;

public sealed class MobileApp : Application
{
    private static readonly FontPreferences Typography = new();
    private MainView? mainView;

    internal static double FontScale => Typography.Scale;

    internal static void SetFontScale(double scale, Func<double, double> convertSize) =>
        Typography.Update(scale, convertSize);

    internal static double ScaledFontSize(double size) => Typography.ConvertSize(size);

    internal static T WithFontSize<T>(T control, double size) where T : Control
    {
        control.Bind(TextElement.FontSizeProperty, new Binding(nameof(FontPreferences.Scale))
        {
            Source = Typography,
            Converter = new FuncValueConverter<double, double>(_ => ScaledFontSize(size)),
        });
        return control;
    }

    internal static TextBlock ButtonText(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
    };

    internal static Grid FormLayout(StackPanel form, TextBlock title, Control actions)
    {
        var scroll = new ScrollViewer
        {
            Content = form,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), MaxWidth = 640 };
        Thickness headerMargin = title.Margin;
        Thickness actionMargin = actions.Margin;
        layout.Children.Add(title);
        Grid.SetRow(scroll, 1);
        layout.Children.Add(scroll);
        Grid.SetRow(actions, 2);
        layout.Children.Add(actions);

        bool allScrollable = false;
        layout.LayoutUpdated += (_, _) =>
        {
            double height = layout.Bounds.Height;
            bool needsScroll = height < Math.Max(340, 265 * FontScale);
            if (height <= 0 || needsScroll == allScrollable)
            {
                return;
            }

            // Keep the form reachable when a short viewport leaves little room between its bars.
            allScrollable = needsScroll;
            if (allScrollable)
            {
                layout.Children.Remove(title);
                layout.Children.Remove(actions);
                title.Margin = new Thickness(0, 4, 0, 0);
                actions.Margin = new Thickness(0);
                form.Children.Insert(0, title);
                form.Children.Add(actions);
            }
            else
            {
                form.Children.Remove(title);
                form.Children.Remove(actions);
                title.Margin = headerMargin;
                actions.Margin = actionMargin;
                layout.Children.Add(title);
                layout.Children.Add(actions);
            }
        };
        return layout;
    }

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new Style(selector => selector.OfType<Button>())
        {
            Setters =
            {
                new Setter(ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Center),
                new Setter(Button.PaddingProperty, new Thickness(8, 6, 8, 6)),
            },
        });
        Styles.Add(new Style(selector => selector.OfType<TextBox>())
        {
            Setters =
            {
                new Setter(TextBox.VerticalContentAlignmentProperty, VerticalAlignment.Center),
                new Setter(TextBox.PaddingProperty, new Thickness(10, 6, 6, 6)),
            },
        });
        Styles.Add(new Style(selector => selector.OfType<NumericUpDown>())
        {
            Setters =
            {
                new Setter(NumericUpDown.VerticalContentAlignmentProperty, VerticalAlignment.Center),
                new Setter(NumericUpDown.PaddingProperty, new Thickness(10, 6, 6, 6)),
            },
        });
        Styles.Add(new Style(selector => selector.OfType<ComboBox>())
        {
            Setters = { new Setter(ComboBox.PaddingProperty, new Thickness(12, 6, 0, 6)) },
        });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is ISingleViewApplicationLifetime lifetime)
        {
            var files = new MobileFiles();
            SettingsManager settings = files.ReadSettings() ?? new SettingsManager
            {
                languageId = LanguageManager.languages.Find(language => language.id == CultureInfo.CurrentUICulture.Name)?.id ?? ""
            };
            ResourcesForLanguage(settings);
            mainView = new MainView(files, settings);
            lifetime.MainView = mainView;
        }
        base.OnFrameworkInitializationCompleted();
    }

    internal static void ResourcesForLanguage(SettingsManager settings)
    {
        LanguageData language = LanguageManager.languages.Find(item => item.id == settings.languageId)
            ?? LanguageManager.languages[0];
        Lang.Resources.Culture = CultureInfo.GetCultureInfo(language.id);
    }

    internal static MainView? CurrentView => (Current as MobileApp)?.mainView;

    public static bool TryGoBack() => CurrentView?.TryGoBack() == true;

    public static void RefreshCurrentView() => CurrentView?.Resume();

    public static void PauseCurrentView() => CurrentView?.Pause();

    private sealed class FontPreferences : INotifyPropertyChanged
    {
        public double Scale { get; private set; } = 1;
        public Func<double, double> ConvertSize { get; private set; } = size => size;
        public event PropertyChangedEventHandler? PropertyChanged;

        public void Update(double scale, Func<double, double> convertSize)
        {
            ConvertSize = convertSize;
            Scale = scale;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Scale)));
        }
    }
}
