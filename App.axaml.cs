using System;
using System.IO;
using System.Runtime.Serialization.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using DaysCounter2.Utils;

namespace DaysCounter2
{
    public partial class App : Application
    {
        public static string appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DaysCounter2");
        public static string appFilePath = "", appSettingsPath = "";
        public static SettingsManager settings = new SettingsManager();
        public static string githubRepo = "Ace-tyl/DaysCounter2", appName = "Days Counter 2";
        public static string fileName = "";

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);

            appFilePath = Path.Combine(appDataPath, WorkspaceManager.DefaultFile);
            appSettingsPath = Path.Combine(appDataPath, "settings.json");
            if (!Directory.Exists(appDataPath))
            {
                Directory.CreateDirectory(appDataPath);
            }
            if (File.Exists(appSettingsPath))
            {
                FileStream stream = File.OpenRead(appSettingsPath);
                try
                {
                    DataContractJsonSerializer ser = new(typeof(SettingsManager));
                    var result = ser.ReadObject(stream);
                    if (result != null)
                    {
                        settings = (SettingsManager)result;
                    }
                }
                catch { }
                stream.Close();
            }
            if (settings.windowFont != "")
            {
                try
                {
                    Setter setter = new Setter(Window.FontFamilyProperty, FontFamily.Parse(settings.windowFont));
                    Styles.Add(new Style(x => x.OfType<Window>())
                    {
                        Setters = { setter }
                    });
                }
                catch { }
            }
            LanguageData data = LanguageManager.languages.Find((language) => language.id == settings.languageId) ?? LanguageManager.languages[0];
            Setter flowSetter = new Setter(Window.FlowDirectionProperty, data.flowDirection);
            Styles.Add(new Style(x => x.OfType<Window>())
            {
                Setters = { flowSetter }
            });
        }

        public override void OnFrameworkInitializationCompleted()
        {
            Lang.Resources.Culture = new System.Globalization.CultureInfo(settings.languageId);

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.MainWindow = new MainWindow();
                if (desktop.Args != null && desktop.Args.Length > 0)
                {
                    string name = desktop.Args[0];
                    if (name.EndsWith(".dc2e", StringComparison.OrdinalIgnoreCase) && File.Exists(name))
                    {
                        FileAttributes attributes = File.GetAttributes(name);
                        if (!attributes.HasFlag(FileAttributes.ReadOnly))
                        {
                            fileName = Path.GetFileNameWithoutExtension(name);
                            appFilePath = Path.GetFullPath(name);
                        }
                    }
                }
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}