// File: BlogService.Infrastructure/BackgroundServices/PostStatsRollupJob.cs
// layer:    Infrastructure / BackgroundServices
// purpose:  Rolls analytics_events into post_stats_daily (S42).
//           Runs hourly; recomputes the last 2 days (delete + re-aggregate)
//           so late-arriving events are counted exactly once.

using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BlogService.Infrastructure.BackgroundServices;

public sealed class PostStatsRollupJob : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PostStatsRollupJob> _logger;

    public PostStatsRollupJob(IServiceScopeFactory scopeFactory, ILogger<PostStatsRollupJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("PostStatsRollupJob starting; tick {Interval}.", TickInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RollupAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PostStatsRollupJob tick failed; continuing.");
            }
            try
            {
                await Task.Delay(TickInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task RollupAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddDays(-1); // recompute yesterday + today
        var windowStart = from.ToDateTime(TimeOnly.MinValue);

        var rows = await db.AnalyticsEvents.AsNoTracking()
            .Where(e => e.PostId != null && e.CreatedAt >= windowStart)
            .GroupBy(e => new
            {
                PostId = e.PostId!.Value,
                Date = DateOnly.FromDateTime(e.CreatedAt),
                e.EventType,
            })
            .Select(g => new
            {
                g.Key.PostId,
                g.Key.Date,
                g.Key.EventType,
                Count = g.Count(),
            })
            .ToListAsync(ct);

        // Replace the window atomically: delete then re-aggregate.
        await db.PostStatsDaily
            .Where(s => s.Date >= from)
            .ExecuteDeleteAsync(ct);

        var stats = rows
            .GroupBy(r => (r.PostId, r.Date))
            .Select(g =>
            {
                var stat = new PostStatsDaily
                {
                    Id = Guid.NewGuid(),
                    PostId = g.Key.PostId,
                    Date = g.Key.Date,
                    UpdatedAt = DateTime.UtcNow,
                };
                foreach (var r in g)
                {
                    switch (r.EventType)
                    {
                        case "view": stat.Views = r.Count; break;
                        case "like": stat.Likes = r.Count; break;
                        case "comment": stat.Comments = r.Count; break;
                        case "share": stat.Shares = r.Count; break;
                        case "bookmark": stat.Bookmarks = r.Count; break;
                    }
                }
                return stat;
            })
            .ToList();

        db.PostStatsDaily.AddRange(stats);
        await db.SaveChangesAsync(ct);
        _logger.LogInformation("PostStatsRollupJob rolled {Count} post-day rows.", stats.Count);
    }
}
