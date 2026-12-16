using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DaysCounter2.Utils.Sync;

// https://github.com/radude/rentry/blob/master/src/rentry_client/client.py
// Fetch with the derived edit code. This returns the original text, without
// Markdown rendering, and does not require a separate raw-access credential.
internal sealed class RentrySite(HttpClient http) : ISyncSite
{
    private const string Root = "https://rentry.co/";

    public async Task<SitePage> ReadAsync(string path, string password, CancellationToken ct)
    {
        string slug = Uri.EscapeDataString(path);
        using var result = await PostAsync("fetch/" + slug, new() { ["edit_code"] = password }, ct).ConfigureAwait(false);
        var response = result.RootElement;
        var status = response.GetProperty("status").ToString();
        if (status == "429" || response.TryGetProperty("captcha_url", out _))
            throw new HttpRequestException("Rentry requires verification.");
        // The API sends its own status in the JSON body (also with HTTP 200
        // and text/plain). Do not confuse a generic 404 with an unclaimed name.
        if (status == "404" && response.TryGetProperty("content", out var missing)
            && missing.ToString() == $"Entry {path} does not exist")
            return new SitePage("");
        if (status == "400")
        {
            // Distinguish a name collision from a DC2 page locked with another
            // password. Never consider an error document an empty, writable page.
            string html = await EditorRequest.SendAsync(http, new Uri(Root + slug), ct).ConfigureAwait(false);
            int start = html.IndexOf("<article>", StringComparison.Ordinal);
            int end = html.IndexOf("</article>", StringComparison.Ordinal);
            if (start >= 0 && end > start)
            {
                if (html[start..end].Contains("DC2SYNC2.", StringComparison.Ordinal))
                    throw new SitePasswordException();
                throw new SiteOccupiedException();
            }
        }
        if (status != "200" || !response.TryGetProperty("content", out var entry)
            || entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("text", out var body)
            || body.ValueKind != JsonValueKind.String
            || (entry.TryGetProperty("url_short", out var page) && page.ToString() != path))
            throw new InvalidDataException("Unexpected Rentry response.");
        string text = body.GetString()!;
        if (text.Length == 0)
            throw new SiteOccupiedException();
        return new SitePage(text);
    }

    public async Task WriteAsync(string path, string password, SitePage previous, string text, CancellationToken ct)
    {
        if (text.Length > 200_000)
            throw new InvalidDataException("Rentry page too large.");
        if (previous.Text.Length == 0 && text.Length == 0)
            return;

        var form = new Dictionary<string, string> { ["edit_code"] = password };
        string slug = Uri.EscapeDataString(path);
        string operation = "delete/" + slug;
        if (text.Length != 0)
        {
            form["text"] = text;
            if (previous.Text.Length == 0)
            {
                operation = "new";
                form["url"] = path;
            }
            else
            {
                operation = "edit/" + slug;
                form["update_mode"] = "upsert"; // retain existing page preferences
            }
        }

        using var result = await PostAsync(operation, form, ct).ConfigureAwait(false);
        if (result.RootElement.GetProperty("status").ToString() != "200"
            || (result.RootElement.TryGetProperty("url_short", out var created) && created.ToString() != path))
            throw new InvalidDataException("Rentry rejected the update.");
    }

    private async Task<JsonDocument> PostAsync(string operation, Dictionary<string, string> fields, CancellationToken ct)
    {
        using var body = new FormUrlEncodedContent(fields);
        using var response = await http.PostAsync(Root + "api/" + operation, body, ct).ConfigureAwait(false);
        if (response.Headers.Contains("cf-mitigated")
            || response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.NotFound or HttpStatusCode.BadRequest))
            throw new HttpRequestException("Rentry unavailable.", null, response.StatusCode);

        try
        {
            var result = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));
            if (result.RootElement.ValueKind == JsonValueKind.Object
                && result.RootElement.TryGetProperty("status", out var status)
                && (response.IsSuccessStatusCode || status.ToString() == ((int)response.StatusCode).ToString()))
                return result;
            result.Dispose();
            throw new InvalidDataException("Invalid Rentry status.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("Expected a Rentry API response.", e);
        }
    }
}
