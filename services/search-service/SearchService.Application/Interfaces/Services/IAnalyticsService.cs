namespace SearchService.Application.Interfaces.Services;

public interface IAnalyticsService
{
    Task<AnalyticsSummary> GetAnalyticsSummaryAsync(DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<PopularQuery>> GetPopularQueriesAsync(int limit = 10, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<ZeroResultQuery>> GetZeroResultQueriesAsync(int limit = 50, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<CategoryUsage>> GetCategoryUsageAsync(DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchTrend>> GetSearchTrendsAsync(int days = 30, CancellationToken cancellationToken = default);
    Task<IEnumerable<DocumentPopularity>> GetDocumentPopularityAsync(int limit = 20, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);
    Task<SearchQualityMetrics> GetSearchQualityMetricsAsync(DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);
}

// DTOs for analytics
public class AnalyticsSummary
{
    public int TotalSearches { get; set; }
    public int UniqueSearches { get; set; }
    public int ZeroResultSearches { get; set; }
    public double ZeroResultRate { get; set; }
    public double AverageResultsPerSearch { get; set; }
    public double AverageSearchDurationMs { get; set; }
}

public class PopularQuery
{
    public string Query { get; set; } = string.Empty;
    public int Count { get; set; }
    public double AverageResults { get; set; }
    public int ZeroResultCount { get; set; }
}

public class ZeroResultQuery
{
    public string Query { get; set; } = string.Empty;
    public int Count { get; set; }
    public DateTime LastSearchedAt { get; set; }
    public string? CategoryFilter { get; set; }
}

public class CategoryUsage
{
    public string Category { get; set; } = string.Empty;
    public int SearchCount { get; set; }
    public double AverageResults { get; set; }
}

public class SearchTrend
{
    public DateTime Date { get; set; }
    public int SearchCount { get; set; }
    public int UniqueQueries { get; set; }
    public double AverageResults { get; set; }
}

public class DocumentPopularity
{
    public Guid DocumentId { get; set; }
    public string? Title { get; set; }
    public string? UrlPath { get; set; }
    public string? Category { get; set; }
    public int ClickCount { get; set; }
    public double AveragePosition { get; set; }
}

public class SearchQualityMetrics
{
    public int TotalSearches { get; set; }
    public int SuccessfulSearches { get; set; }
    public double SuccessRate { get; set; }
    public double ZeroResultRate { get; set; }
    public double ClickThroughRate { get; set; }
    public double AverageClickPosition { get; set; }
    public double AverageResultsPerSearch { get; set; }
    public double AverageSearchDurationMs { get; set; }
    public List<PopularQuery> TopQueries { get; set; } = new();
    public List<ZeroResultQuery> ProblematicQueries { get; set; } = new();
}
