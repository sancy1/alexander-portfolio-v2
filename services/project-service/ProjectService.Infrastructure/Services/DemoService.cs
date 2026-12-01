// File: ProjectService.Infrastructure/Services/DemoService.cs
// layer:    Infrastructure / Services
// purpose:  Interactive demo engine — session lifecycle + proxied demo queries.
//           SSRF guard on outbound calls, per-visitor rate limiting, and the
//           "demo-proxy-api" Portfolio.Resilience policy chain on all upstream
//           HTTP (timeout → retry → circuit breaker → bulkhead → fallback).

using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ProjectService.Application.Interfaces;
using ProjectService.Domain.Entities;
using ProjectService.Infrastructure.Persistence;

namespace ProjectService.Infrastructure.Services;

public sealed class DemoService : IDemoService
{
    private readonly AppDbContext _db;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IRateLimiter _rateLimiter;
    private readonly ILogger<DemoService> _logger;

    private const int MaxQueriesPerSession = 20;
    private const int MaxSessionLifetimeMinutes = 30;
    private const int RateLimitPerMinute = 10;
    private const int RateLimitPerHour = 60;
    private const int MaxQueryLength = 2000;
    private const int MaxResponseBytes = 64 * 1024; // 64 KB cap on proxied responses

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public DemoService(
        AppDbContext db,
        IHttpClientFactory httpClientFactory,
        IRateLimiter rateLimiter,
        ILogger<DemoService> logger)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
        _rateLimiter = rateLimiter;
        _logger = logger;
    }

    public async Task<DemoSessionResult> CreateSessionAsync(
        string slug, string visitorId, string? ip, string? userAgent, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(visitorId) || visitorId.Length > 100)
            return new DemoSessionResult(false, "invalid_visitor_id");

        // Rate limit session creation per visitor + IP.
        var rlKey = $"{visitorId}|{ip ?? "unknown"}";
        if (!await _rateLimiter.TryAcquireAsync("demo-session", rlKey, 5, TimeSpan.FromMinutes(1), ct))
            return new DemoSessionResult(false, "rate_limited");

        var project = await _db.Projects.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == slug && p.Status == ProjectStatus.Published, ct);
        if (project is null) return new DemoSessionResult(false, "project_not_found");

        var (demoType, targetUrl, error) = ParseDemoConfig(project.Content);
        if (error is not null) return new DemoSessionResult(false, error);

        // SSRF guard for proxy_chat targets.
        if (demoType == "proxy_chat" && targetUrl is not null)
        {
            var ssrfError = await ValidateTargetUrlAsync(targetUrl, ct);
            if (ssrfError is not null)
            {
                _logger.LogWarning("SSRF block: project {Slug} target {Url} rejected: {Reason}", slug, targetUrl, ssrfError);
                return new DemoSessionResult(false, ssrfError);
            }
        }

        // Reuse an existing active session for the same visitor+project if still fresh.
        var existing = await _db.DemoSessions
            .Where(s => s.ProjectId == project.Id && s.VisitorId == visitorId && s.Status == DemoSessionStatus.Active)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (existing is not null)
        {
            var age = DateTime.UtcNow - existing.CreatedAt;
            if (age < TimeSpan.FromMinutes(MaxSessionLifetimeMinutes))
            {
                return new DemoSessionResult(true, null, existing.Id, existing.DemoType, existing.TargetUrl);
            }
            existing.Status = DemoSessionStatus.Closed;
            existing.ClosedAt = DateTime.UtcNow;
        }

        var session = new DemoSession
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            VisitorId = visitorId,
            TargetUrl = targetUrl,
            DemoType = demoType,
            QueryCount = 0,
            Status = DemoSessionStatus.Active,
            IpAddress = ip,
            UserAgent = userAgent,
            CreatedAt = DateTime.UtcNow,
        };
        _db.DemoSessions.Add(session);
        await _db.SaveChangesAsync(ct);

        return new DemoSessionResult(true, null, session.Id, demoType, targetUrl);
    }

    public async Task<DemoQueryResult> ExecuteQueryAsync(
        string slug, Guid sessionId, string query, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > MaxQueryLength)
            return new DemoQueryResult(false, "invalid_query");

        var session = await _db.DemoSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.Status == DemoSessionStatus.Active, ct);
        if (session is null) return new DemoQueryResult(false, "session_not_found");

        var project = await _db.Projects.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == session.ProjectId && p.Slug == slug && p.Status == ProjectStatus.Published, ct);
        if (project is null) return new DemoQueryResult(false, "project_not_found");

        // Session expiry.
        if (DateTime.UtcNow - session.CreatedAt > TimeSpan.FromMinutes(MaxSessionLifetimeMinutes))
        {
            session.Status = DemoSessionStatus.Closed;
            session.ClosedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return new DemoQueryResult(false, "session_expired");
        }

        // Query count cap.
        if (session.QueryCount >= MaxQueriesPerSession)
        {
            session.Status = DemoSessionStatus.Blocked;
            session.ClosedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return new DemoQueryResult(false, "query_limit_exceeded");
        }

        // Rate limit per session.
        if (!await _rateLimiter.TryAcquireAsync("demo-query", session.Id.ToString(), RateLimitPerMinute, TimeSpan.FromMinutes(1), ct)
            || !await _rateLimiter.TryAcquireAsync("demo-query-hour", session.Id.ToString(), RateLimitPerHour, TimeSpan.FromHours(1), ct))
        {
            return new DemoQueryResult(false, "rate_limited");
        }

        session.QueryCount++;
        session.LastActiveAt = DateTime.UtcNow;

        var result = session.DemoType switch
        {
            "mock" => new DemoQueryResult(true, null, MockResponse(project.Name, query), 200),
            "proxy_chat" => await ProxyQueryAsync(session.TargetUrl!, query, ct),
            _ => new DemoQueryResult(false, "demo_not_queryable"),
        };

        await _db.SaveChangesAsync(ct);
        return result;
    }

    public async Task<bool> CloseSessionAsync(Guid sessionId, string visitorId, CancellationToken ct = default)
    {
        var session = await _db.DemoSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.VisitorId == visitorId && s.Status == DemoSessionStatus.Active, ct);
        if (session is null) return false;
        session.Status = DemoSessionStatus.Closed;
        session.ClosedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    // ---- internals ----------------------------------------------------------

    /// <summary>
    /// Extract demo config from project.Content jsonb.
    /// Expected shape: { liveDemo: { type, url, config }, tryIt: { enabled, endpoint } }
    /// Returns (demoType, targetUrl, error).
    /// </summary>
    private static (string DemoType, string? TargetUrl, string? Error) ParseDemoConfig(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return ("none", null, null);

        try
        {
            using var doc = JsonDocument.Parse(content);
            var root = doc.RootElement;

            // Prefer tryIt.endpoint for queryable demos; fall back to liveDemo.
            string? demoType = null;
            string? targetUrl = null;

            if (root.TryGetProperty("tryIt", out var tryIt) && tryIt.ValueKind == JsonValueKind.Object)
            {
                if (tryIt.TryGetProperty("enabled", out var en) && en.ValueKind == JsonValueKind.False)
                    return ("none", null, null);
                if (tryIt.TryGetProperty("endpoint", out var ep) && ep.ValueKind == JsonValueKind.String)
                    targetUrl = ep.GetString();
                if (tryIt.TryGetProperty("type", out var tt) && tt.ValueKind == JsonValueKind.String)
                    demoType = tt.GetString();
            }

            if (root.TryGetProperty("liveDemo", out var liveDemo) && liveDemo.ValueKind == JsonValueKind.Object)
            {
                if (demoType is null && liveDemo.TryGetProperty("type", out var lt) && lt.ValueKind == JsonValueKind.String)
                    demoType = lt.GetString();
                if (targetUrl is null && liveDemo.TryGetProperty("url", out var lu) && lu.ValueKind == JsonValueKind.String)
                    targetUrl = lu.GetString();
            }

            demoType = (demoType ?? "none").ToLowerInvariant();
            if (demoType is not ("none" or "embed" or "iframe" or "proxy_chat" or "mock"))
                demoType = "none";

            // proxy_chat requires a target; embed/iframe/mock don't proxy server-side.
            if (demoType == "proxy_chat" && string.IsNullOrWhiteSpace(targetUrl))
                return ("none", null, "demo_no_target");

            return (demoType, targetUrl, null);
        }
        catch (JsonException)
        {
            return ("none", null, null);
        }
    }

    /// <summary>
    /// SSRF guard: https-only, no credentials, no private/loopback/link-local IPs,
    /// optional domain allowlist via DEMO_ALLOWED_DOMAINS env.
    /// </summary>
    private async Task<string?> ValidateTargetUrlAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return "invalid_target_url";
        if (uri.Scheme != Uri.UriSchemeHttps)
            return "target_not_https";
        if (!string.IsNullOrEmpty(uri.UserInfo))
            return "target_has_credentials";

        // Domain allowlist (comma-separated; empty = allow any public host).
        var allowlist = Environment.GetEnvironmentVariable("DEMO_ALLOWED_DOMAINS");
        if (!string.IsNullOrWhiteSpace(allowlist))
        {
            var allowed = allowlist.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (!allowed.Any(d => uri.Host.Equals(d, StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase)))
                return "target_domain_not_allowed";
        }

        // Resolve host and reject private/loopback/link-local addresses.
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(uri.Host, ct);
            foreach (var addr in addresses)
            {
                if (IsPrivateOrReserved(addr))
                    return "target_private_ip";
            }
        }
        catch (SocketException)
        {
            return "target_unresolvable";
        }

        return null;
    }

    private static bool IsPrivateOrReserved(IPAddress addr)
    {
        if (addr.IsIPv4MappedToIPv6) addr = addr.MapToIPv4();
        if (IPAddress.IsLoopback(addr)) return true;
        if (addr.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = addr.GetAddressBytes();
            return b[0] == 10
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254)   // link-local
                || b[0] == 127                     // loopback
                || (b[0] == 100 && b[1] >= 64 && b[1] <= 127) // CGNAT
                || b[0] == 0;                      // unspecified
        }
        if (addr.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return addr.IsIPv6LinkLocal || addr.IsIPv6SiteLocal || addr.IsIPv6UniqueLocal;
        }
        return true; // unknown family → deny
    }

    /// <summary>Forward the query to the project's demo endpoint via the resilient HttpClient.</summary>
    private async Task<DemoQueryResult> ProxyQueryAsync(string targetUrl, string query, CancellationToken ct)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("demo-proxy");
            var payload = JsonSerializer.Serialize(new { query }, JsonOpts);
            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(targetUrl, content, ct);

            var body = await response.Content.ReadAsStringAsync(ct);
            if (body.Length > MaxResponseBytes)
                body = body[..MaxResponseBytes];

            return new DemoQueryResult(response.IsSuccessStatusCode, null, body, (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Demo proxy call failed for {Url}", targetUrl);
            return new DemoQueryResult(false, "upstream_error");
        }
    }

    private static string MockResponse(string projectName, string query)
    {
        return JsonSerializer.Serialize(new
        {
            type = "mock",
            project = projectName,
            query,
            response = $"This is a demo response for '{projectName}'. In production, this would be handled by the project's live backend.",
            timestamp = DateTime.UtcNow,
        }, JsonOpts);
    }
}
