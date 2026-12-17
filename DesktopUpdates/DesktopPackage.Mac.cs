using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace DaysCounter2.Utils.Updates;

internal static partial class DesktopPackage
{
    private const string Bundle = AppName + ".app";
    private const string Contents = Bundle + "/Contents/";
    private static readonly string[] Libraries = ["libAvaloniaNative.dylib", "libHarfBuzzSharp.dylib", "libSkiaSharp.dylib"];

    internal static string MacArchitecture(string executable)
    {
        using var stream = File.OpenRead(executable);
        Span<byte> header = stackalloc byte[32];
        stream.ReadExactly(header);
        const uint intel = 0x01000007, arm = 0x0100000c;
        if (BinaryPrimitives.ReadUInt32LittleEndian(header) == 0xfeedfacf)
            return BinaryPrimitives.ReadUInt32LittleEndian(header[4..]) switch
            {
                intel => "Intel",
                arm => "ARM",
                _ => throw new InvalidDataException()
            };

        // Release universal binaries have two 20-byte fat_arch records.
        Require(BinaryPrimitives.ReadUInt64BigEndian(header) == 0xcafebabe00000002 &&
                (BinaryPrimitives.ReadUInt32BigEndian(header[8..]), BinaryPrimitives.ReadUInt32BigEndian(header[28..]))
                is (intel, arm) or (arm, intel));
        return "Universal";
    }

    private static string InstalledBundle(string executable)
    {
        var macOS = Directory.GetParent(executable)!;
        var contents = macOS.Parent!;
        var bundle = contents.Parent!;
        Require(macOS.Name == "MacOS" && contents.Name == "Contents" && bundle.Extension == ".app");
        foreach (var dir in new[] { macOS, contents, bundle }) CheckPath(dir.FullName, directory: true);
        CheckInfo(bundle.FullName, null);
        return bundle.FullName;
    }

    // Refuse to remove unrelated files someone placed inside the application itself.
    private static void CheckBundleContents(string installed, string replacement)
    {
        foreach (var entry in new DirectoryInfo(installed).EnumerateFileSystemInfos())
        {
            string next = Path.Combine(replacement, entry.Name);
            if (entry is DirectoryInfo)
            {
                Require(entry.LinkTarget == null && Directory.Exists(next));
                CheckBundleContents(entry.FullName, next);
            }
            else if (entry.Name != ".DS_Store")
                Require(File.Exists(next) && entry.LinkTarget == new FileInfo(next).LinkTarget);
        }
    }

    private static void CheckInfo(string bundle, string? version)
    {
        string info = Path.Combine(bundle, "Contents", "Info.plist");
        CheckPath(info, directory: false);
        using var file = File.OpenRead(info);
        using var xml = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null, IgnoreWhitespace = true, MaxCharactersInDocument = 65536 });
        var keys = XDocument.Load(xml).Root!.Element("dict")!.Elements("key")
            .ToDictionary(k => k.Value, k => (k.NextNode as XElement)?.Value);
        Require(keys["CFBundleIdentifier"] == "io.github.ace-tyl.dayscounter2" &&
                keys["CFBundleExecutable"] == AppName && keys["CFBundlePackageType"] == "APPL" &&
                (version == null || keys["DaysCounter2ReleaseVersion"] == version));
    }

    private static string ExtractBundle(ZipArchive zip, string stage, string version, string arch)
    {
        var files = new List<string>
        {
            "Info.plist", "MacOS/" + AppName, "_CodeSignature/CodeResources", "Resources/AppIcon.icns"
        };
        files.AddRange(Libraries.Select(lib => "Frameworks/" + lib));
        if (arch != "Intel") files.Add("Resources/Symbols/arm64/DaysCounter2.pdb");
        if (arch != "ARM") files.Add("Resources/Symbols/x86_64/DaysCounter2.pdb");
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in zip.Entries)
        {
            Require(names.Add(entry.FullName));
            if (entry.FullName.EndsWith('/'))
                Require(UnixType(entry) == 0x4000 && entry.Length == 0 &&
                        files.Any(f => (Contents + f).StartsWith(entry.FullName, StringComparison.Ordinal)));
        }
        Require(zip.Entries.Count(e => !e.FullName.EndsWith('/')) == files.Count + Libraries.Length);
        foreach (string name in files)
            Extract(zip, Contents + name, stage, executable: name == "MacOS/" + AppName);

        // Only our three fixed relative library links are valid. Create them last.
        foreach (string lib in Libraries)
        {
            string name = Contents + "MacOS/" + lib;
            string link = "../Frameworks/" + lib;
            var entry = zip.GetEntry(name) ?? throw new InvalidDataException(name);
            Require(UnixType(entry) == 0xa000 && entry.Length == link.Length);
            using var stream = entry.Open();
            byte[] bytes = new byte[link.Length];
            stream.ReadExactly(bytes);
            Require(stream.ReadByte() == -1 && Encoding.UTF8.GetString(bytes) == link);
            File.CreateSymbolicLink(Path.Combine(stage, name), link);
        }

        string bundle = Path.Combine(stage, Bundle);
        CheckInfo(bundle, version);
        Require(MacArchitecture(Path.Combine(stage, Contents, "MacOS", AppName)) == arch);
        using var verify = Process.Start(new ProcessStartInfo("/usr/bin/codesign")
        {
            UseShellExecute = false,
            ArgumentList = { "--verify", "--deep", "--strict", "--all-architectures", bundle }
        })!;
        verify.WaitForExit();
        Require(verify.ExitCode == 0);
        return bundle;
    }

    [DllImport("libSystem.B.dylib", EntryPoint = "renamex_np", SetLastError = true)]
    private static extern int RenameExchange(string first, string second, uint flags);

    private static void SwapBundles(string replacement, string installed)
    {
        // RENAME_SWAP commits both directory entries atomically, or leaves the installed app untouched.
        if (RenameExchange(replacement, installed, 2) != 0)
            throw new IOException("Cannot swap application bundles.", new Win32Exception(Marshal.GetLastPInvokeError()));
    }
}
