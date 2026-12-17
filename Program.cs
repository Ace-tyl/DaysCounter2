using System;
using Avalonia;
using Avalonia.Media;

namespace DaysCounter2
{
    internal class Program
    {
        // Initialization code. Don't use any Avalonia, third-party APIs or any
        // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
        // yet and stuff might break.
        [STAThread]
        public static void Main(string[] args) => BuildAvaloniaApp()
            .StartWithClassicDesktopLifetime(args);

        // Avalonia configuration, don't remove; also used by visual designer.
        public static AppBuilder BuildAvaloniaApp()
        {
            var builder = AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();
            if (OperatingSystem.IsMacOS())
            {
                // macOS can fall back to LastResort for Persian and Arabic text.
                builder.With(new FontManagerOptions
                {
                    FontFallbacks =
                    [
                        new FontFallback { FontFamily = "Geeza Pro", UnicodeRange = UnicodeRange.Parse("U+0600-06FF") }
                    ]
                });
            }
            return builder.LogToTrace();
        }
    }
}
