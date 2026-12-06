using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SearchService.API.DTOs.Search;
using SearchService.Application.Interfaces.Services;
using SearchService.Domain.Entities;

namespace SearchService.API.Controllers;

[ApiController]
[Route("api/v1/search")]
[EnableRateLimiting("api")]
public class SearchController : ControllerBase
{
    private readonly ISearchService _searchService;
    private readonly ILogger<SearchController> _logger;

    public SearchController(ISearchService searchService, ILogger<SearchController> logger)
    {
        _searchService = searchService;
        _logger = logger;
    }

    private static Guid? ParseUserId(System.Security.Claims.ClaimsPrincipal user)
    {
        var sub = user.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(sub)) return null;
        return Guid.TryParse(sub, out var id) ? id : null;
    }

    private static string? SanitizeSessionId(string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return null;
        var trimmed = sessionId.Trim();
        return trimmed.Length > 100 ? trimmed[..100] : trimmed;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<SearchResponse>> Search([FromQuery] SearchRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var query = new SearchQuery
            {
                Query = request.Q,
                Category = request.Category,
                Page = request.Page,
                PageSize = request.PageSize,
                UserId = User.Identity?.IsAuthenticated == true ? ParseUserId(User) : null,
                SessionId = SanitizeSessionId(Request.Headers["X-Session-Id"].FirstOrDefault())
            };

            var result = await _searchService.SearchAsync(query, cancellationToken);

            var response = new SearchResponse
            {
                Results = result.Documents.Select(d => new SearchResultItem
                {
                    Id = d.Id,
                    Title = d.Title,
                    Description = d.Description,
                    Category = d.Category,
                    TypeLabel = d.TypeLabel,
                    UrlPath = d.UrlPath,
                    IconKey = d.IconKey,
                    RankScore = d.PopularityScore
                }).ToList(),
                TotalCount = result.TotalCount,
                Page = result.Page,
                PageSize = result.PageSize,
                TotalPages = result.TotalPages,
                Facets = result.Facets,
                FuzzyFallbackUsed = result.FuzzyFallbackUsed,
                InterpretedQuery = result.InterpretedQuery
            };

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred during search");
            return StatusCode(500, new { error = "An error occurred while processing your search" });
        }
    }

    [HttpGet("suggestions")]
    [AllowAnonymous]
    public async Task<ActionResult<SuggestionResponse>> GetSuggestions([FromQuery] string q, [FromQuery] int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            var suggestions = await _searchService.GetSuggestionsAsync(q, limit, cancellationToken);
            
            return Ok(new SuggestionResponse
            {
                Suggestions = suggestions.ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting suggestions");
            return StatusCode(500, new { error = "An error occurred while getting suggestions" });
        }
    }

    [HttpGet("popular")]
    [AllowAnonymous]
    public async Task<ActionResult<PopularSearchResponse>> GetPopularSearches([FromQuery] int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            var popularSearches = await _searchService.GetPopularSearchesAsync(limit, cancellationToken);
            
            return Ok(new PopularSearchResponse
            {
                Items = popularSearches.Select(p => new PopularSearchItem
                {
                    Query = p.Query,
                    Count = p.Count
                }).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting popular searches");
            return StatusCode(500, new { error = "An error occurred while getting popular searches" });
        }
    }

    [HttpGet("recent")]
    [Authorize]
    public async Task<ActionResult<RecentSearchResponse>> GetRecentSearches([FromQuery] int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = ParseUserId(User);
            if (!userId.HasValue)
            {
                return Unauthorized(new { error = "Invalid or missing user ID" });
            }
            var recentSearches = await _searchService.GetRecentSearchesAsync(userId.Value, null, limit, cancellationToken);
            
            return Ok(new RecentSearchResponse
            {
                Items = recentSearches.Select(r => new RecentSearchItem
                {
                    Query = r.NormalizedQuery,
                    LastSearchedAt = r.LastSearchedAt
                }).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting recent searches");
            return StatusCode(500, new { error = "An error occurred while getting recent searches" });
        }
    }

    [HttpGet("facets")]
    [AllowAnonymous]
    public async Task<ActionResult<FacetResponse>> GetFacets([FromQuery] string? q, CancellationToken cancellationToken = default)
    {
        try
        {
            var facets = await _searchService.GetFacetsAsync(q, cancellationToken);
            
            return Ok(new FacetResponse
            {
                Facets = facets
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting facets");
            return StatusCode(500, new { error = "An error occurred while getting facets" });
        }
    }

    [HttpPost("events")]
    [AllowAnonymous]
    [EnableRateLimiting("anonymous-events")]
    public async Task<ActionResult> RecordSearchEvent([FromBody] SearchEventRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var searchEvent = new SearchEvent
            {
                SessionId = SanitizeSessionId(Request.Headers["X-Session-Id"].FirstOrDefault()),
                UserId = User.Identity?.IsAuthenticated == true ? ParseUserId(User) : null,
                NormalizedQuery = request.Query.ToLowerInvariant(),
                CategoryFilter = request.Category,
                ResultCount = request.ResultCount,
                SearchDurationMs = request.SearchDurationMs,
                FuzzyFallbackUsed = request.FuzzyFallbackUsed
            };

            await _searchService.RecordSearchEventAsync(searchEvent, cancellationToken);

            // Record click event if document was clicked
            if (request.ClickedDocumentId.HasValue)
            {
                await _searchService.RecordClickEventAsync(
                    searchEvent.Id,
                    request.ClickedDocumentId.Value,
                    request.ResultPosition,
                    cancellationToken);
            }

            return Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while recording search event");
            return StatusCode(500, new { error = "An error occurred while recording search event" });
        }
    }

    [HttpPost("history/view")]
    [AllowAnonymous]
    [EnableRateLimiting("anonymous-events")]
    public async Task<ActionResult> RecordPageView([FromBody] PageViewRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = User.Identity?.IsAuthenticated == true ? ParseUserId(User) : (Guid?)null;
            var sessionId = SanitizeSessionId(Request.Headers["X-Session-Id"].FirstOrDefault());

            await _searchService.RecordPageViewAsync(userId, sessionId, request.DocumentId, cancellationToken);

            return Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while recording page view");
            return StatusCode(500, new { error = "An error occurred while recording page view" });
        }
    }

    [HttpGet("history/viewed")]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<RecentlyViewedItem>>> GetRecentlyViewed([FromQuery] int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.Identity?.IsAuthenticated == true ? ParseUserId(User) : (Guid?)null;
            var sessionId = SanitizeSessionId(Request.Headers["X-Session-Id"].FirstOrDefault());

            // If no user ID and no session ID, return empty (don't allow anonymous access without session)
            if (!userId.HasValue && string.IsNullOrWhiteSpace(sessionId))
            {
                return Ok(Enumerable.Empty<RecentlyViewedItem>());
            }

            var items = await _searchService.GetRecentlyViewedAsync(userId, sessionId, limit, cancellationToken);

            return Ok(items);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting recently viewed items");
            return StatusCode(500, new { error = "An error occurred while getting recently viewed items" });
        }
    }

    [HttpDelete("history")]
    [Authorize]
    public async Task<ActionResult> ClearSearchHistory(CancellationToken cancellationToken)
    {
        try
        {
            var userId = ParseUserId(User);
            if (!userId.HasValue)
            {
                return Unauthorized(new { error = "Invalid or missing user ID" });
            }
            await _searchService.ClearSearchHistoryAsync(userId.Value, cancellationToken);

            return Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while clearing search history");
            return StatusCode(500, new { error = "An error occurred while clearing search history" });
        }
    }
}
