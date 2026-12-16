using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DaysCounter2.Utils.Sync;

internal sealed class JianSite(HttpClient http) : ISyncSite
{
    private sealed record Board(string Csrf, bool HasPassword, bool Permanent);
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);
    private static Uri Address(string path) => new("https://jian.la/" + Uri.EscapeDataString(path));

    public async Task<SitePage> ReadAsync(string path, string password, CancellationToken ct)
    {
        var address = Address(path);
        string html = await EditorRequest.SendAsync(http, address, ct).ConfigureAwait(false);
        if (!html.Contains("<textarea", StringComparison.OrdinalIgnoreCase))
        {
            using var login = LoginForm(html, password);
            await EditorRequest.SendAsync(http, address, ct, login, login: true).ConfigureAwait(false);
            html = await EditorRequest.SendAsync(http, address, ct).ConfigureAwait(false);
            if (!html.Contains("<textarea", StringComparison.OrdinalIgnoreCase)
                && Regex.IsMatch(html, "type\\s*=\\s*[\"']password[\"']", RegexOptions.IgnoreCase, MatchTimeout))
                throw new SitePasswordException();
        }

        string text = EditorRequest.TextArea(html, "id=\"editor\"");
        int script = html.LastIndexOf("const csrfToken =", StringComparison.Ordinal);
        if (script < 0 || !html.Contains($"id=\"editableLink\" value=\"{address}\""))
            throw new InvalidDataException("Unexpected Jian.la clipboard.");
        string settings = html[script..];
        if (!settings.Contains($"const id = \"{path}\";") || !settings.Contains("const isReadonly = false;"))
            throw new InvalidDataException("Clipboard is not editable.");

        // Password and retention affect every tab. Never claim or clear a
        // clipboard with additional tabs, even if the visible tab is empty.
        var pages = Regex.Match(settings, @"let pages = (\[.*\]);", RegexOptions.None, MatchTimeout);
        if (!pages.Success)
            throw new InvalidDataException("Missing clipboard tabs.");
        using var tabs = Parse(pages.Groups[1].Value);
        var list = tabs.RootElement;
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() != 1
            || list[0].ValueKind != JsonValueKind.Object || !list[0].TryGetProperty("page_id", out var id) || id.GetRawText() != "0"
            || (list[0].TryGetProperty("title", out var title) && title.ToString().Length != 0))
            throw new SiteOccupiedException();

        var csrf = Regex.Match(settings, "const csrfToken = \"([a-f0-9]{64})\";", RegexOptions.None, MatchTimeout);
        bool locked = settings.Contains("const hasPassword = true;");
        if (!csrf.Success || (!locked && !settings.Contains("const hasPassword = false;"))
            || !html.Contains("id=\"retentionSelect\"") || !html.Contains("<option value=\"0\""))
            throw new InvalidDataException("Unrecognized clipboard settings.");
        var board = new Board(csrf.Groups[1].Value, locked, html.Contains("<option value=\"0\" selected"));
        return new SitePage(text, JsonSerializer.Serialize(board));
    }

    public async Task WriteAsync(string path, string password, SitePage previous, string text, CancellationToken ct)
    {
        if (Encoding.UTF8.GetByteCount(text) > 200_000)
            throw new InvalidDataException("Clipboard size limit exceeded.");
        var board = State(previous);
        if (text.Length == 0)
        {
            // Site-level deletion releases the name and password. Only a
            // single-tab clipboard authenticated by the caller is eligible.
            if (previous.Text.Length != 0)
                ExpectSuccess(await PostAsync(path, board, "delete_clipboard", new() { ["confirm_id"] = path }, ct).ConfigureAwait(false));
            return;
        }

        // Configure site protection only on save, never when inspecting a
        // candidate address. This is a site-specific derived secret.
        if (!board.HasPassword)
        {
            ExpectSuccess(await PostAsync(path, board, "", new()
            {
                ["password"] = password, ["password_old"] = "", ["ajax"] = "1"
            }, ct).ConfigureAwait(false));
            var secured = await ReadAsync(path, password, ct).ConfigureAwait(false);
            board = State(secured);
            if (!board.HasPassword || secured.Text != previous.Text)
                throw new InvalidDataException("Clipboard changed during setup.");
        }
        if (!board.Permanent)
        {
            ExpectOk(await PostAsync(path, board, "set_retention", new() { ["retention"] = "0" }, ct).ConfigureAwait(false));
        }
        ExpectOk(await PostAsync(path, board, "save", new()
        {
            ["page_id"] = "0", ["content"] = text
        }, ct).ConfigureAwait(false));
    }

    private static Board State(SitePage previous) =>
        JsonSerializer.Deserialize<Board>(previous.Token ?? "null") ?? throw new InvalidDataException("Missing clipboard state.");

    private async Task<string> PostAsync(string path, Board board, string action,
        Dictionary<string, string> fields, CancellationToken ct)
    {
        string query = "?id=" + Uri.EscapeDataString(path);
        if (action.Length != 0)
            query += "&action=" + action;
        fields["csrf_token"] = board.Csrf;
        using var body = new FormUrlEncodedContent(fields);
        return await EditorRequest.SendAsync(http, new Uri(Address(path), query), ct, body).ConfigureAwait(false);
    }

    // Use the website's own password form fields, including hidden inputs.
    // Do not execute scripts or forward the secret to a form-supplied URL.
    private static FormUrlEncodedContent LoginForm(string html, string password)
    {
        if (!html.Contains("jian.la", StringComparison.OrdinalIgnoreCase)
            || html.Contains("id=\"pwdForm\"") || html.Contains("id=\"retentionSelect\""))
            throw new InvalidDataException("Unexpected login page.");
        const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;
        foreach (Match form in Regex.Matches(html, "<form\\b[^>]*>.*?</form>", options, MatchTimeout))
        {
            var fields = new Dictionary<string, string>();
            string? passwordField = null;
            foreach (Match input in Regex.Matches(form.Value, "<input\\b[^>]+>", options, MatchTimeout))
            {
                string Attribute(string name) => WebUtility.HtmlDecode(
                    Regex.Match(input.Value, "\\s" + name + "\\s*=\\s*[\"']([^\"']*)[\"']", options, MatchTimeout).Groups[1].Value);
                string field = Attribute("name");
                if (field.Length == 0)
                    continue;
                switch (Attribute("type").ToLowerInvariant())
                {
                    case "hidden": fields[field] = Attribute("value"); break;
                    case "password" when passwordField == null: passwordField = field; break;
                    case "password": throw new InvalidDataException("Ambiguous password form.");
                }
            }
            if (passwordField != null && fields.ContainsKey("csrf_token"))
            {
                fields[passwordField] = password;
                return new FormUrlEncodedContent(fields);
            }
        }
        throw new InvalidDataException("No clipboard login form.");
    }

    private static void ExpectOk(string content)
    {
        if (content.Trim() != "OK")
            throw new InvalidDataException("Jian.la did not acknowledge the update.");
    }

    private static JsonDocument Parse(string json)
    {
        try { return JsonDocument.Parse(json); }
        catch (JsonException error) { throw new InvalidDataException("Invalid clipboard response.", error); }
    }

    private static void ExpectSuccess(string content)
    {
        using var result = Parse(content);
        if (result.RootElement.ValueKind != JsonValueKind.Object
            || !result.RootElement.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True)
            throw new InvalidDataException("Jian.la did not acknowledge the update.");
    }
}
