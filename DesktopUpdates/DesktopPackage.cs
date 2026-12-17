using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;

namespace DaysCounter2.Utils.Updates;

internal static partial class DesktopPackage
{
    private const string AppName = "DaysCounter2";
    private const long SizeLimit = 320L * 1024 * 1024;

    internal static void Validate(string archivePath, string targetExecutable, string releaseVersion, string expectedSha256)
        => ProcessArchive(archivePath, targetExecutable, releaseVersion, expectedSha256, install: false);

    internal static void Install(string archivePath, string targetExecutable, string releaseVersion, string expectedSha256)
        => ProcessArchive(archivePath, targetExecutable, releaseVersion, expectedSha256, install: true);

    private static void ProcessArchive(string archivePath, string targetExecutable, string version, string digest, bool install)
    {
        bool mac = OperatingSystem.IsMacOS();
        bool windows = OperatingSystem.IsWindows();
        string executable = windows ? AppName + ".exe" : AppName;
        Require((mac || windows || OperatingSystem.IsLinux()) && Version.TryParse(version, out _) &&
                Path.IsPathFullyQualified(targetExecutable) && Path.GetFileName(targetExecutable) == executable);
        CheckPath(targetExecutable, directory: false);
        string target = mac ? InstalledBundle(targetExecutable) : Path.GetDirectoryName(targetExecutable)!;
        string parent = mac ? Path.GetDirectoryName(target)! : target;
        CheckPath(parent, directory: true);

        using var stream = File.OpenRead(archivePath);
        Require(stream.Length is > 0 and <= SizeLimit &&
                CryptographicOperations.FixedTimeEquals(SHA256.HashData(stream), Convert.FromHexString(digest)));
        stream.Position = 0;
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        Require(zip.Entries.Count is > 0 and <= 32 && zip.Entries.Sum(e => e.Length) <= SizeLimit);

        // Same volume as the target, private, and never reused after a failed update.
        string stage = Path.Combine(parent, ".dc2-" + Guid.NewGuid().ToString("N"));
        if (windows) Directory.CreateDirectory(stage);
        else Directory.CreateDirectory(stage, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        bool keepBackup = false;
        try
        {
            if (mac)
            {
                string bundle = ExtractBundle(zip, stage, version, MacArchitecture(targetExecutable));
                CheckBundleContents(target, bundle);
                if (install) SwapBundles(bundle, target);
            }
            else
            {
                string[] files = ExtractFlat(zip, stage, target, version, windows);
                if (install) ReplaceFiles(stage, target, files, ref keepBackup);
            }
        }
        finally
        {
            if (!keepBackup)
            {
                try { Directory.Delete(stage, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    private static void Require(bool condition)
    {
        if (!condition) throw new InvalidDataException("Invalid Days Counter 2 update package or installation.");
    }

    private static void CheckPath(string path, bool directory)
    {
        var attributes = File.GetAttributes(path);
        Require(!attributes.HasFlag(FileAttributes.ReparsePoint) && attributes.HasFlag(FileAttributes.Directory) == directory);
        if (!directory && attributes.HasFlag(FileAttributes.ReadOnly)) throw new UnauthorizedAccessException(path);
    }

    private static int UnixType(ZipArchiveEntry entry) => (entry.ExternalAttributes >> 16) & 0xf000;

    // Use only paths supplied by the package layout. Never extract a path chosen by the ZIP.
    private static void Extract(ZipArchive zip, string name, string stage, bool executable = false)
    {
        var entry = zip.GetEntry(name) ?? throw new InvalidDataException(name);
        Require(UnixType(entry) is 0 or 0x8000 && entry.Length is > 0 and <= SizeLimit);
        string path = Path.Combine(stage, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var input = entry.Open();
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        byte[] buffer = new byte[81920];
        while (output.Position < entry.Length)
        {
            int n = (int)Math.Min(buffer.Length, entry.Length - output.Position);
            input.ReadExactly(buffer, 0, n);
            output.Write(buffer, 0, n);
        }
        Require(input.ReadByte() == -1);
        if (!OperatingSystem.IsWindows())
        {
            var mode = File.GetUnixFileMode(path) & ~(UnixFileMode.GroupWrite | UnixFileMode.OtherWrite);
            if (executable) mode |= UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
            File.SetUnixFileMode(path, mode);
        }
    }

    internal static string[] ExtractFlat(ZipArchive zip, string stage, string target, string version, bool windows)
    {
        // Replace dependencies first. The executable is the last file committed.
        string[] files = windows
            ? ["av_libglesv2.dll", "libHarfBuzzSharp.dll", "libSkiaSharp.dll", "DaysCounter2.pdb", "DaysCounter2.exe"]
            : ["libHarfBuzzSharp.so", "libSkiaSharp.so", "DaysCounter2.pdb", AppName];
        Require(zip.Entries.Count == files.Length);
        foreach (string name in files)
        {
            string destination = Path.Combine(target, name);
            try { CheckPath(destination, directory: false); }
            catch (FileNotFoundException) when (name != files[^1]) { }
            Extract(zip, name, stage, executable: name == AppName);
            if (!name.EndsWith(".pdb", StringComparison.Ordinal))
                CheckArchitecture(Path.Combine(stage, name), windows);
        }
        CheckArchitecture(Path.Combine(target, files[^1]), windows);
        // The single-file host embeds AssemblyFileVersionAttribute as an ECMA-335 custom attribute.
        byte[] attribute = Encoding.UTF8.GetBytes($"\u0001\0{(char)version.Length}{version}\0\0");
        using var binary = File.OpenRead(Path.Combine(stage, files[^1]));
        byte[] buffer = new byte[65536];
        int count;
        while ((count = binary.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false)) >= attribute.Length)
        {
            if (buffer.AsSpan(0, count).IndexOf(attribute) >= 0) return files;
            binary.Position -= attribute.Length - 1;
        }
        throw new InvalidDataException("Version mismatch.");
    }

    private static void CheckArchitecture(string path, bool windows)
    {
        using var file = File.OpenRead(path);
        if (windows)
        {
            using var pe = new PEReader(file);
            Require(pe.PEHeaders.CoffHeader.Machine == Machine.Amd64);
        }
        else
        {
            Span<byte> elf = stackalloc byte[20];
            file.ReadExactly(elf);
            Require(elf.StartsWith("\u007fELF\u0002\u0001"u8) && elf[18] == 62 && elf[19] == 0);
        }
    }

    internal static void ReplaceFiles(string stage, string target, string[] files, ref bool keepBackup)
    {
        int committed = 0;
        try
        {
            foreach (string name in files)
            {
                string next = Path.Combine(stage, name);
                string path = Path.Combine(target, name);
                if (File.Exists(path)) File.Replace(next, path, next + ".bak");
                else File.Move(next, path);
                committed++;
            }
        }
        catch
        {
            // Preserve the remaining originals on disk if even the rollback is interrupted.
            keepBackup = true;
            // ReplaceFile on Windows may move the original to backup before reporting a failure.
            if (committed < files.Length && File.Exists(Path.Combine(stage, files[committed] + ".bak")))
                committed++;
            while (committed > 0)
            {
                string name = files[--committed];
                string path = Path.Combine(target, name);
                string backup = Path.Combine(stage, name + ".bak");
                if (File.Exists(backup)) File.Move(backup, path, overwrite: true);
                else File.Delete(path);
            }
            keepBackup = false;
            throw;
        }
    }
}
