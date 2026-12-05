using Microsoft.EntityFrameworkCore;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Application.Interfaces.Services;
using SearchService.Domain.Entities;
using SearchService.Infrastructure.Persistence;

namespace SearchService.Infrastructure.Services;

public class AnalyticsService : IAnalyticsService
{
    private readonly SearchDbContext _context;
    private readonly ISearchEventRepository _eventRepository;
    private readonly ISearchDocumentRepository _documentRepository;

    public AnalyticsService(
        SearchDbContext context,
        ISearchEventRepository eventRepository,
        ISearchDocumentRepository documentRepository)
    {
        _context = context;
        _eventRepository = eventRepository;
        _documentRepository = documentRepository;
    }

    public async Task<AnalyticsSummary> GetAnalyticsSummaryAsync(DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.SearchEvents.AsQueryable();

        if (startDate.HasValue)
        {
            query = query.Where(e => e.CreatedAt >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(e => e.CreatedAt <= endDate.Value);
        }

        var totalSearches = await query.CountAsync(cancellationToken);
        var uniqueSearches = await query.Select(e => e.NormalizedQuery).Distinct().CountAsync(cancellationToken);
        var zeroResultSearches = await query.CountAsync(e => e.ResultCount == 0, cancellationToken);
        var averageResults = await query.Where(e => e.ResultCount.HasValue).AverageAsync(e => (double?)e.ResultCount, cancellationToken) ?? 0;
        var averageDuration = await query.Where(e => e.SearchDurationMs.HasValue).AverageAsync(e => (double?)e.SearchDurationMs, cancellationToken) ?? 0;

        return new AnalyticsSummary
        {
            TotalSearches = totalSearches,
            UniqueSearches = uniqueSearches,
            ZeroResultSearches = zeroResultSearches,
            ZeroResultRate = totalSearches > 0 ? (double)zeroResultSearches / totalSearches : 0,
            AverageResultsPerSearch = averageResults,
            AverageSearchDurationMs = averageDuration
        };
    }

    public async Task<IEnumerable<PopularQuery>> GetPopularQueriesAsync(int limit = 10, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.SearchEvents.AsQueryable();

        if (startDate.HasValue)
        {
            query = query.Where(e => e.CreatedAt >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(e => e.CreatedAt <= endDate.Value);
        }

        var popularQueries = await query
            .GroupBy(e => e.NormalizedQuery)
            .Select(g => new PopularQuery
            {
                Query = g.Key,
                Count = g.Count(),
                AverageResults = g.Where(e => e.ResultCount.HasValue).Average(e => (double?)e.ResultCount) ?? 0,
                ZeroResultCount = g.Count(e => e.ResultCount == 0)
            })
            .OrderByDescending(q => q.Count)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return popularQueries;
    }

    public async Task<IEnumerable<ZeroResultQuery>> GetZeroResultQueriesAsync(int limit = 50, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.SearchEvents.AsQueryable();

        if (startDate.HasValue)
        {
            query = query.Where(e => e.CreatedAt >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(e => e.CreatedAt <= endDate.Value);
        }

        var zeroResultQueries = await query
            .Where(e => e.ResultCount == 0)
            .GroupBy(e => e.NormalizedQuery)
            .Select(g => new ZeroResultQuery
            {
                Query = g.Key,
                Count = g.Count(),
                LastSearchedAt = g.Max(e => e.CreatedAt),
                CategoryFilter = g.Where(e => e.CategoryFilter != null).Select(e => e.CategoryFilter).FirstOrDefault()
            })
            .OrderByDescending(q => q.Count)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return zeroResultQueries;
    }

    public async Task<IEnumerable<CategoryUsage>> GetCategoryUsageAsync(DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.SearchEvents.AsQueryable();

        if (startDate.HasValue)
        {
            query = query.Where(e => e.CreatedAt >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(e => e.CreatedAt <= endDate.Value);
        }

        var categoryUsage = await query
            .Where(e => e.CategoryFilter != null)
            .GroupBy(e => e.CategoryFilter)
            .Select(g => new CategoryUsage
            {
                Category = g.Key!,
                SearchCount = g.Count(),
                AverageResults = g.Where(e => e.ResultCount.HasValue).Average(e => (double?)e.ResultCount) ?? 0
            })
            .OrderByDescending(c => c.SearchCount)
            .ToListAsync(cancellationToken);

        return categoryUsage;
    }

    public async Task<IEnumerable<SearchTrend>> GetSearchTrendsAsync(int days = 30, CancellationToken cancellationToken = default)
    {
        var startDate = DateTime.UtcNow.AddDays(-days);
        
        var trends = await _context.SearchEvents
            .Where(e => e.CreatedAt >= startDate)
            .GroupBy(e => e.CreatedAt.Date)
            .Select(g => new SearchTrend
            {
                Date = g.Key,
                SearchCount = g.Count(),
                UniqueQueries = g.Select(e => e.NormalizedQuery).Distinct().Count(),
                AverageResults = g.Where(e => e.ResultCount.HasValue).Average(e => (double?)e.ResultCount) ?? 0
            })
            .OrderBy(t => t.Date)
            .ToListAsync(cancellationToken);

        return trends;
    }

    public async Task<IEnumerable<DocumentPopularity>> GetDocumentPopularityAsync(int limit = 20, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.SearchClickEvents.AsQueryable();

        if (startDate.HasValue)
        {
            query = query.Where(c => c.CreatedAt >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(c => c.CreatedAt <= endDate.Value);
        }

        var popularity = await query
            .GroupBy(c => c.DocumentId)
            .Select(g => new DocumentPopularity
            {
                DocumentId = g.Key,
                ClickCount = g.Count(),
                AveragePosition = g.Where(c => c.ResultPosition.HasValue).Average(c => (double?)c.ResultPosition) ?? 0
            })
            .OrderByDescending(p => p.ClickCount)
            .Take(limit)
            .ToListAsync(cancellationToken);

        // Get document details
        var documentIds = popularity.Select(p => p.DocumentId).ToList();
        var documents = await _documentRepository.GetByIdsAsync(documentIds, cancellationToken);
        var documentDict = documents.ToDictionary(d => d.Id);

        foreach (var pop in popularity)
        {
            if (documentDict.TryGetValue(pop.DocumentId, out var doc))
            {
                pop.Title = doc.Title;
                pop.UrlPath = doc.UrlPath;
                pop.Category = doc.Category;
            }
        }

        return popularity;
    }

    public async Task<SearchQualityMetrics> GetSearchQualityMetricsAsync(DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        var summary = await GetAnalyticsSummaryAsync(startDate, endDate, cancellationToken);
        var popularQueries = await GetPopularQueriesAsync(100, startDate, endDate, cancellationToken);
        var zeroResultQueries = await GetZeroResultQueriesAsync(100, startDate, endDate, cancellationToken);

        // Calculate click-through rate
        var totalClicks = await _context.SearchClickEvents.CountAsync(cancellationToken);
        var clickThroughRate = summary.TotalSearches > 0 ? (double)totalClicks / summary.TotalSearches : 0;

        // Calculate search success rate (searches with results)
        var successfulSearches = summary.TotalSearches - summary.ZeroResultSearches;
        var successRate = summary.TotalSearches > 0 ? (double)successfulSearches / summary.TotalSearches : 0;

        // Calculate average position of clicked results
        var averageClickPosition = await _context.SearchClickEvents
            .Where(c => c.ResultPosition.HasValue)
            .AverageAsync(c => (double?)c.ResultPosition, cancellationToken) ?? 0;

        return new SearchQualityMetrics
        {
            TotalSearches = summary.TotalSearches,
            SuccessfulSearches = successfulSearches,
            SuccessRate = successRate,
            ZeroResultRate = summary.ZeroResultRate,
            ClickThroughRate = clickThroughRate,
            AverageClickPosition = averageClickPosition,
            AverageResultsPerSearch = summary.AverageResultsPerSearch,
            AverageSearchDurationMs = summary.AverageSearchDurationMs,
            TopQueries = popularQueries.Take(10).ToList(),
            ProblematicQueries = zeroResultQueries.Take(10).ToList()
        };
    }
}
