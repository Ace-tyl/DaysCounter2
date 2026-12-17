using DaysCounter2.Utils.Updates;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

static void Assert(bool ok)
{
    if (!ok) throw new InvalidOperationException("Package assertion failed.");
}

static void Throws(Action check)
{
    try { check(); }
    catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { return; }
    throw new InvalidOperationException("Expected update rejection.");
}

static string Hash(string path)
{
    using var stream = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(stream));
}

static void CheckRollback(string root)
{
    var source = Directory.CreateDirectory(Path.Combine(root, "rollback")).FullName;
    File.WriteAllText(Path.Combine(root, "lib"), "old");
    File.WriteAllText(Path.Combine(source, "lib"), "new");
    File.WriteAllText(Path.Combine(source, "added"), "new");
    bool keep = false;
    Throws(() => DesktopPackage.ReplaceFiles(source, root, ["lib", "added", "missing"], ref keep));
    Assert(!keep && File.ReadAllText(Path.Combine(root, "lib")) == "old" && !File.Exists(Path.Combine(root, "added")));
    Console.WriteLine("OK rollback");
}

static void CheckMalformed(string root)
{
    foreach (var attack in new[] { "../outside", "/outside", "unexpected", "libHarfBuzzSharp.so" })
    {
        using var data = new MemoryStream();
        using (var pack = new ZipArchive(data, ZipArchiveMode.Create, leaveOpen: true))
        {
            var bad = pack.CreateEntry(attack);
            if (attack.EndsWith(".so")) bad.ExternalAttributes = unchecked((int)0xa1ff0000);
            using (var stream = bad.Open()) stream.Write("../outside"u8);
            foreach (var name in new[] { "libSkiaSharp.so", "DaysCounter2.pdb", "DaysCounter2" })
                pack.CreateEntry(name);
        }
        using var zip = new ZipArchive(data, ZipArchiveMode.Read);
        string stage = Directory.CreateDirectory(Path.Combine(root, "staging")).FullName;
        Throws(() => DesktopPackage.ExtractFlat(zip, stage, root, "2.4.0.20261217", false));
        Assert(!Directory.EnumerateFileSystemEntries(stage).Any() && !File.Exists(Path.Combine(root, "outside")));
    }
    Console.WriteLine("OK forbidden archive paths and links");
}

static void CheckMacRejection(string exe, string source, string version, string root)
{
    foreach (string file in new[] { "MacOS/libSkiaSharp.dylib", "Resources/AppIcon.icns" })
    {
        string copy = Path.Combine(root, "damaged.zip");
        File.Copy(source, copy, overwrite: true);
        using (var zip = ZipFile.Open(copy, ZipArchiveMode.Update))
        using (var content = zip.GetEntry("DaysCounter2.app/Contents/" + file)!.Open())
            content.Write("!"u8);
        // The altered package has its own matching digest, but must still be rejected.
        Throws(() => DesktopPackage.Install(copy, exe, version, Hash(copy)));
    }
    string data = Path.Combine(Path.GetDirectoryName(exe)!, "user.dc2e");
    File.WriteAllText(data, "save me");
    Throws(() => DesktopPackage.Install(source, exe, version, Hash(source)));
    Assert(File.ReadAllText(data) == "save me");
    File.Delete(data);
    Console.WriteLine("OK altered signature, library link and unexpected data inside bundle");
}

// Pass two local release directories, each containing the ZIPs built by bin/publish.sh.
// Exercise both flat layouts on every host. Native macOS also tests the real signature and bundle swap.
static void CheckRelease(string root, string platform, string oldPath, string newPath)
{
    string Zip(string dir) => Directory.GetFiles(dir, $"DaysCounter2-{platform}-v*.zip").Single();
    string original = Zip(oldPath), update = Zip(newPath);
    string version = Path.GetFileNameWithoutExtension(update).Split("-v").Last();
    string hash = Hash(update);
    bool mac = platform.StartsWith("macOS-"), win = platform == "Windows";
    string dir = Directory.CreateDirectory(Path.Combine(root, platform + " testing 空格")).FullName;
    string data = Path.Combine(dir, "untouched.dc2e");
    File.WriteAllText(data, "events");
    string exe = Path.Combine(dir, mac ? "DaysCounter2.app/Contents/MacOS/DaysCounter2" : win ? "DaysCounter2.exe" : "DaysCounter2");
    if (mac)
    {
        using var p = Process.Start(new ProcessStartInfo("/usr/bin/ditto")
            { UseShellExecute = false, ArgumentList = { "-x", "-k", original, dir } })!;
        p.WaitForExit();
        Assert(p.ExitCode == 0);
    }
    else ZipFile.ExtractToDirectory(original, dir);
    string before = Hash(exe);
    if (mac || (win ? OperatingSystem.IsWindows() : OperatingSystem.IsLinux()))
    {
        if (platform == "macOS-ARM") CheckMacRejection(exe, update, version, root);
        Throws(() => DesktopPackage.Install(update, exe, version, new string('0', 64)));
        Throws(() => DesktopPackage.Validate(update, exe, "9.9.9.99999999", hash));
        Assert(Hash(exe) == before);
        DesktopPackage.Validate(update, exe, version, hash);
        Assert(Hash(exe) == before);
        DesktopPackage.Install(update, exe, version, hash);
    }
    else
    {
        var stage = Directory.CreateDirectory(Path.Combine(dir, ".stage")).FullName;
        using var zip = ZipFile.OpenRead(update);
        var files = DesktopPackage.ExtractFlat(zip, stage, dir, version, win);
        bool keep = false;
        DesktopPackage.ReplaceFiles(stage, dir, files, ref keep);
        Assert(!keep);
    }
    using var archive = ZipFile.OpenRead(update);
    using var binary = archive.GetEntry(Path.GetRelativePath(dir, exe).Replace('\\', '/'))!.Open();
    Assert(Hash(exe) != before && Hash(exe) == Convert.ToHexString(SHA256.HashData(binary)));
    Assert(File.ReadAllText(data) == "events");
    if (mac) Assert(File.ResolveLinkTarget(Path.Combine(Path.GetDirectoryName(exe)!, "libSkiaSharp.dylib"), true)!.Exists);
    if (!OperatingSystem.IsWindows() && !win) Assert(File.GetUnixFileMode(exe).HasFlag(UnixFileMode.UserExecute));
    Assert(!Directory.EnumerateDirectories(dir, ".dc2-*").Any());
    Console.WriteLine("OK " + platform);
}

var root = Directory.CreateTempSubdirectory("dc2-package-");
try
{
    CheckRollback(root.FullName);
    CheckMalformed(root.FullName);
    if (args.Length == 2)
    {
        CheckRelease(root.FullName, "Linux", args[0], args[1]);
        CheckRelease(root.FullName, "Windows", args[0], args[1]);
        if (OperatingSystem.IsMacOS())
            foreach (var arch in new[] { "Universal", "Intel", "ARM" })
                CheckRelease(root.FullName, "macOS-" + arch, args[0], args[1]);
    }
}
finally { root.Delete(recursive: true); }
