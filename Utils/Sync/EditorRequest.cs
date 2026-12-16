using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace DaysCounter2.Utils.Sync;

// Some providers return an HTML editor on GET. A successful response alone
// doesn't establish that a page is empty, or that an update was accepted.
internal static class EditorRequest
{
    internal static async Task<string> SendAsync(HttpClient http, Uri url, CancellationToken ct,
        HttpContent? form = null, bool ajax = false, bool login = false)
    {
        using var request = new HttpRequestMessage(form == null ? HttpMethod.Get : HttpMethod.Post, url)
        {
            Version = http.DefaultRequestVersion,
            VersionPolicy = http.DefaultVersionPolicy,
            Content = form
        };
        if (form == null || ajax)
            request.Headers.Accept.ParseAdd("text/html, application/xhtml+xml");
        if (form != null)
            request.Headers.Referrer = new Uri(url.GetLeftPart(UriPartial.Path));
        if (ajax)
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");

        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        if (response.Headers.Contains("cf-mitigated"))
            throw new HttpRequestException("The editor requires verification.", null, response.StatusCode);
        // After a Jian.la login reload the original URL ourselves. Never send
        // the password, or follow a Location header, to another endpoint.
        if (login && response.StatusCode is HttpStatusCode.Found or HttpStatusCode.SeeOther)
            return "";
        if (login && response.StatusCode == HttpStatusCode.Unauthorized)
            throw new SitePasswordException();
        if (response.StatusCode != HttpStatusCode.OK)
            throw new HttpRequestException("Editor unavailable.", null, response.StatusCode);
        if (form == null && response.Content.Headers.ContentType?.MediaType != "text/html")
            throw new InvalidDataException("Unexpected editor response.");
        return await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
    }

    internal static string TextArea(string html, string requiredAttribute)
    {
        const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        int start = html.IndexOf("<textarea", comparison);
        int end = html.IndexOf("</textarea>", comparison);
        if (start < 0 || end <= start || start != html.LastIndexOf("<textarea", comparison)
            || end != html.LastIndexOf("</textarea>", comparison))
            throw new InvalidDataException("Missing or ambiguous editor.");
        int body = html.IndexOf('>', start);
        if (body < start || body >= end || !html[start..body].Contains(requiredAttribute, comparison))
            throw new InvalidDataException("Unrecognized editor.");
        // Keep whitespace, since even a non-DC2 note containing only spaces
        // belongs to someone else.
        return WebUtility.HtmlDecode(html[(body + 1)..end]);
    }
}
