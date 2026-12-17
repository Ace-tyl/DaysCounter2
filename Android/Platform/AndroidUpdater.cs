using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Content.PM;
using Android.Provider;
using AndroidX.Core.Content;
using DaysCounter2.Utils;
using DaysCounter2.Utils.Updates;
using Uri = Android.Net.Uri;

namespace DaysCounter2.Mobile;

// The activity owns the installer hand-off. Android may pause or stop an activity
// for many reasons (including a file picker), none of which is an explicit exit.
internal sealed class AndroidUpdater : IDisposable
{
    private readonly MainActivity activity;
    private readonly MainView view;
    private readonly UpdateClient client;
    private CancellationTokenSource lifetime = new();
    private byte? mode;
    private UpdateRelease? release;
    private string? apk;
    private string? busy;
    private Action? pending;
    private bool deferred, waitingForPermission, installing;

    internal AndroidUpdater(MainActivity activity, MainView view, string cache)
    {
        this.activity = activity;
        this.view = view;
        client = new UpdateClient(Path.Combine(cache, "DaysCounter2", "updates"));
        view.UpdateTick += Tick;
        view.UpdateMenu = Menu;
    }

    public void Dispose()
    {
        view.UpdateTick -= Tick;
        view.UpdateMenu = null;
        view.CloseUpdateNotice();
        lifetime.Cancel();
        lifetime.Dispose();
    }

    internal void Resume()
    {
        if (waitingForPermission)
        {
            waitingForPermission = false;
            if (activity.PackageManager?.CanRequestPackageInstalls() == true)
                RequestInstall();
        }
        Tick();
    }

    private void Tick()
    {
        if (mode != view.UpdateMode)
        {
            lifetime.Cancel();
            lifetime.Dispose();
            lifetime = new();
            mode = view.UpdateMode;
            release = null;
            pending = null;
            apk = busy = null;
            deferred = installing = waitingForPermission = false;
            if (mode < 2) _ = CheckAsync(manual: false);
        }
        if (pending != null && (installing ? view.CanInstallUpdate : view.CanPromptUpdate))
        {
            var run = pending;
            pending = null;
            run();
        }
    }

    private (string, Action?) Menu()
    {
        if (busy != null) return (UpdateText.Get(busy), null);
        if (release == null) return (UpdateText.Get("CheckNow"), () => _ = CheckAsync(manual: true));
        if (release.DownloadUrl == null) return (UpdateText.Get("Manual"), OpenRelease);
        if (apk == null) return ($"{UpdateText.Get("Download")} {release.Version}", () => _ = DownloadAsync(release));
        return ($"{UpdateText.Get("InstallNow")} {release.Version}", RequestInstall);
    }

    private async Task CheckAsync(bool manual)
    {
        var token = lifetime.Token;
        busy = "Checking";
        try
        {
            var result = await client.CheckAsync(token);
            if (token.IsCancellationRequested) return;
            release = result;
            if (result == null)
            {
                if (manual) pending = () => view.ShowUpdateNotice(Lang.Resources.ui_newestVersion);
            }
            else if (result.DownloadUrl == null)
                pending = () => view.ShowUpdateNotice($"{Lang.Resources.ui_newVersion} {result.Version}", OpenRelease, UpdateText.Get("Manual"));
            else if (mode == 0)
                await DownloadAsync(result);
            else
                pending = () => view.ShowUpdateNotice($"{Lang.Resources.ui_newVersion} {result.Version}",
                    () => _ = DownloadAsync(result), UpdateText.Get("Download"));
        }
        catch (Exception)
        {
            if (!token.IsCancellationRequested && manual)
                pending = () => view.ShowUpdateNotice(UpdateText.Get("CheckFailed"), OpenRelease, UpdateText.Get("Manual"));
        }
        finally { if (!token.IsCancellationRequested) busy = null; }
    }

    private async Task DownloadAsync(UpdateRelease result)
    {
        var token = lifetime.Token;
        pending = null;
        busy = "Downloading";
        try
        {
            var path = await client.DownloadAsync(result, token);
            if (!await Task.Run(() => IsCompatible(result, path), token)) throw new InvalidDataException();
            if (token.IsCancellationRequested) return;
            apk = path;
            pending = () => view.ShowUpdateNotice(UpdateText.Get("ReadyAndroid", result.Version),
                RequestInstall, WorkspaceText.Get("Yes"), () => deferred = true, WorkspaceText.Get("No"));
        }
        catch (Exception)
        {
            if (!token.IsCancellationRequested) Fail("DownloadFailed");
        }
        finally { if (!token.IsCancellationRequested) busy = null; }
    }

    internal bool TryInstallOnExit()
    {
        if (!deferred) return installing;
        RequestInstall();
        // The permission sheet may have opened synchronously and cleared installing.
        return true;
    }

    private void RequestInstall()
    {
        deferred = false;
        installing = true;
        pending = () => _ = InstallAsync();
        Tick();
    }

    private async Task InstallAsync()
    {
        var token = lifetime.Token;
        try
        {
            if (activity.PackageManager?.CanRequestPackageInstalls() != true)
            {
                installing = false;
                view.ShowUpdateNotice(UpdateText.Get("Permission"), OpenPermissionSettings, Lang.Resources.ui_settings);
                return;
            }

            // Cache files are evictable. Check again after a deferral or a round trip to Settings.
            if (release == null || apk == null || !await client.VerifyAsync(release, apk, token))
                throw new InvalidDataException();
            if (token.IsCancellationRequested) return;
            if (!view.CanInstallUpdate)
            {
                pending = () => _ = InstallAsync();
                return;
            }
            var uri = FileProvider.GetUriForFile(activity, activity.PackageName + ".updates", new Java.IO.File(apk));
            var intent = new Intent(Intent.ActionView);
            intent.SetDataAndType(uri, "application/vnd.android.package-archive");
            intent.AddFlags(ActivityFlags.GrantReadUriPermission);
            activity.StartActivity(intent);
            activity.Finish();
        }
        catch (Exception)
        {
            if (!token.IsCancellationRequested) Fail("InstallFailed");
        }
    }

    private void OpenPermissionSettings()
    {
        try
        {
            waitingForPermission = true;
            activity.StartActivity(new Intent(Settings.ActionManageUnknownAppSources, Uri.Parse("package:" + activity.PackageName)));
        }
        catch (Exception)
        {
            waitingForPermission = false;
            Fail("InstallFailed");
        }
    }

    private void Fail(string key)
    {
        installing = false;
        apk = null;
        pending = () => view.ShowUpdateNotice(UpdateText.Get(key), OpenRelease, UpdateText.Get("Manual"));
    }

    private void OpenRelease()
    {
        try { activity.StartActivity(new Intent(Intent.ActionView, Uri.Parse(release?.ReleaseUrl ?? UpdateClient.Releases))); }
        catch (Exception) { view.ShowUpdateNotice(release?.ReleaseUrl ?? UpdateClient.Releases); }
    }

    private bool IsCompatible(UpdateRelease result, string path)
    {
        var pm = activity.PackageManager!;
        var flags = OperatingSystem.IsAndroidVersionAtLeast(28) ? PackageInfoFlags.SigningCertificates : PackageInfoFlags.Signatures;
        using var current = pm.GetPackageInfo(activity.PackageName!, flags);
        using var archive = pm.GetPackageArchiveInfo(path, flags);
        if (archive == null || current == null || archive.PackageName != current.PackageName ||
            archive.VersionName != result.Version || Code(archive) <= Code(current)) return false;

        var installed = Signers(current);
        var candidate = Signers(archive);
        return installed.Length > 0 && installed.SequenceEqual(candidate);

        static long Code(PackageInfo info) => OperatingSystem.IsAndroidVersionAtLeast(28) ? info.LongVersionCode : info.VersionCode;

        static string[] Signers(PackageInfo info)
        {
            var signatures = OperatingSystem.IsAndroidVersionAtLeast(28) ? info.SigningInfo?.GetApkContentsSigners() : info.Signatures;
            return (signatures ?? []).Select(s => s.ToCharsString()!).Order(StringComparer.Ordinal).ToArray();
        }
    }
}
