using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DaysCounter2.Utils.Sync;

internal sealed class NoteMsSite(HttpClient http) : ISyncSite
{
    private static Uri Address(string path) => new("https://note.ms/" + Uri.EscapeDataString(path));

    public async Task<SitePage> ReadAsync(string path, string password, CancellationToken ct)
    {
        string html = await EditorRequest.SendAsync(http, Address(path), ct).ConfigureAwait(false);
        if (!html.Contains("note.ms", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unexpected note.ms page.");
        return new SitePage(EditorRequest.TextArea(html, "class=\"content\""));
    }

    public async Task WriteAsync(string path, string password, SitePage previous, string text, CancellationToken ct)
    {
        // note.ms has no account/password support or conditional writes.
        // Use the same form encoding as the site's editor. An empty t clears it.
        using var form = new StringContent("&t=" + Uri.EscapeDataString(text), Encoding.UTF8,
            "application/x-www-form-urlencoded");
        await EditorRequest.SendAsync(http, Address(path), ct, form, ajax: true).ConfigureAwait(false);
    }
}
