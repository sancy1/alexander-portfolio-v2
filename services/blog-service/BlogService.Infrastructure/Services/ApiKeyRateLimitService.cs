// File: BlogService.Infrastructure/Services/ApiKeyRateLimitService.cs
// layer:    Infrastructure / Services
// purpose:  S30 — tiered rate limits for /api/v1/external/* + abuse escalation.
//           Tiers (spec §6.3): free 60/min+1000/day, standard 300/min+10000/day,
//           trusted 1000/min+100000/day. Dimensions: per-key, per-user (all keys),
//           per-IP, expensive-op. Escalation: 10 hits/5min → suspend 15min;
//           50/hour → suspend 24h + risk event.

using System.Net.Http.Json;
using System.Text.Json;
using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BlogService.Infrastructure.Services;

public sealed record RateLimitDecision(bool Allowed, string? LimitName, int Limit, int RetryAfterSeconds);

public sealed class ApiKeyRateLimitService
{
    public sealed record TierLimits(int PerMinute, int PerDay);

    public static readonly IReadOnlyDictionary<string, TierLimits> Tiers =
        new Dictionary<string, TierLimits>(StringComparer.OrdinalIgnoreCase)
        {
            ["free"]     = new(60,   1_000),
            ["standard"] = new(300, 10_000),
            ["trusted"]  = new(1000, 100_000),
        };

    private const int IpPerMinute = 300;          // fixed per-IP ceiling across all keys
    private const int ExpensiveOpPerMinute = 10;  // uploads / publish / schedule
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    private readonly IRateLimiter _limiter;
    private readonly ApiKeyService _apiKeys;
    private readonly IHttpClientFactory _httpFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<ApiKeyRateLimitService> _logger;

    public ApiKeyRateLimitService(
        IRateLimiter limiter, ApiKeyService apiKeys,
        IHttpClientFactory httpFactory, IConfiguration config,
        ILogger<ApiKeyRateLimitService> logger)
    {
        _limiter = limiter;
        _apiKeys = apiKeys;
        _httpFactory = httpFactory;
        _config = config;
        _logger = logger;
    }

    public static TierLimits ForTier(string? tier)
        => tier is not null && Tiers.TryGetValue(tier, out var t) ? t : Tiers["free"];

    private static bool IsExpensiveOp(string method, string path)
        => string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase) &&
           (path.Contains("/media", StringComparison.Ordinal) ||
            path.EndsWith("/publish", StringComparison.Ordinal) ||
            path.EndsWith("/schedule", StringComparison.Ordinal));

    /// <summary>Check all dimensions. First failure wins; abuse is recorded on failure.</summary>
    public async Task<RateLimitDecision> CheckAsync(
        ApiKey key, string ip, string method, string path, CancellationToken ct = default)
    {
        var tier = ForTier(key.RateLimitTier);

        // 1. per-key per-minute
        if (!await _limiter.TryAcquireAsync("key-min", key.Id.ToString("N"), tier.PerMinute, Minute, ct))
            return await DenyAsync(key, ip, method, path, "key_per_minute", tier.PerMinute, 60, ct);

        // 2. per-key per-day
        if (!await _limiter.TryAcquireAsync("key-day", key.Id.ToString("N"), tier.PerDay, Day, ct))
            return await DenyAsync(key, ip, method, path, "key_per_day", tier.PerDay, 3600, ct);

        // 3. per-user per-minute across ALL keys (account quota)
        if (!await _limiter.TryAcquireAsync("user-min", key.UserId.ToString("N"), tier.PerMinute, Minute, ct))
            return await DenyAsync(key, ip, method, path, "user_per_minute", tier.PerMinute, 60, ct);

        // 4. per-IP per-minute (fixed ceiling)
        if (!await _limiter.TryAcquireAsync("ip-min", ip, IpPerMinute, Minute, ct))
            return await DenyAsync(key, ip, method, path, "ip_per_minute", IpPerMinute, 60, ct);

        // 5. expensive operations (uploads, publish, schedule)
        if (IsExpensiveOp(method, path) &&
            !await _limiter.TryAcquireAsync("expensive", key.Id.ToString("N"), ExpensiveOpPerMinute, Minute, ct))
            return await DenyAsync(key, ip, method, path, "expensive_op", ExpensiveOpPerMinute, 60, ct);

        return new RateLimitDecision(true, null, tier.PerMinute, 0);
    }

    private async Task<RateLimitDecision> DenyAsync(
        ApiKey key, string ip, string method, string path,
        string limitName, int limit, int retryAfter, CancellationToken ct)
    {
        _logger.LogWarning("Rate limited key {KeyId} ({Limit}) ip={Ip} {Method} {Path}",
            key.Id, limitName, ip, method, path);
        await RecordAbuseAsync(key, ip, method, path, limitName, ct);
        return new RateLimitDecision(false, limitName, limit, retryAfter);
    }

    /// <summary>
    /// Escalation: each 429 consumes a slot in two windows. Exhausting either
    /// suspends the key (15min for 10/5min, 24h for 50/hour) + risk event.
    /// </summary>
    private async Task RecordAbuseAsync(
        ApiKey key, string ip, string method, string path, string limitName, CancellationToken ct)
    {
        var keyId = key.Id.ToString("N");
        var shortWindowHit = !await _limiter.TryAcquireAsync("esc-5m", keyId, 10, TimeSpan.FromMinutes(5), ct);
        var hourWindowHit = !await _limiter.TryAcquireAsync("esc-1h", keyId, 50, TimeSpan.FromHours(1), ct);

        if (!shortWindowHit && !hourWindowHit) return;

        var (minutes, reason) = hourWindowHit
            ? (24 * 60, $"rate_limit_escalation: {limitName} — 50 hits/hour")
            : (15, $"rate_limit_escalation: {limitName} — 10 hits/5min");

        // System suspension — actor is the key owner acting as admin context.
        await _apiKeys.SetSuspendedAsync(key.Id, key.UserId, true, true, reason, ct);
        _logger.LogWarning("API key {KeyId} auto-suspended {Minutes}min ({Reason})", key.Id, minutes, reason);

        await EmitRiskEventAsync(key, ip, method, path, limitName, minutes, ct);
    }

    /// <summary>Best-effort risk-service event. No-op when RISK_SERVICE_URL unset.</summary>
    private async Task EmitRiskEventAsync(
        ApiKey key, string ip, string method, string path, string limitName, int suspendMinutes, CancellationToken ct)
    {
        var baseUrl = Environment.GetEnvironmentVariable("RISK_SERVICE_URL");
        if (string.IsNullOrWhiteSpace(baseUrl)) return;

        try
        {
            var client = _httpFactory.CreateClient("risk-service");
            var apiKey = Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY") ?? _config["InterService:ApiKey"];
            if (!string.IsNullOrWhiteSpace(apiKey))
                client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);

            var payload = new
            {
                service = "blog-service",
                actorId = key.UserId,
                action = "api_key.auto_suspended",
                resourceId = key.Id.ToString(),
                ipAddress = ip,
                signals = new
                {
                    limitName,
                    method,
                    path,
                    tier = key.RateLimitTier,
                    suspendMinutes,
                },
            };
            await client.PostAsJsonAsync($"{baseUrl.TrimEnd('/')}/api/v1/risk/events", payload, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Risk event emission failed for key {KeyId}", key.Id);
        }
    }
}
