using Android.App;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Android.Util;
using Android.Views;
using AndroidX.Activity;
using Avalonia;
using Avalonia.Android;

namespace DaysCounter2.Mobile;

[Activity(
    Name = "io.github.acetyl.dayscounter2.MainActivity",
    Theme = "@style/Theme.AppCompat.DayNight.NoActionBar",
    Icon = "@drawable/days_counter_icon",
    MainLauncher = true,
    Exported = true,
    WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode | ConfigChanges.FontScale)]
public sealed class MainActivity : AvaloniaMainActivity
{
    private AndroidUpdater? updater;

    protected override AppBuilder CreateAppBuilder() => AppBuilder.Configure<MobileApp>()
        .UseAndroid()
        .WithInterFont();

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        ApplyFontScale();
        base.OnCreate(savedInstanceState);
        OnBackPressedDispatcher.AddCallback(this, new NavigateBack(this));
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        ApplyFontScale();
    }

    private void ApplyFontScale()
    {
        if (Resources?.DisplayMetrics is not { Density: > 0 } metrics)
            return;

        // Avalonia uses device-independent pixels, so convert Android's scaled text units to dp.
        MobileApp.SetFontScale(Resources.Configuration?.FontScale ?? 1,
            size => TypedValue.ApplyDimension(ComplexUnitType.Sp, (float)size, metrics) / metrics.Density);
    }

    protected override void OnResume()
    {
        base.OnResume();
        MobileApp.RefreshCurrentView();
        if (MobileApp.CurrentView is { } view && CacheDir is { } cache)
        {
            updater ??= new AndroidUpdater(this, view, cache.AbsolutePath);
            updater.Resume();
        }
    }

    protected override void OnPause()
    {
        MobileApp.PauseCurrentView();
        base.OnPause();
    }

    protected override void OnDestroy()
    {
        updater?.Dispose();
        base.OnDestroy();
    }

    private sealed class NavigateBack(MainActivity activity) : OnBackPressedCallback(true)
    {
        public override void HandleOnBackPressed()
        {
            if (MobileApp.TryGoBack() || activity.updater?.TryInstallOnExit() == true)
                return;

            Enabled = false;
            try { activity.OnBackPressedDispatcher.OnBackPressed(); }
            finally { Enabled = true; }
        }
    }
}
