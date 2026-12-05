using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Services;

public interface ISearchService
{
    Task<SearchResult> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default);
    Task<IEnumerable<string>> GetSuggestionsAsync(string query, int limit = 10, CancellationToken cancellationToken = default);
    Task<IEnumerable<PopularSearch>> GetPopularSearchesAsync(int limit = 10, CancellationToken cancellationToken = default);
    Task<IEnumerable<RecentSearch>> GetRecentSearchesAsync(Guid? userId, string? sessionId, int limit = 10, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetFacetsAsync(string? query, CancellationToken cancellationToken = default);
    Task RecordSearchEventAsync(SearchEvent searchEvent, CancellationToken cancellationToken = default);
    Task RecordClickEventAsync(Guid searchEventId, Guid documentId, int? position, CancellationToken cancellationToken = default);
    Task RecordPageViewAsync(Guid? userId, string? sessionId, Guid documentId, CancellationToken cancellationToken = default);
    Task ClearSearchHistoryAsync(Guid userId, CancellationToken cancellationToken = default);
}

public class SearchQuery
{
    public string Query { get; set; } = string.Empty;
    public string? Category { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public Guid? UserId { get; set; }
    public string? SessionId { get; set; }
}

public class SearchResult
{
    public IEnumerable<SearchDocument> Documents { get; set; } = Enumerable.Empty<SearchDocument>();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public Dictionary<string, int> Facets { get; set; } = new();
    public bool FuzzyFallbackUsed { get; set; }
    public string? InterpretedQuery { get; set; }
}
