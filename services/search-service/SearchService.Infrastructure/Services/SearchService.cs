using SearchService.Application.Interfaces.Repositories;
using SearchService.Application.Interfaces.Services;
using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Services;

public class SearchService : ISearchService
{
    private const int MaxQueryLength = 200;
    private const int MaxPageSize = 100;
    private const double DefaultSimilarityThreshold = 0.3;
    private const double FallbackSimilarityThreshold = 0.15;

    private readonly ISearchDocumentRepository _documentRepository;
    private readonly ISearchEventRepository _eventRepository;
    private readonly ISearchIndexOutboxRepository _outboxRepository;
    private readonly ISearchClickEventRepository _clickEventRepository;
    private readonly IRecentSearchRepository _recentSearchRepository;
    private readonly IRecentlyViewedRepository _recentlyViewedRepository;
    private readonly ISearchSynonymRepository _synonymRepository;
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
        ISearchSynonymRepository synonymRepository,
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
        _synonymRepository = synonymRepository;
        _rankingService = rankingService;
        _facetService = facetService;
        _suggestionService = suggestionService;
    }

    public async Task<SearchResult> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;

        // Validate and clamp inputs
        var rawQuery = (query.Query ?? string.Empty).Trim();
        if (rawQuery.Length > MaxQueryLength)
        {
            rawQuery = rawQuery[..MaxQueryLength];
        }
        query.Page = Math.Max(1, query.Page);
        query.PageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);

        // Normalize query and expand with synonyms
        var normalizedQuery = NormalizeQuery(rawQuery);
        var expandedQuery = await ExpandWithSynonymsAsync(normalizedQuery, query.Category, cancellationToken);

        var searchQuery = string.IsNullOrWhiteSpace(expandedQuery) ? normalizedQuery : expandedQuery;

        // Use database-level search with PostgreSQL FTS and fuzzy matching
        var documents = (await _documentRepository.SearchWithFuzzyAsync(
            searchQuery,
            query.Category,
            query.Page,
            query.PageSize,
            DefaultSimilarityThreshold,
            cancellationToken)).ToList();

        var fuzzyFallbackUsed = false;

        // Zero-result fallback: retry with a lower similarity threshold
        if (documents.Count == 0 && !string.IsNullOrWhiteSpace(searchQuery) && query.Page == 1)
        {
            documents = (await _documentRepository.SearchWithFuzzyAsync(
                searchQuery,
                query.Category,
                query.Page,
                query.PageSize,
                FallbackSimilarityThreshold,
                cancellationToken)).ToList();

            fuzzyFallbackUsed = documents.Count > 0;
        }

        var totalCount = await _documentRepository.CountWithFuzzyAsync(
            searchQuery,
            query.Category,
            fuzzyFallbackUsed ? FallbackSimilarityThreshold : DefaultSimilarityThreshold,
            cancellationToken);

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
            FuzzyFallbackUsed = fuzzyFallbackUsed
        };

        await _eventRepository.AddAsync(searchEvent, cancellationToken);

        // Update recent searches if user is authenticated
        if (query.UserId.HasValue)
        {
            await UpdateRecentSearchAsync(query.UserId.Value, normalizedQuery, cancellationToken);
        }

        return new SearchResult
        {
            Documents = documents,
            TotalCount = totalCount,
            Page = query.Page,
            PageSize = query.PageSize,
            Facets = facets,
            FuzzyFallbackUsed = fuzzyFallbackUsed,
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
        
        // Use database-level fuzzy search to get matching documents
        var documents = await _documentRepository.SearchWithFuzzyAsync(normalizedQuery, null, 1, limit * 2, DefaultSimilarityThreshold, cancellationToken);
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

    public async Task<IEnumerable<RecentlyViewedItem>> GetRecentlyViewedAsync(Guid? userId, string? sessionId, int limit = 10, CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 50);

        IEnumerable<RecentlyViewed> views;
        if (userId.HasValue)
        {
            views = await _recentlyViewedRepository.GetByUserIdAsync(userId.Value, limit, cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(sessionId))
        {
            views = await _recentlyViewedRepository.GetBySessionIdAsync(sessionId, limit, cancellationToken);
        }
        else
        {
            return Enumerable.Empty<RecentlyViewedItem>();
        }

        var documentIds = views.Select(v => v.DocumentId).Distinct().ToList();
        var documents = (await _documentRepository.GetByIdsAsync(documentIds, cancellationToken))
            .ToDictionary(d => d.Id);

        return views
            .Where(v => documents.ContainsKey(v.DocumentId))
            .Select(v =>
            {
                var doc = documents[v.DocumentId];
                return new RecentlyViewedItem
                {
                    DocumentId = doc.Id,
                    Title = doc.Title,
                    UrlPath = doc.UrlPath,
                    Category = doc.Category,
                    TypeLabel = doc.TypeLabel,
                    IconKey = doc.IconKey,
                    ViewedAt = v.ViewedAt
                };
            });
    }

    private async Task<string> ExpandWithSynonymsAsync(string normalizedQuery, string? category, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(normalizedQuery))
        {
            return normalizedQuery;
        }

        var synonyms = await _synonymRepository.GetActiveAsync(cancellationToken);
        if (!synonyms.Any())
        {
            return normalizedQuery;
        }

        var terms = normalizedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var expanded = new HashSet<string>(terms, StringComparer.OrdinalIgnoreCase);

        foreach (var term in terms)
        {
            foreach (var synonym in synonyms)
            {
                // Category-scoped synonyms only apply when the search category matches
                if (synonym.Category != null && !string.Equals(synonym.Category, category, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var matchesTerm = string.Equals(synonym.Term, term, StringComparison.OrdinalIgnoreCase)
                    || synonym.Synonyms.Any(s => string.Equals(s, term, StringComparison.OrdinalIgnoreCase));

                if (matchesTerm)
                {
                    foreach (var s in synonym.Synonyms)
                    {
                        if (!string.IsNullOrWhiteSpace(s))
                        {
                            expanded.Add(s.Trim().ToLowerInvariant());
                        }
                    }
                }
            }
        }

        return string.Join(" ", expanded);
    }

    private string NormalizeQuery(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return string.Empty;
        }

        // Convert to lowercase (handles Unicode)
        var normalized = query.ToLowerInvariant();
        
        // Remove extra whitespace
        normalized = string.Join(" ", normalized.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries));
        
        // Remove special characters but preserve Unicode letters and digits
        // char.IsLetterOrDigit handles Unicode characters properly
        normalized = new string(normalized.Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_').ToArray());
        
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
