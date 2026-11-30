// File: BlogService.Infrastructure/Services/AchievementService.cs
// layer:    Infrastructure / Services
// purpose:  Achievement evaluation + unlock persistence (S26).

using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BlogService.Infrastructure.Services;

/// <summary>
/// Evaluates achievement definitions against live counters and persists
/// once-only unlocks in user_achievements. Idempotent — safe to call after
/// any engagement event.
/// </summary>
public sealed class AchievementService
{
    private readonly AppDbContext _db;

    public AchievementService(AppDbContext db) => _db = db;

    /// <summary>Evaluate all achievements for a user; returns newly earned keys.</summary>
    public async Task<IReadOnlyList<string>> EvaluateAsync(Guid userId, CancellationToken ct = default)
    {
        var defs = await _db.Achievements.AsNoTracking().ToListAsync(ct);
        if (defs.Count == 0) return Array.Empty<string>();

        var earned = await _db.UserAchievements.AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => u.AchievementKey)
            .ToListAsync(ct);
        var earnedSet = earned.ToHashSet(StringComparer.Ordinal);

        // Compute metrics once.
        var metrics = await ComputeMetricsAsync(userId, ct);

        var newly = new List<string>();
        foreach (var def in defs)
        {
            if (earnedSet.Contains(def.Key)) continue;
            if (!metrics.TryGetValue(def.Metric, out var value) || value < def.Threshold) continue;

            _db.UserAchievements.Add(new UserAchievement
            {
                UserId = userId,
                AchievementKey = def.Key,
                EarnedAt = DateTime.UtcNow,
            });
            newly.Add(def.Key);
        }

        if (newly.Count > 0) await _db.SaveChangesAsync(ct);
        return newly;
    }

    /// <summary>All achievements with earned flag for a user.</summary>
    public async Task<IReadOnlyList<object>> ListForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var defs = await _db.Achievements.AsNoTracking()
            .OrderBy(a => a.Metric).ThenBy(a => a.Threshold)
            .ToListAsync(ct);
        var earned = await _db.UserAchievements.AsNoTracking()
            .Where(u => u.UserId == userId)
            .ToDictionaryAsync(u => u.AchievementKey, u => u.EarnedAt, ct);

        return defs.Select(d => (object)new
        {
            key = d.Key,
            name = d.Name,
            description = d.Description,
            metric = d.Metric,
            threshold = d.Threshold,
            earned = earned.TryGetValue(d.Key, out var at),
            earnedAt = earned.TryGetValue(d.Key, out var at2) ? at2 : (DateTime?)null,
        }).ToList();
    }

    private async Task<Dictionary<string, long>> ComputeMetricsAsync(Guid userId, CancellationToken ct)
    {
        var posts = await _db.Posts.AsNoTracking()
            .Where(p => p.AuthorId == userId && !p.IsDeleted)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Published = g.Count(p => p.Status == PostStatus.Published),
                Views = g.Sum(p => p.ViewCount),
                Likes = g.Sum(p => (long)p.LikeCount),
                Comments = g.Sum(p => (long)p.CommentCount),
                Shares = g.Sum(p => (long)p.ShareCount),
            })
            .FirstOrDefaultAsync(ct);

        var followers = await _db.Follows.CountAsync(f => f.FolloweeId == userId, ct);
        var reads = await _db.ReadingHistory.CountAsync(h => h.UserId == userId, ct);

        return new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["posts"] = posts?.Published ?? 0,
            ["followers"] = followers,
            ["reads"] = reads,
            ["comments"] = posts?.Comments ?? 0,
            ["likes"] = posts?.Likes ?? 0,
            ["shares"] = posts?.Shares ?? 0,
        };
    }
}
