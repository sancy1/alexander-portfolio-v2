using SearchService.Application.Interfaces.Repositories;
using SearchService.Application.Interfaces.Services;
using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Services;

public class SearchService : ISearchService
{
    private readonly ISearchDocumentRepository _documentRepository;
    private readonly ISearchEventRepository _eventRepository;
    private readonly ISearchIndexOutboxRepository _outboxRepository;
    private readonly ISearchClickEventRepository _clickEventRepository;
    private readonly IRecentSearchRepository _recentSearchRepository;
    private readonly IRecentlyViewedRepository _recentlyViewedRepository;
    private readonly RankingService _rankingService;
    private readonly FacetService _facetService;
    private readonly SuggestionService _suggestionService;

    public SearchService(
        ISearchDocumentRepository documentRepository,
        ISearchEventRepository eventRepository,
        ISearchIndexOutboxRepository outboxRepository,
        ISearchClickEventRepository clickEventRepository,
        IRecentSearchRepository recentSearchRepository,
        IRecentlyViewedRepository recentlyViewedRepository,
        RankingService rankingService,
        FacetService facetService,
        SuggestionService suggestionService)
    {
        _documentRepository = documentRepository;
        _eventRepository = eventRepository;
        _outboxRepository = outboxRepository;
        _clickEventRepository = clickEventRepository;
        _recentSearchRepository = recentSearchRepository;
        _recentlyViewedRepository = recentlyViewedRepository;
        _rankingService = rankingService;
        _facetService = facetService;
        _suggestionService = suggestionService;
    }

    public async Task<SearchResult> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;
        
        // Normalize query
        var normalizedQuery = NormalizeQuery(query.Query);
        
        // Use database-level search with PostgreSQL FTS and fuzzy matching
        var documents = await _documentRepository.SearchWithFuzzyAsync(
            normalizedQuery, 
            query.Category, 
            query.Page, 
            query.PageSize, 
            similarityThreshold: 0.3, 
            cancellationToken);
        
        var documentsList = documents.ToList();
        var totalCount = documentsList.Count;
        
        // Calculate facets
        var facets = await _documentRepository.GetFacetsAsync(normalizedQuery, cancellationToken);

        var searchDuration = (int)(DateTime.UtcNow - startTime).TotalMilliseconds;

        // Record search event
        var searchEvent = new SearchEvent
        {
            SessionId = query.SessionId,
            UserId = query.UserId,
            NormalizedQuery = normalizedQuery,
            CategoryFilter = query.Category,
            ResultCount = totalCount,
            SearchDurationMs = searchDuration,
            FuzzyFallbackUsed = false
        };

        await _eventRepository.AddAsync(searchEvent, cancellationToken);

        // Update recent searches if user is authenticated
        if (query.UserId.HasValue)
        {
            await UpdateRecentSearchAsync(query.UserId.Value, normalizedQuery, cancellationToken);
        }

        return new SearchResult
        {
            Documents = documentsList,
            TotalCount = totalCount,
            Page = query.Page,
            PageSize = query.PageSize,
            Facets = facets,
            FuzzyFallbackUsed = false,
            InterpretedQuery = normalizedQuery
        };
    }

    public async Task<IEnumerable<string>> GetSuggestionsAsync(string query, int limit = 10, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
        {
            return Enumerable.Empty<string>();
        }

        var normalizedQuery = NormalizeQuery(query);
        
        // Use database-level search to get matching documents
        var documents = await _documentRepository.SearchAsync(normalizedQuery, null, 1, limit * 2, cancellationToken);
        var documentsList = documents.ToList();

        // Use SuggestionService to generate suggestions from matching documents
        var suggestions = _suggestionService.GenerateSuggestions(normalizedQuery, documentsList, limit);

        return suggestions;
    }

    public async Task<IEnumerable<PopularSearch>> GetPopularSearchesAsync(int limit = 10, CancellationToken cancellationToken = default)
    {
        return await _eventRepository.GetPopularSearchesAsync(limit, cancellationToken);
    }

    public async Task<IEnumerable<RecentSearch>> GetRecentSearchesAsync(Guid? userId, string? sessionId, int limit = 10, CancellationToken cancellationToken = default)
    {
        if (!userId.HasValue)
        {
            return Enumerable.Empty<RecentSearch>();
        }

        return await _eventRepository.GetRecentSearchesAsync(userId.Value, limit, cancellationToken);
    }

    public async Task<Dictionary<string, int>> GetFacetsAsync(string? query, CancellationToken cancellationToken = default)
    {
        return await _documentRepository.GetFacetsAsync(query, cancellationToken);
    }

    public async Task RecordSearchEventAsync(SearchEvent searchEvent, CancellationToken cancellationToken = default)
    {
        await _eventRepository.AddAsync(searchEvent, cancellationToken);
    }

    public async Task RecordClickEventAsync(Guid searchEventId, Guid documentId, int? position, CancellationToken cancellationToken = default)
    {
        var clickEvent = new SearchClickEvent
        {
            SearchEventId = searchEventId,
            DocumentId = documentId,
            ResultPosition = position
        };

        await _clickEventRepository.AddAsync(clickEvent, cancellationToken);
    }

    public async Task RecordPageViewAsync(Guid? userId, string? sessionId, Guid documentId, CancellationToken cancellationToken = default)
    {
        var recentlyViewed = new RecentlyViewed
        {
            UserId = userId,
            SessionId = sessionId,
            DocumentId = documentId
        };

        await _recentlyViewedRepository.AddAsync(recentlyViewed, cancellationToken);
    }

    public async Task ClearSearchHistoryAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await _recentSearchRepository.DeleteByUserIdAsync(userId, cancellationToken);
    }

    private string NormalizeQuery(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return string.Empty;
        }

        // Convert to lowercase
        var normalized = query.ToLowerInvariant();
        
        // Remove extra whitespace
        normalized = string.Join(" ", normalized.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries));
        
        // Remove special characters except spaces
        normalized = new string(normalized.Where(c => char.IsLetterOrDigit(c) || c == ' ').ToArray());
        
        return normalized.Trim();
    }

    private async Task UpdateRecentSearchAsync(Guid userId, string query, CancellationToken cancellationToken)
    {
        var existing = await _recentSearchRepository.GetByUserAndQueryAsync(userId, query, cancellationToken);
        
        if (existing != null)
        {
            await _recentSearchRepository.UpdateAsync(existing, cancellationToken);
        }
        else
        {
            var recentSearch = new RecentSearch
            {
                UserId = userId,
                NormalizedQuery = query
            };
            
            await _recentSearchRepository.AddAsync(recentSearch, cancellationToken);
        }
    }
}
