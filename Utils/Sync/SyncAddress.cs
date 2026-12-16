using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Konscious.Security.Cryptography;

namespace DaysCounter2.Utils;

internal enum SyncStatus { Unknown, Syncing, Failed, Outdated, Latest }
internal enum SyncProblem { Occupied, Password, Unavailable }
internal sealed class SyncAddressException(SyncProblem reason) : Exception
{
    public SyncProblem Reason { get; } = reason;
}

internal sealed class SyncAddress
{
    public static readonly string[] Sites = ["Jian.la", "Rentry", "note.ms"];
    public required string Site { get; init; }
    public required string PageName { get; init; }
    public required byte[] Key { get; init; }
    [JsonIgnore] public SyncStatus Status { get; internal set; }
    internal bool Valid => Sites.Contains(Site) && ValidName(PageName) && Key?.Length == 32;

    private const string Prefix = "DC2SYNC2.";
    private const int MaxPayload = 16 * 1024 * 1024;
    private static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.EnumerateRunes().Count() >= 4;
    internal static bool ValidInput(string name, string password) =>
        ValidName(name) && !string.IsNullOrWhiteSpace(password) && password.EnumerateRunes().Count() >= 8;

    private static string Hex(byte[] bytes) => Convert.ToHexString(bytes, 0, 16).ToLowerInvariant();
    private static byte[] PageHash(string site, string name) =>
        SHA256.HashData(SHA256.HashData(Encoding.UTF8.GetBytes($"DaysCounter2/page/v2/{site}/{name}")));
    internal string Path => Hex(PageHash(Site, PageName));
    internal string SitePassword => Hex(HMACSHA256.HashData(Key, "DaysCounter2/site-login/v2"u8));
    public override string ToString() => $"{Site} | {PageName}";

    public static SyncAddress Create(string site, string name, string password)
    {
        if (!Sites.Contains(site) || !ValidInput(name, password))
            throw new ArgumentException();
        return new SyncAddress { Site = site, PageName = name, Key = DeriveKey(site, name, password) };
    }

    internal bool MatchesPassword(string password)
    {
        if (!ValidInput(PageName, password)) return false;
        byte[] candidate = DeriveKey(Site, PageName, password);
        try { return CryptographicOperations.FixedTimeEquals(candidate, Key); }
        finally { CryptographicOperations.ZeroMemory(candidate); }
    }

    private static byte[] DeriveKey(string site, string name, string password)
    {
        // Stable per-page salt: a new device must compute the site's separate password
        // before it can read the first byte from a protected page.
        byte[] input = Encoding.UTF8.GetBytes(password);
        try
        {
            using var derive = new Argon2id(input)
            {
                Salt = SHA256.HashData(PageHash(site, name)), MemorySize = 65536, Iterations = 3, DegreeOfParallelism = 4
            };
            return derive.GetBytes(32);
        }
        finally { CryptographicOperations.ZeroMemory(input); }
    }

    private AesGcm Cipher()
    {
        byte[] key = HMACSHA256.HashData(Key, "DaysCounter2/event-snapshot/v2"u8);
        try { return new AesGcm(key, 16); }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    public string Encode(EventSnapshot snapshot)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes<EventSnapshot>(snapshot, EventFile.Json);
        if (json.Length > MaxPayload) throw new InvalidDataException("Snapshot too large.");
        using var buffer = new MemoryStream();
        using (var stream = new BrotliStream(buffer, CompressionLevel.Optimal, true))
            stream.Write(json);
        if (buffer.Length + 28 > (4 * 1024 * 1024 - Prefix.Length) * 3 / 4)
            throw new InvalidDataException("Encoded page too large.");
        var payload = new byte[28 + buffer.Length];
        RandomNumberGenerator.Fill(payload.AsSpan(0, 12));
        using var aes = Cipher();
        aes.Encrypt(payload.AsSpan(0, 12), buffer.GetBuffer().AsSpan(0, (int)buffer.Length), payload.AsSpan(28),
            payload.AsSpan(12, 16), PageHash(Site, PageName));
        return Prefix + Convert.ToBase64String(payload).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public EventSnapshot Decode(string text)
    {
        if (!text.StartsWith(Prefix, StringComparison.Ordinal) || text.Length > 4 * 1024 * 1024)
            throw new SyncAddressException(SyncProblem.Occupied);
        string content = text[Prefix.Length..];
        if (content.Length < 39 || content.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
            throw new SyncAddressException(SyncProblem.Occupied);
        try
        {
            byte[] payload = Convert.FromBase64String(content.Replace('-', '+').Replace('_', '/').PadRight((content.Length + 3) / 4 * 4, '='));
            byte[] plain = new byte[payload.Length - 28];
            using var aes = Cipher();
            aes.Decrypt(payload.AsSpan(0, 12), payload.AsSpan(28), payload.AsSpan(12, 16), plain, PageHash(Site, PageName));
            using var stream = new BrotliStream(new MemoryStream(plain), CompressionMode.Decompress);
            using var decoded = new MemoryStream();
            byte[] chunk = new byte[8192];
            int n;
            while ((n = stream.Read(chunk)) > 0)
            {
                if (decoded.Length + n > MaxPayload) throw new InvalidDataException();
                decoded.Write(chunk, 0, n);
            }
            decoded.Position = 0;
            var snapshot = JsonSerializer.Deserialize<EventSnapshot>(decoded, EventFile.Json) ?? throw new InvalidDataException();
            EventFile.Validate(snapshot);
            return snapshot;
        }
        catch (AuthenticationTagMismatchException) { throw new SyncAddressException(SyncProblem.Password); }
        catch (Exception ex) when (ex is FormatException or JsonException or InvalidOperationException or InvalidDataException)
        { throw new SyncAddressException(SyncProblem.Occupied); }
    }
}
