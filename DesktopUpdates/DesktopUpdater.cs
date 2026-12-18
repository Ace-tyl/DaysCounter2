using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using DaysCounter2.Utils;
using DaysCounter2.Utils.Updates;
using MsBox.Avalonia;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Models;
using static DaysCounter2.Utils.Updates.UpdateText;

namespace DaysCounter2;

public partial class MainWindow
{
    private CancellationTokenSource? updateCheck;
    private UpdateRelease? availableUpdate;
    private bool promptPending, promptingUpdate, installOnExit, updateReady;

    // Keep the translation lookup so changing language never restarts an update.
    private Func<string>? updateMessage;
    private bool showManualUpdateHint;

    private void UpdateStatus(Func<string>? message = null, bool manual = false)
    {
        updateMessage = message;
        showManualUpdateHint = manual;
        RefreshUpdateStatusLanguage();
    }

    private void RefreshUpdateStatusLanguage()
    {
        string status = Lang.Resources.ui_version + "\n" + UpdateClient.CurrentVersion;
        if (updateMessage != null) status += "\n" + updateMessage();
        if (availableUpdate != null) status += "\n" + availableUpdate.Version;
        VersionText.Text = status;
        VersionText.Foreground = availableUpdate != null ? Brushes.Red : Brushes.Gray;
        ToolTip.SetTip(VersionText, showManualUpdateHint ? status + "\n" + Get("Manual") : status);
    }

    private async void StartUpdateCheck()
    {
        updateCheck?.Cancel();
        updateCheck?.Dispose();
        updateCheck = new();
        var token = updateCheck.Token;
        availableUpdate = null;
        promptPending = installOnExit = updateReady = false;
        UpdateStatus();
        if (App.settings.updateMode > 1) return;
        if (DesktopInstaller.PreviousAttemptFailed())
        {
            UpdateStatus(() => Get("InstallFailed"), manual: true);
            return;
        }
        try
        {
            UpdateStatus(() => Get("Checking"));
            var client = new UpdateClient(DesktopInstaller.Cache, DesktopInstaller.Platform());
            var release = await client.CheckAsync(token);
            if (token.IsCancellationRequested) return;
            availableUpdate = release;
            if (release == null)
            {
                UpdateStatus(() => Lang.Resources.ui_newestVersion);
                return;
            }
            if (App.settings.updateMode == 1 || release.DownloadUrl == null)
            {
                UpdateStatus(() => Lang.Resources.ui_newVersion, manual: true);
                return;
            }
            UpdateStatus(() => Get("Downloading"));
            var archive = await client.DownloadAsync(release, token);
            // Preflight the entire package and destination while we can still
            // report problems to the user. The helper rechecks after shutdown.
            await Task.Run(() => DesktopPackage.Validate(archive, Environment.ProcessPath!,
                release.Version, release.Sha256), token);
            if (token.IsCancellationRequested) return;
            updateReady = promptPending = true;
            UpdateStatus(() => Get("InstallNow"));
            TryPromptUpdate();
        }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested) return;
            Debug.WriteLine(ex);
            UpdateStatus(availableUpdate == null ? () => Get("CheckFailed") : () => Get("DownloadFailed"), manual: true);
        }
    }

    private async void TryPromptUpdate()
    {
        if (!promptPending || promptingUpdate || !IsActive || OwnedWindows.Any() ||
            TimerList.SelectedItems?.Count > 1 || workspaces.Current.Activity == SyncActivity.Syncing ||
            availableUpdate is not { } release) return;
        promptPending = false;
        promptingUpdate = true;
        try
        {
            string yes = WorkspaceText.Get("Yes"), no = WorkspaceText.Get("No");
            var box = MessageBoxManager.GetMessageBoxCustom(new MessageBoxCustomParams
            {
                ContentTitle = Get("Title"), ContentMessage = Get("Ready", release.Version),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = FontFamily,
                CanResize = false, Width = 440, SizeToContent = SizeToContent.Height, MaxHeight = 480,
                ButtonDefinitions = [new ButtonDefinition { Name = yes }, new ButtonDefinition { Name = no }]
            });
            string answer = await box.ShowWindowDialogAsync(this);
            if (updateCheck == null || release != availableUpdate) return;
            if (answer == yes || answer == no)
            {
                installOnExit = true;
                UpdateStatus(() => Get("Deferred"));
                if (answer == yes) Close();
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        finally { promptingUpdate = false; }
    }

    private void VersionBlock_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (updateReady)
        {
            promptPending = true;
            TryPromptUpdate();
            return;
        }
        try
        {
            string url = availableUpdate?.ReleaseUrl ?? UpdateClient.Releases + "/latest";
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    private void FinishUpdates()
    {
        updateCheck?.Cancel();
        updateCheck?.Dispose();
        updateCheck = null;
        if (installOnExit && App.settings.updateMode == 0)
            DesktopInstaller.Pending = availableUpdate;
    }
}
