using System;
using System.Threading;
using System.Threading.Tasks;

namespace DaysCounter2.Utils.Sync;

// Only return an empty string for a verified empty page. Never convert a failed request
// into an empty page, since that would allow the next write to overwrite unknown data.
internal interface ISyncSite
{
    Task<SitePage> ReadAsync(string path, string password, CancellationToken ct);
    Task WriteAsync(string path, string password, SitePage previous, string text, CancellationToken ct);
}

internal sealed record SitePage(string Text, string? Token = null);
internal sealed class SitePasswordException : Exception { }
internal sealed class SiteOccupiedException : Exception { }
