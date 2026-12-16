using System.Net;
using System.Text;
using System.Text.Json;
using DaysCounter2.Utils.Sync;

// No network. Simulate editor responses, including errors that must never
// turn into an empty (and thus writable) page.
internal sealed class ProviderChecks : HttpMessageHandler
{
    private readonly Queue<HttpResponseMessage> replies = new();
    private string url = "";
    private string form = "";

    private void Reply(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        replies.Enqueue(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, body.StartsWith('<') ? "text/html" : "text/plain")
        });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        url = request.RequestUri!.AbsoluteUri;
        form = request.Content == null ? "" : await request.Content.ReadAsStringAsync(ct);
        return replies.Dequeue();
    }

    private static void Check(bool condition)
    {
        if (!condition) throw new InvalidOperationException("Unexpected editor data or request.");
    }

    internal static async Task RunAsync()
    {
        var server = new ProviderChecks();
        using var client = new HttpClient(server);
        var note = new NoteMsSite(client);
        var jian = new JianSite(client);
        var rentry = new RentrySite(client);
        var path = new string('a', 32);
        var code = new string('p', 32);
        const string text = "DC2SYNC2.YWJjZA";
        var ct = CancellationToken.None;
        Task<SitePage> Read(ISyncSite site) => site.ReadAsync(path, code, ct);
        async Task Reject<T>(ISyncSite site) where T : Exception
        {
            try { await Read(site); }
            catch (T) { return; }
            throw new InvalidOperationException($"Expected {typeof(T).Name} from {site.GetType().Name}");
        }

        const string editor = """<title>note.ms</title><textarea class="content"> &amp; </textarea>""";
        server.Reply(editor);
        Check((await Read(note)).Text == " & ");
        server.Reply(editor + editor);
        await Reject<InvalidDataException>(note);
        server.Reply(editor, HttpStatusCode.Forbidden);
        await Reject<HttpRequestException>(note);

        string Board(string tabs) => $$"""
            <textarea id="editor">{{text}}</textarea><input id="editableLink" value="https://jian.la/{{path}}">
            <select id="retentionSelect"><option value="0" selected></option></select>
            <script>const csrfToken = "{{new string('a', 64)}}";
            const id = "{{path}}"; const isReadonly = false; const hasPassword = true;
            let pages = [{{tabs}}];</script>
            """;
        server.Reply(Board("""{"page_id":0}"""));
        Check((await Read(jian)).Text == text);
        server.Reply(Board("""{"page_id":0},{"page_id":1}"""));
        await Reject<SiteOccupiedException>(jian);
        server.Reply("<html>Verification</html>");
        await Reject<InvalidDataException>(jian);

        void Json(object response) => server.Reply(JsonSerializer.Serialize(response));
        Json(new { status = "404", content = $"Entry {path} does not exist" });
        var fresh = await Read(rentry);
        Check(fresh.Text == "" && server.url == $"https://rentry.co/api/fetch/{path}");
        Json(new { status = "200", url_short = path });
        await rentry.WriteAsync(path, code, fresh, text, ct);
        Check(server.url == "https://rentry.co/api/new" && server.form.Contains("url=" + path)
            && server.form.Contains("text=" + text) && server.form.Contains("edit_code=" + code));
        Json(new { status = "200", content = new { text } });
        var page = await Read(rentry);
        Check(page.Text == text);
        Json(new { status = "200" });
        await rentry.WriteAsync(path, code, page, "", ct);
        Check(server.url == $"https://rentry.co/api/delete/{path}" && server.form == "edit_code=" + code);
        Json(new { status = "404", content = "Unknown endpoint" });
        await Reject<InvalidDataException>(rentry);
        Json(new { status = "400", content = "Wrong edit code" });
        server.Reply($"<article>{text}</article>");
        await Reject<SitePasswordException>(rentry);
        Json(new { status = "429", captcha_url = "/verification" });
        await Reject<HttpRequestException>(rentry);
        Check(server.replies.Count == 0);
        Console.WriteLine("PASS editor parsing, occupied pages, verification, Rentry create and release");
    }
}
