using SearchService.Application.Interfaces.Repositories;
using SearchService.Domain.Entities;

namespace SearchService.Tests;

public class FakeSearchEventRepository : ISearchEventRepository
{
    public List<SearchEvent> Events { get; } = new();

    public Task AddAsync(SearchEvent searchEvent, CancellationToken cancellationToken = default)
    {
        Events.Add(searchEvent);
        return Task.CompletedTask;
    }

    public Task<IEnumerable<PopularSearch>> GetPopularSearchesAsync(int limit, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<PopularSearch>>(Enumerable.Empty<PopularSearch>());

    public Task<IEnumerable<RecentSearch>> GetRecentSearchesAsync(Guid userId, int limit, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<RecentSearch>>(Enumerable.Empty<RecentSearch>());

    public Task<IEnumerable<SearchEvent>> GetZeroResultSearchesAsync(int limit, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchEvent>>(Enumerable.Empty<SearchEvent>());
}

public class FakeSearchClickEventRepository : ISearchClickEventRepository
{
    public List<SearchClickEvent> ClickEvents { get; } = new();

    public Task AddAsync(SearchClickEvent clickEvent, CancellationToken cancellationToken = default)
    {
        ClickEvents.Add(clickEvent);
        return Task.CompletedTask;
    }

    public Task<IEnumerable<SearchClickEvent>> GetBySearchEventIdAsync(Guid searchEventId, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchClickEvent>>(ClickEvents.Where(c => c.SearchEventId == searchEventId));

    public Task<IEnumerable<SearchClickEvent>> GetByDocumentIdAsync(Guid documentId, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchClickEvent>>(ClickEvents.Where(c => c.DocumentId == documentId));

    public Task<int> GetClickCountAsync(Guid documentId, CancellationToken cancellationToken = default)
        => Task.FromResult(ClickEvents.Count(c => c.DocumentId == documentId));
}

public class FakeRecentSearchRepository : IRecentSearchRepository
{
    public List<RecentSearch> RecentSearches { get; } = new();

    public Task AddAsync(RecentSearch recentSearch, CancellationToken cancellationToken = default)
    {
        RecentSearches.Add(recentSearch);
        return Task.CompletedTask;
    }

    public Task<IEnumerable<RecentSearch>> GetByUserIdAsync(Guid userId, int limit = 10, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<RecentSearch>>(RecentSearches.Where(r => r.UserId == userId).Take(limit));

    public Task DeleteByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        RecentSearches.RemoveAll(r => r.UserId == userId);
        return Task.CompletedTask;
    }

    public Task<RecentSearch?> GetByUserAndQueryAsync(Guid userId, string query, CancellationToken cancellationToken = default)
        => Task.FromResult(RecentSearches.FirstOrDefault(r => r.UserId == userId && r.NormalizedQuery == query));

    public Task UpdateAsync(RecentSearch recentSearch, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

public class FakeRecentlyViewedRepository : IRecentlyViewedRepository
{
    public List<RecentlyViewed> RecentlyViewed { get; } = new();

    public Task AddAsync(RecentlyViewed recentlyViewed, CancellationToken cancellationToken = default)
    {
        RecentlyViewed.Add(recentlyViewed);
        return Task.CompletedTask;
    }

    public Task<IEnumerable<RecentlyViewed>> GetByUserIdAsync(Guid userId, int limit = 10, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<RecentlyViewed>>(RecentlyViewed.Where(r => r.UserId == userId).Take(limit));

    public Task<IEnumerable<RecentlyViewed>> GetBySessionIdAsync(string sessionId, int limit = 10, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<RecentlyViewed>>(RecentlyViewed.Where(r => r.SessionId == sessionId).Take(limit));

    public Task DeleteByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        RecentlyViewed.RemoveAll(r => r.UserId == userId);
        return Task.CompletedTask;
    }

    public Task DeleteBySessionIdAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        RecentlyViewed.RemoveAll(r => r.SessionId == sessionId);
        return Task.CompletedTask;
    }
}

public class FakeSearchSynonymRepository : ISearchSynonymRepository
{
    public List<SearchSynonym> Synonyms { get; } = new();

    public Task<IEnumerable<SearchSynonym>> GetActiveAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchSynonym>>(Synonyms.Where(s => s.IsActive));

    public Task<IEnumerable<SearchSynonym>> GetByTermAsync(string term, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchSynonym>>(Synonyms.Where(s => s.IsActive && (s.Term == term || s.Synonyms.Contains(term))));

    public Task AddAsync(SearchSynonym synonym, CancellationToken cancellationToken = default)
    {
        Synonyms.Add(synonym);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SearchSynonym synonym, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Synonyms.RemoveAll(s => s.Id == id);
        return Task.CompletedTask;
    }
}
