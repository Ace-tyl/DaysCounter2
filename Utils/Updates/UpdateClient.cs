using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DaysCounter2.Utils.Updates;

// An unrecognized or incomplete release can still be opened manually in the browser.
internal sealed record UpdateRelease(string Version, string ReleaseUrl, string AssetName,
    Uri? DownloadUrl = null, long Size = 0, string Sha256 = "");

internal sealed class UpdateClient
{
    private const string Repository = "Ace-tyl/DaysCounter2";
    internal const string Releases = "https://github.com/" + Repository + "/releases";
    private const string Latest = "https://api.github.com/repos/" + Repository + "/releases/latest";
    private const long MaxPackage = 256 * 1024 * 1024;
    internal static string CurrentVersion { get; } = typeof(UpdateClient).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    private static readonly HttpClient GitHub = new(new HttpClientHandler
    {
        AllowAutoRedirect = false, UseCookies = false
    }) { Timeout = Timeout.InfiniteTimeSpan };
    private readonly HttpClient client;
    private readonly string directory;
    private readonly string? platform;

    internal UpdateClient(string directory, string? platform = null, HttpClient? client = null)
    {
        this.directory = directory;
        this.platform = OperatingSystem.IsAndroid() ? "Android" : platform;
        this.client = client ?? GitHub;
    }

    internal async Task<UpdateRelease?> CheckAsync(CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var response = await GetAsync(new Uri(Latest), timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(1024 * 1024).WaitAsync(timeout.Token).ConfigureAwait(false);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(timeout.Token).ConfigureAwait(false));
        return ParseRelease(json.RootElement, CurrentVersion, platform);
    }

    internal static UpdateRelease? ParseRelease(JsonElement root, string currentVersion, string? platform)
    {
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()) return null;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        var version = tag.StartsWith('v') ? tag[1..] : tag;
        if (!Version.TryParse(version, out var newer) || newer.Revision < 0 || newer.ToString() != version)
            throw new InvalidDataException("Invalid release version.");
        if (newer <= Version.Parse(currentVersion)) return null;

        var ext = platform == "Android" ? "apk" : "zip";
        var name = $"DaysCounter2-{platform}-v{version}.{ext}";
        var release = new UpdateRelease(version, $"{Releases}/tag/{tag}", name);
        if (platform == null || !root.TryGetProperty("assets", out var assets) ||
            assets.ValueKind != JsonValueKind.Array) return release;
        var url = $"{Releases}/download/{tag}/{name}";
        foreach (var asset in assets.EnumerateArray())
        {
            if (asset.ValueKind != JsonValueKind.Object || Field(asset, "name") != name ||
                Field(asset, "state") != "uploaded" || Field(asset, "browser_download_url") != url ||
                !asset.TryGetProperty("size", out var length) || length.ValueKind != JsonValueKind.Number ||
                !length.TryGetInt64(out long size) || size is <= 0 or > MaxPackage ||
                Field(asset, "digest") is not string hash ||
                !hash.StartsWith("sha256:", StringComparison.Ordinal) || hash.Length != 71 ||
                !IsHex(hash.AsSpan(7))) continue;
            return release with { DownloadUrl = new Uri(url), Size = size, Sha256 = hash[7..] };
        }
        return release;

        static string? Field(JsonElement asset, string key) =>
            asset.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() : null;
    }

    private static bool IsHex(ReadOnlySpan<char> value)
    {
        foreach (var c in value) if (!char.IsAsciiHexDigit(c)) return false;
        return true;
    }

    private async Task<HttpResponseMessage> GetAsync(Uri uri, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd("DaysCounter2/" + CurrentVersion);
        return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> OpenAssetAsync(Uri uri, CancellationToken token)
    {
        for (int i = 0; i < 5; ++i)
        {
            if (uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
                uri.Host is not ("github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                throw new InvalidDataException("Unexpected release host.");
            var response = await GetAsync(uri, token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.OK) return response;
            using (response)
            {
                if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308) ||
                    response.Headers.Location is not Uri location)
                    throw new HttpRequestException("Cannot download the release.", null, response.StatusCode);
                uri = new Uri(uri, location);
            }
        }
        throw new InvalidDataException("Too many redirects.");
    }

    internal async Task<string> DownloadAsync(UpdateRelease release, CancellationToken token)
    {
        if (release.DownloadUrl == null) throw new InvalidDataException("No verified package.");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, release.AssetName);
        if (await VerifyAsync(release, path, token).ConfigureAwait(false)) return path;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));
        var ct = timeout.Token;
        using var response = await OpenAssetAsync(release.DownloadUrl, ct).ConfigureAwait(false);
        if (response.Content.Headers.ContentLength is long size && size != release.Size)
            throw new InvalidDataException("Unexpected package size.");
        await using var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            {
                byte[] buffer = new byte[65536];
                long remaining = release.Size;
                int n;
                while ((n = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) != 0)
                {
                    if ((remaining -= n) < 0) throw new InvalidDataException("Oversized download.");
                    await file.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                }
            }
            if (!await VerifyAsync(release, temp, ct).ConfigureAwait(false))
                throw new InvalidDataException("Failed SHA-256 verification.");
            ct.ThrowIfCancellationRequested();
            File.Move(temp, path, true);
            return path;
        }
        finally
        {
            try { File.Delete(temp); } catch (IOException) { }
        }
    }

    internal async Task<bool> VerifyAsync(UpdateRelease release, string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (release.DownloadUrl == null || !File.Exists(path)) return false;
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
        if (file.Length != release.Size) return false;
        var actual = await SHA256.HashDataAsync(file, token).ConfigureAwait(false);
        return Convert.ToHexString(actual).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase);
    }
}
