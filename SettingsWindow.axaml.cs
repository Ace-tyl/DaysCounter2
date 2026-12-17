using System;
using System.Diagnostics;
using System.Linq;
using Avalonia.Automation;
using MsBox.Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DaysCounter2.Utils;
using DaysCounter2.Utils.Updates;

namespace DaysCounter2
{
    public partial class SettingsWindow : Window
    {
        public bool savedSettings = false;
        public bool languageModified = false;
        public bool fontModified = false;

        Color futureColor { get; set; }
        Color pastColor { get; set; }
        Color distantColor { get; set; }


        IBrush? defaultBrush;

        private readonly WorkspaceManager workspaces;
        private readonly GradientRange gradientRange;
        private Workspace[] choices = [];
        private Workspace Selected => WorkspaceSelector.SelectedIndex >= 0
            ? choices[WorkspaceSelector.SelectedIndex] : workspaces.Current;

        public SettingsWindow() : this(new WorkspaceManager(App.appDataPath, App.settings)) { }

        internal SettingsWindow(WorkspaceManager manager)
        {
            workspaces = manager;
            InitializeComponent();
            WorkspaceLabel.Text = WorkspaceText.Get("CurrentWorkspace");
            AutomationProperties.SetName(WorkspaceSelector, WorkspaceLabel.Text);
            OnlineSyncButton.Content = WorkspaceText.Get("OnlineSync");
            WorkspacesButton.Content = WorkspaceText.Get("EditWorkspaces");
            SetChoices(workspaces.Current);
            LanguageSelector.ItemsSource = LanguageManager.languages;
            LanguageSelector.SelectedIndex = LanguageManager.languages.FindIndex(x => x.id == App.settings.languageId);
            futureColor = App.settings.futureColor;
            pastColor = App.settings.pastColor;
            distantColor = App.settings.distantColor;
            PickFutureColor.BorderBrush = new SolidColorBrush(Color.FromRgb(128, 128, 128));
            PickPastColor.BorderBrush = new SolidColorBrush(Color.FromRgb(128, 128, 128));
            PickDistantColor.BorderBrush = new SolidColorBrush(Color.FromRgb(128, 128, 128));
            PickFutureColor.Background = new SolidColorBrush(futureColor);
            PickPastColor.Background = new SolidColorBrush(pastColor);
            PickDistantColor.Background = new SolidColorBrush(distantColor);
            BackgroundGradientSelector.SelectedIndex = App.settings.backgroundGradientMode;
            BackgroundGradientLow.TextConverter = BackgroundGradientHigh.TextConverter =
                DisplayNumbers.InputConverter(Lang.Resources.Culture, "0.0");
            gradientRange = new GradientRange(BackgroundGradientLow, BackgroundGradientHigh);
            BackgroundGradientLow.Value = (decimal)App.settings.backgroundGradientLow;
            BackgroundGradientHigh.Value = (decimal)App.settings.backgroundGradientHigh;
            DateTimeFormatInput.Text = App.settings.dateTimeFormat;
            DateTimeCalendarSelector.SelectedIndex = App.settings.dateTimeCalendar;
            defaultBrush = DateTimeFormatInput.Foreground;
            DestModeSelector.SelectedIndex = App.settings.destinationShowingMode;
            UpdateLabel.Text = UpdateText.Get("Title");
            AutomationProperties.SetName(UpdateModeSelector, UpdateLabel.Text);
            UpdateModeSelector.ItemsSource = new[] { UpdateText.Get("Auto"), UpdateText.Get("CheckOnly"), UpdateText.Get("Off") };
            UpdateModeSelector.SelectedIndex = Math.Min((int)App.settings.updateMode, 2);
            var systemFonts = FontManager.Current.SystemFonts;
            int index = 0;
            foreach (var font in systemFonts)
            {
                var name = font.Name;
                if (name == App.settings.windowFont)
                {
                    index = FontSelector.Items.Count;
                }
                FontSelector.Items.Add(new ComboBoxItem()
                {
                    Content = name,
                    FontFamily = font
                });
            }
            FontSelector.SelectedIndex = index;
        }

        private void SetChoices(Workspace preferred)
        {
            choices = workspaces.Choices.ToArray();
            WorkspaceSelector.ItemsSource = choices.Select(w => w.Name).ToArray();
            WorkspaceSelector.SelectedIndex = Array.IndexOf(choices, choices.Contains(preferred) ? preferred : workspaces.Current);
        }

        private void WorkspaceDefault_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
            WorkspaceSelector.SelectedIndex = Array.IndexOf(choices, workspaces.Default);

        private async void EditWorkspaces_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            var preferred = Selected;
            await WorkspaceViews.EditWorkspacesAsync(this, workspaces);
            SetChoices(preferred);
        }

        private async void OnlineSync_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            try
            {
                Selected.Load();
                await WorkspaceViews.OnlineSyncAsync(this, Selected);
            }
            catch (Exception ex) when (EventFile.IsFileError(ex))
            {
                await MessageBoxManager.GetMessageBoxStandard(App.appName, WorkspaceText.Get("FileError")).ShowWindowDialogAsync(this);
            }
        }

        private async void SaveButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            try { Selected.Load(); }
            catch (Exception ex) when (EventFile.IsFileError(ex))
            {
                await MessageBoxManager.GetMessageBoxStandard(App.appName, WorkspaceText.Get("FileError")).ShowWindowDialogAsync(this);
                return;
            }
            if (LanguageSelector.SelectedItem != null)
            {
                string selectedLanguageId = ((LanguageData)LanguageSelector.SelectedItem).id;
                if (App.settings.languageId != selectedLanguageId)
                {
                    languageModified = true;
                }
                App.settings.languageId = selectedLanguageId;
            }
            App.settings.futureColor = futureColor;
            App.settings.pastColor = pastColor;
            App.settings.distantColor = distantColor;
            gradientRange.Commit();
            App.settings.backgroundGradientMode = (byte)BackgroundGradientSelector.SelectedIndex;
            App.settings.backgroundGradientLow = (double)(BackgroundGradientLow.Value ?? (decimal)1.0);
            App.settings.backgroundGradientHigh = (double)(BackgroundGradientHigh.Value ?? (decimal)1000.0);
            App.settings.dateTimeFormat = DateTimeFormatInput.Text ?? "yyyy-MM-dd HH:mm:ss";
            App.settings.dateTimeCalendar = (byte)DateTimeCalendarSelector.SelectedIndex;
            App.settings.destinationShowingMode = (byte)DestModeSelector.SelectedIndex;
            App.settings.updateMode = (byte)UpdateModeSelector.SelectedIndex;
            string oldFamilyName = App.settings.windowFont;
            if (FontSelector.SelectedItem != null)
            {
                if (FontSelector.SelectedIndex > 0)
                {
                    App.settings.windowFont = ((ComboBoxItem)FontSelector.SelectedItem).FontFamily.Name;
                }
                else
                {
                    App.settings.windowFont = "";
                }
                if (oldFamilyName != App.settings.windowFont)
                {
                    fontModified = true;
                }
            }
            try
            {
                workspaces.Select(Selected);
                savedSettings = true;
                Close();
            }
            catch (Exception ex) when (EventFile.IsFileError(ex))
            {
                await MessageBoxManager.GetMessageBoxStandard(App.appName, WorkspaceText.Get("FileError")).ShowWindowDialogAsync(this);
            }
        }

        private async void PickFutureColor_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            ColorSelector colorSelector = new(futureColor);
            await colorSelector.ShowDialog(this);
            if (colorSelector.selectedColor != null)
            {
                futureColor = (Color)colorSelector.selectedColor;
                PickFutureColor.Background = new SolidColorBrush(futureColor);
            }
        }

        private async void PickPastColor_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            ColorSelector colorSelector = new(pastColor);
            await colorSelector.ShowDialog(this);
            if (colorSelector.selectedColor != null)
            {
                pastColor = (Color)colorSelector.selectedColor;
                PickPastColor.Background = new SolidColorBrush(pastColor);
            }
        }

        private async void PickDistantColor_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            ColorSelector colorSelector = new(distantColor);
            await colorSelector.ShowDialog(this);
            if (colorSelector.selectedColor != null)
            {
                pastColor = (Color)colorSelector.selectedColor;
                PickPastColor.Background = new SolidColorBrush(pastColor);
            }
        }

        private void DateTimeFormatInput_TextChanged(object? sender, TextChangedEventArgs e)
        {
            bool formatFailed = false;
            if (DateTimeFormatInput.Text == "")
            {
                formatFailed = true;
            }
            try
            {
                string _ = DateTime.Now.ToString(DateTimeFormatInput.Text);
            }
            catch (FormatException)
            {
                formatFailed = true;
            }
            if (formatFailed)
            {
                DateTimeFormatInput.Foreground = new SolidColorBrush(Color.FromRgb(255, 0, 0));
                SaveButton.IsEnabled = false;
            }
            else
            {
                DateTimeFormatInput.Foreground = defaultBrush;
                SaveButton.IsEnabled = true;
            }
        }

        private void DateTimeFormatText_PointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
        {
            Process.Start(new ProcessStartInfo() { FileName = Lang.Resources.settings_dateTimeFormat_helpUrl, UseShellExecute = true });
        }

        private void LangDefault_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            LanguageSelector.SelectedIndex = 0;
        }

        private void TimeFormatDefault_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            DateTimeFormatInput.Text = "yyyy-MM-dd HH:mm:ss";
            DateTimeCalendarSelector.SelectedIndex = 0;
        }

        private void ColorDefault_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            futureColor = new Color(160, 102, 204, 255);
            pastColor = new Color(160, 238, 0, 0);
            distantColor = new Color(0, 0, 0, 0);
            PickFutureColor.Background = new SolidColorBrush(futureColor);
            PickPastColor.Background = new SolidColorBrush(pastColor);
            PickDistantColor.Background = new SolidColorBrush(distantColor);
        }

        private void UpdateDefault_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
            UpdateModeSelector.SelectedIndex = 0;

        private void DestModeDefault_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            DestModeSelector.SelectedIndex = 0;
        }

        private void FontDefault_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            FontSelector.SelectedIndex = 0;
        }

        private void GradientDefault_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            BackgroundGradientSelector.SelectedIndex = (int)BackgroundGradientModes.Logarithm;
            BackgroundGradientLow.Value = (decimal)1.0;
            BackgroundGradientHigh.Value = (decimal)1000.0;
        }

        private void BackgroundGradientSelector_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (BackgroundGradientSelector == null)
            {
                return;
            }
            if (BackgroundGradientSelector.SelectedIndex == (int)BackgroundGradientModes.Disabled)
            {
                BackgroundGradientParameterGrid.IsVisible = false;
                PickDistantColorText.IsVisible = false;
                PickDistantColor.IsVisible = false;
            }
            else
            {
                BackgroundGradientParameterGrid.IsVisible = true;
                PickDistantColorText.IsVisible = true;
                PickDistantColor.IsVisible = true;

                if (BackgroundGradientSelector.SelectedIndex == (int)BackgroundGradientModes.Logarithm)
                {
                    BackgroundGradientLow.Minimum = BackgroundGradientLow.Increment;
                    if (BackgroundGradientLow.Value < BackgroundGradientLow.Increment)
                    {
                        BackgroundGradientLow.Value = BackgroundGradientLow.Increment;
                    }
                }
                else if (BackgroundGradientSelector.SelectedIndex == (int)BackgroundGradientModes.Linear)
                {
                    BackgroundGradientLow.Minimum = 0;
                }
            }
        }
    }
}
