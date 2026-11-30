// File: ActivityService.Infrastructure/Services/ActivityQueryService.cs
// Purpose: Read-side queries for the member activity timeline.
//          Cursor pagination, category/search filters, day-group computation,
//          stats/trend/breakdown aggregates with Redis cache-aside (5-min TTL).

using System.Text.Json;
using ActivityService.Application.Interfaces.Services;
using ActivityService.Domain.Entities;
using ActivityService.Infrastructure.Events;
using ActivityService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace ActivityService.Infrastructure.Services;

/// <summary>Read-side queries for the member activity timeline.</summary>
public sealed class ActivityQueryService : IActivityQueryService
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);
    private const string CachePrefix = "activity:stats:";

    private readonly AppDbContext _db;
    private readonly IDistributedCache _cache;

    public ActivityQueryService(AppDbContext db, IDistributedCache cache)
    {
        _db = db;
        _cache = cache;
    }

    // ---- Feed -------------------------------------------------------------

    public async Task<ActivityFeedResult> GetFeedAsync(
        Guid userId, string? type, string? q, string? cursor, int limit, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 100);

        var query = _db.ActivityEvents.AsNoTracking()
            .Where(e => e.UserId == userId);

        if (!string.IsNullOrWhiteSpace(type) && !string.Equals(type, "all", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(e => e.Category == type.ToLowerInvariant());
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(e =>
                EF.Functions.ILike(e.Title, $"%{term}%") ||
                (e.Meta != null && EF.Functions.ILike(e.Meta, $"%{term}%")) ||
                (e.TargetLabel != null && EF.Functions.ILike(e.TargetLabel, $"%{term}%")));
        }

        // Cursor: "{createdAt:o}|{id}" — keyset pagination, stable under inserts.
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            var parts = cursor.Split('|', 2);
            if (parts.Length == 2
                && DateTime.TryParse(parts[0], null, System.Globalization.DateTimeStyles.RoundtripKind, out var cursorTime)
                && Guid.TryParse(parts[1], out var cursorId))
            {
                query = query.Where(e =>
                    e.CreatedAt < cursorTime ||
                    (e.CreatedAt == cursorTime && e.Id.CompareTo(cursorId) < 0));
            }
        }

        var rows = await query
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .Take(limit + 1)
            .ToListAsync(ct);

        var hasMore = rows.Count > limit;
        var items = rows.Take(limit).ToList();

        var dtos = items.Select(e => new ActivityItemDto(
            Id: e.Id,
            Category: e.Category,
            Subtype: e.Subtype,
            IconHint: IconFor(e.Category, e.Subtype),
            Title: e.Title,
            Meta: e.Meta,
            TargetType: e.TargetType,
            TargetId: e.TargetId,
            TargetLabel: e.TargetLabel,
            DeepLink: LinkResolver.Resolve(e.TargetType, e.TargetId, e.TargetLabel, e.SourceService, ParsePayload(e.Payload)),
            CreatedAt: e.CreatedAt,
            DayGroup: DayGroup(e.CreatedAt))).ToList();

        string? nextCursor = null;
        if (hasMore && items.Count > 0)
        {
            var last = items[^1];
            nextCursor = $"{last.CreatedAt:o}|{last.Id}";
        }

        return new ActivityFeedResult(dtos, nextCursor, hasMore);
    }

    /// <summary>Feed items grouped into Today/Yesterday/This week/date buckets.</summary>
    public async Task<IReadOnlyList<ActivityDayGroupDto>> GetDayGroupsAsync(
        Guid userId, string? type, string? q, string? cursor, int limit, CancellationToken ct = default)
    {
        var feed = await GetFeedAsync(userId, type, q, cursor, limit, ct);

        var groups = new List<ActivityDayGroupDto>();
        ActivityDayGroupDto? current = null;
        foreach (var item in feed.Items)
        {
            if (current is null || current.Label != item.DayGroup)
            {
                current = new ActivityDayGroupDto(item.DayGroup, new List<ActivityItemDto>());
                groups.Add(current);
            }
            current.Items.Add(item);
        }
        return groups;
    }

    // ---- Stats ------------------------------------------------------------

    public async Task<ActivityStatsDto> GetStatsAsync(Guid userId, string period, CancellationToken ct = default)
    {
        var cacheKey = $"{CachePrefix}stats:{userId}:{period.ToLowerInvariant()}";
        var cached = await _cache.GetStringAsync(cacheKey, ct);
        if (cached is not null)
        {
            try { return JsonSerializer.Deserialize<ActivityStatsDto>(cached)!; }
            catch (JsonException) { /* fall through to DB */ }
        }

        var since = PeriodStart(period);

        var query = _db.ActivityEvents.AsNoTracking().Where(e => e.UserId == userId);
        if (since is not null) query = query.Where(e => e.CreatedAt >= since);

        var actions = await query.CountAsync(ct);
        var articlesRead = await query.CountAsync(e => e.Category == "reading", ct);
        var postsPublished = await query.CountAsync(e => e.Subtype == "post_published", ct);
        var communityReplies = await query.CountAsync(
            e => e.Subtype == "comment_posted" || e.Subtype == "comment_received", ct);

        var result = new ActivityStatsDto(actions, articlesRead, postsPublished, communityReplies);
        await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(result),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheTtl }, ct);
        return result;
    }

    // ---- Trend ------------------------------------------------------------

    public async Task<IReadOnlyList<ActivityTrendPointDto>> GetTrendAsync(Guid userId, int days, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 90);
        var cacheKey = $"{CachePrefix}trend:{userId}:{days}";
        var cached = await _cache.GetStringAsync(cacheKey, ct);
        if (cached is not null)
        {
            try { return JsonSerializer.Deserialize<List<ActivityTrendPointDto>>(cached)!; }
            catch (JsonException) { /* fall through to DB */ }
        }

        var since = DateTime.UtcNow.Date.AddDays(-(days - 1));

        var rows = await _db.ActivityEvents.AsNoTracking()
            .Where(e => e.UserId == userId && e.CreatedAt >= since)
            .GroupBy(e => e.CreatedAt.Date)
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var byDate = rows.ToDictionary(r => r.Date, r => r.Count);
        var result = new List<ActivityTrendPointDto>(days);
        for (var i = 0; i < days; i++)
        {
            var d = since.AddDays(i);
            result.Add(new ActivityTrendPointDto(
                d.ToString("yyyy-MM-dd"),
                byDate.TryGetValue(d, out var c) ? c : 0));
        }

        await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(result),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheTtl }, ct);
        return result;
    }

    // ---- Breakdown --------------------------------------------------------

    public async Task<IReadOnlyList<ActivityBreakdownItemDto>> GetBreakdownAsync(Guid userId, string period, CancellationToken ct = default)
    {
        var cacheKey = $"{CachePrefix}breakdown:{userId}:{period.ToLowerInvariant()}";
        var cached = await _cache.GetStringAsync(cacheKey, ct);
        if (cached is not null)
        {
            try { return JsonSerializer.Deserialize<List<ActivityBreakdownItemDto>>(cached)!; }
            catch (JsonException) { /* fall through to DB */ }
        }

        var since = PeriodStart(period);

        var query = _db.ActivityEvents.AsNoTracking().Where(e => e.UserId == userId);
        if (since is not null) query = query.Where(e => e.CreatedAt >= since);

        var rows = await query
            .GroupBy(e => e.Category)
            .Select(g => new { Category = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var total = rows.Sum(r => r.Count);
        var result = total == 0
            ? new List<ActivityBreakdownItemDto>()
            : rows
                .OrderByDescending(r => r.Count)
                .Select(r => new ActivityBreakdownItemDto(
                    r.Category, r.Count, Math.Round(100.0 * r.Count / total, 1)))
                .ToList();

        await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(result),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheTtl }, ct);
        return result;
    }

    // ---- Helpers ----------------------------------------------------------

    private static JsonElement? ParsePayload(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static DateTime? PeriodStart(string period) => period.ToLowerInvariant() switch
    {
        "week" => DateTime.UtcNow.AddDays(-7),
        "month" => DateTime.UtcNow.AddDays(-30),
        "all" or "" => null,
        _ => DateTime.UtcNow.AddDays(-7),
    };

    private static string DayGroup(DateTime utc)
    {
        var now = DateTime.UtcNow.Date;
        var d = utc.Date;
        if (d == now) return "Today";
        if (d == now.AddDays(-1)) return "Yesterday";
        if (d >= now.AddDays(-7)) return "This week";
        return utc.ToString("MMM d");
    }

    private static string IconFor(string category, string subtype) => (category, subtype) switch
    {
        ("reading", _) => "book-open",
        ("writing", "post_published") => "pen-line",
        ("writing", _) => "file-edit",
        ("social", "liked" or "reacted") => "heart",
        ("social", "comment_posted" or "comment_received") => "message-square",
        ("social", _) => "users",
        ("ai", _) => "bot",
        ("system", "signed_in" or "signed_out") => "log-in",
        ("system", "security_alert" or "moderation") => "shield-alert",
        ("system", _) => "info",
        _ => "activity",
    };
}
