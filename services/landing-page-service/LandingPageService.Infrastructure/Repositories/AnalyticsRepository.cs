// filepath: LandingPageService.Infrastructure/Repositories/AnalyticsRepository.cs
// layer:    Infrastructure / Repositories
// purpose:  Repository implementation for analytics events

using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LandingPageService.Infrastructure.Repositories;

/// <summary>
/// Repository implementation for analytics event operations.
/// </summary>
public sealed class AnalyticsRepository : IAnalyticsRepository
{
    private readonly AppDbContext _dbContext;

    /// <summary>Creates the repository.</summary>
    /// <param name="dbContext">The database context.</param>
    public AnalyticsRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<AnalyticsEvent> TrackEventAsync(AnalyticsEvent analyticsEvent, CancellationToken ct = default)
    {
        analyticsEvent.Id = Guid.NewGuid();
        analyticsEvent.CreatedAt = DateTime.UtcNow;
        analyticsEvent.EventTime = DateTime.UtcNow;

        _dbContext.AnalyticsEvents.Add(analyticsEvent);
        await _dbContext.SaveChangesAsync(ct);

        return analyticsEvent;
    }

    /// <inheritdoc />
    public async Task<IEnumerable<AnalyticsEvent>> GetByTypeAsync(string eventType, CancellationToken ct = default)
    {
        return await _dbContext.AnalyticsEvents
            .AsNoTracking()
            .Where(e => e.EventType == eventType)
            .OrderByDescending(e => e.EventTime)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<AnalyticsEvent>> GetByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken ct = default)
    {
        return await _dbContext.AnalyticsEvents
            .AsNoTracking()
            .Where(e => e.EventTime >= startDate && e.EventTime <= endDate)
            .OrderByDescending(e => e.EventTime)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<dynamic>> GetPageViewStatsAsync(int days, CancellationToken ct = default)
    {
        var startDate = DateTime.UtcNow.AddDays(-days);

        var stats = await _dbContext.AnalyticsEvents
            .AsNoTracking()
            .Where(e => e.EventType == "page_view" && e.EventTime >= startDate)
            .GroupBy(e => e.PagePath)
            .Select(g => new
            {
                PagePath = g.Key,
                ViewCount = g.Count(),
                UniqueVisitors = g.Select(e => e.SessionId).Distinct().Count()
            })
            .OrderByDescending(x => x.ViewCount)
            .ToListAsync(ct);

        return stats;
    }

    /// <inheritdoc />
    public async Task<IEnumerable<dynamic>> GetContentViewStatsAsync(int days, CancellationToken ct = default)
    {
        var startDate = DateTime.UtcNow.AddDays(-days);

        var stats = await _dbContext.AnalyticsEvents
            .AsNoTracking()
            .Where(e => e.EventType == "content_view" && e.EventTime >= startDate)
            .GroupBy(e => e.ContentSection)
            .Select(g => new
            {
                ContentSection = g.Key,
                ViewCount = g.Count(),
                UniqueVisitors = g.Select(e => e.SessionId).Distinct().Count()
            })
            .OrderByDescending(x => x.ViewCount)
            .ToListAsync(ct);

        return stats;
    }

    /// <inheritdoc />
    public async Task<long> GetUniqueVisitorCountAsync(int days, CancellationToken ct = default)
    {
        var startDate = DateTime.UtcNow.AddDays(-days);

        return await _dbContext.AnalyticsEvents
            .AsNoTracking()
            .Where(e => e.EventTime >= startDate)
            .Select(e => e.SessionId)
            .Distinct()
            .CountAsync(ct);
    }

    /// <inheritdoc />
    public async Task<Dictionary<string, long>> GetEventCountByTypeAsync(int days, CancellationToken ct = default)
    {
        var startDate = DateTime.UtcNow.AddDays(-days);

        var stats = await _dbContext.AnalyticsEvents
            .AsNoTracking()
            .Where(e => e.EventTime >= startDate)
            .GroupBy(e => e.EventType)
            .Select(g => new { EventType = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return stats.ToDictionary(x => x.EventType, x => (long)x.Count);
    }
}
