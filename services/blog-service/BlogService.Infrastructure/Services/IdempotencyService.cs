// File: BlogService.Infrastructure/Services/IdempotencyService.cs
// layer:    Infrastructure / Services
// purpose:  Idempotency-Key support for external writes (S29).
//           PG is authority; Redis cache is a fast path (added in S30 if needed).

using System.Text.Json;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BlogService.Infrastructure.Services;

public sealed class IdempotencyService
{
    public const string HeaderName = "Idempotency-Key";
    public static readonly TimeSpan Ttl = TimeSpan.FromHours(24);
    private const int MaxKeyLength = 128;

    private readonly AppDbContext _db;

    public IdempotencyService(AppDbContext db) => _db = db;

    /// <summary>Look up a stored response. Returns null when absent/expired.</summary>
    public async Task<(int Status, string Body)?> TryReplayAsync(
        Guid userId, string key, string route, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxKeyLength) return null;
        var now = DateTime.UtcNow;
        var record = await _db.IdempotencyRecords.AsNoTracking()
            .FirstOrDefaultAsync(r => r.UserId == userId && r.IdempotencyKey == key && r.Route == route
                                   && r.ExpiresAt > now, ct);
        return record is null ? null : (record.ResponseStatus, record.ResponseBody);
    }

    /// <summary>Store the response for future replays. Best-effort: failures are logged by caller.</summary>
    public async Task StoreAsync(
        Guid userId, string key, string route, int status, object body, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxKeyLength) return;
        var now = DateTime.UtcNow;
        var json = JsonSerializer.Serialize(body);
        // Upsert: replace any prior record for the same triple.
        var existing = await _db.IdempotencyRecords
            .FirstOrDefaultAsync(r => r.UserId == userId && r.IdempotencyKey == key && r.Route == route, ct);
        if (existing is not null)
        {
            existing.ResponseStatus = status;
            existing.ResponseBody = json;
            existing.CreatedAt = now;
            existing.ExpiresAt = now.Add(Ttl);
        }
        else
        {
            _db.IdempotencyRecords.Add(new IdempotencyRecord
            {
                Id = Guid.NewGuid(),
                IdempotencyKey = key,
                UserId = userId,
                Route = route,
                ResponseStatus = status,
                ResponseBody = json,
                CreatedAt = now,
                ExpiresAt = now.Add(Ttl),
            });
        }
        await _db.SaveChangesAsync(ct);
    }
}
