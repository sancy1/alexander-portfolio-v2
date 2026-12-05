namespace SearchService.API.DTOs.Search;

public class SearchRequest
{
    public string Q { get; set; } = string.Empty;
    public string? Category { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class SearchResponse
{
    public List<SearchResultItem> Results { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public Dictionary<string, int> Facets { get; set; } = new();
    public bool FuzzyFallbackUsed { get; set; }
    public string? InterpretedQuery { get; set; }
}

public class SearchResultItem
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty;
    public string TypeLabel { get; set; } = string.Empty;
    public string UrlPath { get; set; } = string.Empty;
    public string? IconKey { get; set; }
    public decimal RankScore { get; set; }
}

public class SuggestionResponse
{
    public List<string> Suggestions { get; set; } = new();
}

public class PopularSearchResponse
{
    public List<PopularSearchItem> Items { get; set; } = new();
}

public class PopularSearchItem
{
    public string Query { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class RecentSearchResponse
{
    public List<RecentSearchItem> Items { get; set; } = new();
}

public class RecentSearchItem
{
    public string Query { get; set; } = string.Empty;
    public DateTime LastSearchedAt { get; set; }
}

public class FacetResponse
{
    public Dictionary<string, int> Facets { get; set; } = new();
}

public class SearchEventRequest
{
    public string Query { get; set; } = string.Empty;
    public string? Category { get; set; }
    public int? ResultCount { get; set; }
    public int? SearchDurationMs { get; set; }
    public bool FuzzyFallbackUsed { get; set; }
    public Guid? ClickedDocumentId { get; set; }
    public int? ResultPosition { get; set; }
}

public class PageViewRequest
{
    public Guid DocumentId { get; set; }
}
