using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using DaysCounter2.Utils.Updates;

// Only replies queued by the test are reachable, including redirects.
internal sealed class UpdateChecks : HttpMessageHandler
{
    private const string Version = "2.4.0.20261217";
    private const string Releases = "https://github.com/Ace-tyl/DaysCounter2/releases";
    private readonly Queue<(string Url, HttpResponseMessage Response)> replies = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var next = replies.Dequeue();
        Check(request.Method == HttpMethod.Get && request.RequestUri!.AbsoluteUri == next.Url);
        Check(request.Headers.UserAgent.Count > 0);
        return Task.FromResult(next.Response);
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? message = null)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    internal static async Task RunAsync(string scratch)
    {
        var bytes = new byte[150_000];
        new Random(42).NextBytes(bytes);
        string hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var manifest = CheckManifest(bytes.Length, hash);

        using var server = new UpdateChecks();
        using var http = new HttpClient(server);
        string folder = Path.Combine(scratch, "updates");
        var client = new UpdateClient(folder, "Windows", http);
        server.replies.Enqueue(("https://api.github.com/repos/Ace-tyl/DaysCounter2/releases/latest",
            new HttpResponseMessage { Content = new StringContent(manifest.GetRawText()) }));
        var release = await client.CheckAsync(default) ?? throw new Exception("Missing update");
        string url = $"{Releases}/download/{Version}/DaysCounter2-Windows-v{Version}.zip";
        Check(release.DownloadUrl?.AbsoluteUri == url);

        void Redirect(string target) => server.replies.Enqueue((url,
            new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri(target) } }));
        void Stream(byte[] data, CancellationTokenSource? cancel = null, string? target = null) =>
            server.replies.Enqueue((target ?? url, new HttpResponseMessage
            {
                Content = new StreamContent(new PackageStream(data, cancel))
            }));
        async Task Reject<T>(CancellationToken ct = default) where T : Exception
        {
            try { await client.DownloadAsync(release, ct); }
            catch (T)
            {
                Check(server.replies.Count == 0);
                Check(!Directory.EnumerateFiles(folder).Any()); // No installer or partial file.
                return;
            }
            throw new InvalidOperationException($"Expected {typeof(T).Name} during download");
        }

        foreach (var target in new[] { "https://github.com.example.org/file", "http://github.com/file",
                     "https://github.com:444/file", "https://user@github.com/file" })
        {
            Redirect(target);
            await Reject<InvalidDataException>();
        }
        server.replies.Enqueue((url, new HttpResponseMessage(HttpStatusCode.Forbidden)));
        await Reject<HttpRequestException>();
        server.replies.Enqueue((url, new HttpResponseMessage { Content = new ByteArrayContent([0]) }));
        await Reject<InvalidDataException>(); // Incorrect Content-Length.
        Stream(bytes[..^1]);
        await Reject<InvalidDataException>();
        Stream([.. bytes, 0]);
        await Reject<InvalidDataException>();
        var corrupt = bytes.ToArray();
        corrupt[^1] ^= 1;
        Stream(corrupt);
        await Reject<InvalidDataException>();
        using var cancel = new CancellationTokenSource();
        Stream(bytes, cancel);
        await Reject<OperationCanceledException>(cancel.Token);
        Check(cancel.IsCancellationRequested);

        const string cdn = "https://release-assets.githubusercontent.com/asset?signature=test";
        Redirect(cdn);
        Stream(bytes, target: cdn);
        var path = await client.DownloadAsync(release, default);
        Check(path == Path.Combine(folder, release.AssetName) && File.ReadAllBytes(path).SequenceEqual(bytes));
        Check(server.replies.Count == 0 && Directory.GetFiles(folder).Single() == path);
        Check(await client.DownloadAsync(release, default) == path); // No request for a valid cached file.
        File.WriteAllBytes(path, corrupt);
        Check(!await client.VerifyAsync(release, path, default));
        Stream(bytes);
        Check(await client.DownloadAsync(release, default) == path);
        Check(server.replies.Count == 0 && File.ReadAllBytes(path).SequenceEqual(bytes));
        Console.WriteLine("PASS update selection, trusted redirects, download integrity, cancellation and cache");
    }

    private static JsonElement CheckManifest(int size, string hash)
    {
        const string previous = "2.3.1.20261332"; // The fourth field is not a date or a standalone version.
        string[] platforms = ["Windows", "Linux", "macOS-Intel", "macOS-ARM", "macOS-Universal", "Android"];
        var assets = platforms.Select(platform => $"DaysCounter2-{platform}-v{Version}." +
            (platform == "Android" ? "apk" : "zip")).Select(name => new
        {
            name, state = "uploaded", size, digest = "sha256:" + hash,
            browser_download_url = $"{Releases}/download/{Version}/{name}"
        }).ToArray();
        JsonElement Manifest(object[]? packages = null, bool draft = false, bool prerelease = false,
            string tag_name = Version) => JsonSerializer.SerializeToElement(new
            {
                tag_name, draft, prerelease, assets = packages ?? assets
            });
        UpdateRelease? Parse(JsonElement json, string? platform = "Windows", string current = previous) =>
            UpdateClient.ParseRelease(json, current, platform);

        var manifest = Manifest();
        Check(Parse(manifest, current: Version) == null && Parse(manifest, current: "2.4.1.20261218") == null);
        Check(Parse(Manifest(draft: true)) == null && Parse(Manifest(prerelease: true)) == null);
        foreach (var (platform, asset) in platforms.Zip(assets))
        {
            var update = Parse(manifest, platform);
            Check(update == new UpdateRelease(Version, $"{Releases}/tag/{Version}", asset.name,
                new Uri(asset.browser_download_url), size, hash));
        }

        var first = assets[0];
        var prefixed = first with { browser_download_url = $"{Releases}/download/v{Version}/{first.name}" };
        Check(Parse(Manifest([prefixed], tag_name: "v" + Version))?.DownloadUrl?.AbsoluteUri ==
              prefixed.browser_download_url);
        Check(Parse(manifest, null) is { DownloadUrl: null });
        Check(Parse(Manifest([])) is { DownloadUrl: null });
        object[] unsafeAssets =
        [
            new { first.name },
            new { first.name, first.state, first.size, first.browser_download_url, digest = 1 },
            new { first.name, first.state, first.size, first.browser_download_url },
            first with { digest = "sha256:" + new string('z', 64) },
            first with { digest = "sha512:" + hash },
            first with { state = "starter" },
            first with { size = 0 },
            first with { size = int.MaxValue },
            first with { browser_download_url = "https://example.org/" + first.name }
        ];
        foreach (var asset in unsafeAssets)
            Check(Parse(Manifest([asset])) is { DownloadUrl: null, ReleaseUrl: Releases + "/tag/" + Version });
        Check(Parse(Manifest([.. unsafeAssets, first]))?.DownloadUrl?.AbsoluteUri == first.browser_download_url);
        return manifest;
    }

    // Model a chunked response with no Content-Length. Cancel only after a chunk was written.
    private sealed class PackageStream(byte[] bytes, CancellationTokenSource? cancel) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (Position != 0) cancel?.Cancel();
            return base.ReadAsync(buffer, ct);
        }
    }
}
