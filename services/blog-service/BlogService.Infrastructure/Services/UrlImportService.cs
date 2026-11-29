// File: BlogService.Infrastructure/Services/UrlImportService.cs
// layer:    Infrastructure / Services
// purpose:  SSRF-safe URL fetching for post import (S36).
//           https-only, DNS-resolved public-IP check, redirect cap, size cap,
//           timeout — blocks loopback/private/link-local/metadata targets.

using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace BlogService.Infrastructure.Services;

public sealed record UrlFetchResult(bool Success, string? Html, string? Error);

public sealed class UrlImportService
{
    public const int MaxBytes = 2 * 1024 * 1024;       // 2 MB page cap
    public const int MaxRedirects = 3;
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private static readonly Regex TitleRe = new(
        @"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex ScriptStyleRe = new(
        @"<(script|style)[^>]*>.*?</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex TagRe = new(@"<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex H1Re = new(
        @"<h1[^>]*>(.*?)</h1>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private readonly IHttpClientFactory _httpFactory;

    public UrlImportService(IHttpClientFactory httpFactory) => _httpFactory = httpFactory;

    /// <summary>Fetch a URL and return sanitized HTML + extracted title.</summary>
    public async Task<UrlFetchResult> FetchAsync(string url, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return new UrlFetchResult(false, null, "invalid_url");
        }
        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            return new UrlFetchResult(false, null, "https_required");
        }
        if (!await IsPublicHostAsync(uri.Host, ct))
        {
            return new UrlFetchResult(false, null, "blocked_host");
        }

        var client = _httpFactory.CreateClient("url-import");
        client.Timeout = Timeout;
        client.MaxResponseContentBufferSize = MaxBytes;

        try
        {
            var current = uri;
            HttpResponseMessage? response = null;
            for (var hop = 0; hop <= MaxRedirects; hop++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, current);
                request.Headers.UserAgent.ParseAdd("BlogImportBot/1.0 (+https://blog)");
                request.Headers.Accept.ParseAdd("text/html,application/xhtml+xml");
                response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

                if (response.StatusCode is HttpStatusCode.MovedPermanently
                    or HttpStatusCode.Found or HttpStatusCode.SeeOther
                    or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
                {
                    var location = response.Headers.Location;
                    response.Dispose();
                    if (location is null || hop == MaxRedirects) break;
                    var next = location.IsAbsoluteUri ? location : new Uri(current, location);
                    if (next.Scheme != Uri.UriSchemeHttps || !await IsPublicHostAsync(next.Host, ct))
                    {
                        return new UrlFetchResult(false, null, "blocked_redirect");
                    }
                    current = next;
                    continue;
                }
                break;
            }

            if (response is null || !response.IsSuccessStatusCode)
            {
                return new UrlFetchResult(false, null, "fetch_failed");
            }
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "";
            if (!contentType.Contains("html", StringComparison.OrdinalIgnoreCase)
                && !contentType.Contains("text", StringComparison.OrdinalIgnoreCase))
            {
                return new UrlFetchResult(false, null, "unsupported_content_type");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var buffer = new byte[MaxBytes + 1];
            var total = 0;
            int read;
            while (total <= MaxBytes && (read = await stream.ReadAsync(buffer.AsMemory(total, MaxBytes + 1 - total), ct)) > 0)
            {
                total += read;
            }
            if (total > MaxBytes) return new UrlFetchResult(false, null, "too_large");

            var html = Encoding.UTF8.GetString(buffer, 0, total);
            return new UrlFetchResult(true, html, null);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new UrlFetchResult(false, null, "timeout");
        }
        catch (HttpRequestException)
        {
            return new UrlFetchResult(false, null, "fetch_failed");
        }
    }

    /// <summary>Extract <title> or first <h1> as the post title.</summary>
    public static string? ExtractTitle(string html)
    {
        var m = TitleRe.Match(html);
        if (m.Success)
        {
            var t = StripTags(m.Groups[1].Value).Trim();
            if (t.Length > 0) return t.Length > 200 ? t[..200] : t;
        }
        var h = H1Re.Match(html);
        if (h.Success)
        {
            var t = StripTags(h.Groups[1].Value).Trim();
            if (t.Length > 0) return t.Length > 200 ? t[..200] : t;
        }
        return null;
    }

    /// <summary>Strip script/style/tags → plain text for excerpt/body fallback.</summary>
    public static string ToPlainText(string html)
    {
        var noScripts = ScriptStyleRe.Replace(html, " ");
        var text = StripTags(noScripts);
        text = WebUtility.HtmlDecode(text);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text;
    }

    private static string StripTags(string html) =>
        WebUtility.HtmlDecode(TagRe.Replace(html, " "));

    /// <summary>Resolve host → all addresses must be public (no private/loopback/link-local).</summary>
    internal static async Task<bool> IsPublicHostAsync(string host, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return false;

        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(host, ct);
        }
        catch (SocketException)
        {
            return false;
        }
        if (addresses.Length == 0) return false;
        return addresses.All(IsPublicAddress);
    }

    public static bool IsPublicAddress(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip)) return false;
        if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast) return false;
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            // 10/8, 172.16/12, 192.168/16, 127/8, 169.254/16, 0.0.0.0/8, 100.64/10 (CGNAT)
            if (b[0] == 10 || b[0] == 127 || b[0] == 0) return false;
            if (b[0] == 172 && b[1] is >= 16 and <= 31) return false;
            if (b[0] == 192 && b[1] == 168) return false;
            if (b[0] == 169 && b[1] == 254) return false;
            if (b[0] == 100 && b[1] is >= 64 and <= 127) return false;
            if (b[0] >= 224) return false; // multicast/reserved
        }
        return true;
    }
}
