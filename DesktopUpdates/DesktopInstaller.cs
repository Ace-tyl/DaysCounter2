using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace DaysCounter2.Utils.Updates;

internal static class DesktopInstaller
{
    internal const string Switch = "--apply-update";
    internal static readonly string Cache = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DaysCounter2", "updates");
    private static readonly string Failure = Path.Combine(Cache, "install-failed");
    internal static UpdateRelease? Pending { get; set; }

    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("SingleFile", "IL3000",
        Justification = "An empty Assembly.Location identifies single-file deployments eligible for replacement.")]
    internal static string? Platform()
    {
        var path = Environment.ProcessPath;
        if (path == null || Path.GetFileNameWithoutExtension(path) != "DaysCounter2" ||
            !string.IsNullOrEmpty(typeof(DesktopInstaller).Assembly.Location)) return null;
        if (OperatingSystem.IsMacOS()) return "macOS-" + DesktopPackage.MacArchitecture(path);
        if (RuntimeInformation.ProcessArchitecture != Architecture.X64) return null;
        return OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsLinux() ? "Linux" : null;
    }

    internal static bool PreviousAttemptFailed()
    {
        bool failed = File.Exists(Failure);
        try
        {
            if (failed) File.Delete(Failure);
            if (OperatingSystem.IsWindows() && Directory.Exists(Cache))
            {
                foreach (var file in Directory.EnumerateFiles(Cache, "installer-*.exe"))
                {
                    if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(file)[10..], "N", out _))
                        File.Delete(file); // Windows keeps a running helper locked.
                }
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        return failed;
    }

    private static void Failed(Exception ex)
    {
        Debug.WriteLine(ex);
        try { File.WriteAllText(Failure, DateTime.UtcNow.ToString("O")); }
        catch (Exception error) { Debug.WriteLine(error); }
    }

    private sealed record Request(int Parent, string Version, string Sha256);

    [DllImport("libc", EntryPoint = "getppid")]
    private static extern int GetParentPid();

    // Only a normal, completed desktop shutdown reaches here. The helper runs the
    // currently installed code. No executable from the download is started.
    internal static void LaunchPending()
    {
        if (Pending is not { } release) return;
        try
        {
            string exe = Environment.ProcessPath!;
            if (OperatingSystem.IsWindows())
            {
                var copy = Path.Combine(Cache, $"installer-{Guid.NewGuid():N}.exe");
                File.Copy(exe, copy);
                exe = copy;
            }
            var start = new ProcessStartInfo(exe)
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Cache,
                RedirectStandardInput = true, RedirectStandardOutput = true,
                ArgumentList = { Switch }
            };
            using var child = Process.Start(start) ?? throw new IOException("Updater failed to start.");
            child.StandardInput.WriteLine(JsonSerializer.Serialize(new Request(
                Environment.ProcessId, release.Version, release.Sha256)));
            child.StandardInput.Close();
            // Keep the parent alive until the helper has opened its process handle.
            if (child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult() != "ready")
                throw new IOException("Updater startup failed.");
        }
        catch (Exception ex) { Failed(ex); }
    }

    private static byte[] Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return SHA256.HashData(stream);
    }

    // Run before Avalonia initializes, so no desktop libraries are locked on Windows.
    // Derive the destination from the waiting parent and the source from the fixed cache.
    internal static void Apply()
    {
        try
        {
            if (!Console.IsInputRedirected || !Console.IsOutputRedirected) return;
            var request = JsonSerializer.Deserialize<Request>(Console.ReadLine() ?? "")!;
            if (!Version.TryParse(request.Version, out var version) || version.Revision < 0 ||
                version.ToString() != request.Version || version <= Version.Parse(UpdateClient.CurrentVersion))
                throw new InvalidDataException();
            using var parent = Process.GetProcessById(request.Parent);
            var self = Environment.ProcessPath!;
            var target = self;
            if (OperatingSystem.IsWindows())
            {
                target = parent.MainModule?.FileName ?? throw new IOException();
                if (Path.GetFileName(target) != "DaysCounter2.exe" ||
                    !CryptographicOperations.FixedTimeEquals(Hash(self), Hash(target))) throw new InvalidDataException();
            }
            // An emulated process can report the translator as its MainModule.
            // Unix runs the helper directly from the installed executable.
            else if (request.Parent != GetParentPid()) throw new InvalidDataException();

            var platform = OperatingSystem.IsWindows() ? "Windows" : Platform() ?? throw new InvalidDataException();
            var archive = Path.Combine(Cache, $"DaysCounter2-{platform}-v{version}.zip");
            Console.WriteLine("ready");
            if (!parent.WaitForExit(60000)) throw new TimeoutException();
            DesktopPackage.Install(archive, target, request.Version, request.Sha256);
            try { File.Delete(archive); } catch (Exception ex) { Debug.WriteLine(ex); }
        }
        catch (Exception ex) { Failed(ex); Environment.ExitCode = 1; }
    }
}
