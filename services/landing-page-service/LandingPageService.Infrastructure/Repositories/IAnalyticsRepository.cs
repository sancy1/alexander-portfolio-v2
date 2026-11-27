// filepath: LandingPageService.Infrastructure/Repositories/IAnalyticsRepository.cs
// layer:    Infrastructure / Repositories
// purpose:  Repository interface for analytics events

using LandingPageService.Domain.Entities;

namespace LandingPageService.Infrastructure.Repositories;

/// <summary>
/// Repository interface for analytics event operations.
/// </summary>
public interface IAnalyticsRepository
{
    /// <summary>Tracks a new analytics event.</summary>
    Task<AnalyticsEvent> TrackEventAsync(AnalyticsEvent analyticsEvent, CancellationToken ct = default);

    /// <summary>Gets analytics events by type.</summary>
    Task<IEnumerable<AnalyticsEvent>> GetByTypeAsync(string eventType, CancellationToken ct = default);

    /// <summary>Gets analytics events by date range.</summary>
    Task<IEnumerable<AnalyticsEvent>> GetByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken ct = default);

    /// <summary>Gets page view statistics.</summary>
    Task<IEnumerable<dynamic>> GetPageViewStatsAsync(int days, CancellationToken ct = default);

    /// <summary>Gets content view statistics.</summary>
    Task<IEnumerable<dynamic>> GetContentViewStatsAsync(int days, CancellationToken ct = default);

    /// <summary>Gets unique visitor count.</summary>
    Task<long> GetUniqueVisitorCountAsync(int days, CancellationToken ct = default);

    /// <summary>Gets total event count by type.</summary>
    Task<Dictionary<string, long>> GetEventCountByTypeAsync(int days, CancellationToken ct = default);
}
