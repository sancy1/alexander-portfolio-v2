using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SearchService.API.DTOs.Admin;
using SearchService.API.DTOs.ContentType;
using SearchService.Application.Interfaces.Services;
using SearchService.Domain.Entities;
using AnalyticsSummary = SearchService.Application.Interfaces.Services.AnalyticsSummary;
using ZeroResultQuery = SearchService.Application.Interfaces.Services.ZeroResultQuery;

namespace SearchService.API.Controllers;

[ApiController]
[Route("api/v1/admin/search")]
[EnableRateLimiting("api")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly IIndexingService _indexingService;
    private readonly ISearchService _searchService;
    private readonly IContentTypeService _contentTypeService;
    private readonly IAnalyticsService _analyticsService;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        IIndexingService indexingService,
        ISearchService searchService,
        IContentTypeService contentTypeService,
        IAnalyticsService analyticsService,
        ILogger<AdminController> logger)
    {
        _indexingService = indexingService;
        _searchService = searchService;
        _contentTypeService = contentTypeService;
        _analyticsService = analyticsService;
        _logger = logger;
    }

    [HttpGet("health")]
    public async Task<ActionResult<IndexingHealthResponse>> GetIndexingHealth(CancellationToken cancellationToken)
    {
        try
        {
            var health = await _indexingService.GetIndexingHealthAsync(cancellationToken);
            
            return Ok(new IndexingHealthResponse
            {
                TotalDocuments = health.TotalDocuments,
                DocumentsByCategory = health.DocumentsByCategory,
                PendingOutboxMessages = health.PendingOutboxMessages,
                FailedOutboxMessages = health.FailedOutboxMessages,
                LastReconciliation = health.LastReconciliation,
                LastSuccessfulIndexing = health.LastSuccessfulIndexing
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting indexing health");
            return StatusCode(500, new { error = "An error occurred while getting indexing health" });
        }
    }

    [HttpPost("reindex")]
    public async Task<ActionResult> Reindex([FromBody] ReindexRequest request, CancellationToken cancellationToken)
    {
        try
        {
            if (!string.IsNullOrEmpty(request.Category))
            {
                await _indexingService.ReindexCategoryAsync(request.Category, cancellationToken);
            }
            else if (!string.IsNullOrEmpty(request.EntityType) && request.EntityId.HasValue)
            {
                await _indexingService.ReindexDocumentAsync(request.EntityType, request.EntityId.Value, cancellationToken);
            }
            else
            {
                await _indexingService.ReindexAllAsync(cancellationToken);
            }

            return Ok(new { message = "Reindexing started successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while reindexing");
            return StatusCode(500, new { error = "An error occurred while reindexing" });
        }
    }

    [HttpPost("reindex/{entityType}/{entityId}")]
    public async Task<ActionResult> ReindexDocument(string entityType, Guid entityId, CancellationToken cancellationToken)
    {
        try
        {
            await _indexingService.ReindexDocumentAsync(entityType, entityId, cancellationToken);
            return Ok(new { message = "Document reindexing started successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while reindexing document");
            return StatusCode(500, new { error = "An error occurred while reindexing document" });
        }
    }

    [HttpGet("analytics")]
    public async Task<ActionResult<AnalyticsSummary>> GetAnalytics([FromQuery] DateTime? startDate = null, [FromQuery] DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        try
        {
            // Validate date range to prevent excessive queries
            if (startDate.HasValue && endDate.HasValue)
            {
                var range = endDate.Value - startDate.Value;
                if (range.TotalDays > 365)
                {
                    return BadRequest(new { error = "Date range cannot exceed 365 days" });
                }
                if (range.TotalDays < 0)
                {
                    return BadRequest(new { error = "End date must be after start date" });
                }
            }

            var summary = await _analyticsService.GetAnalyticsSummaryAsync(startDate, endDate, cancellationToken);
            return Ok(summary);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting analytics");
            return StatusCode(500, new { error = "An error occurred while getting analytics" });
        }
    }

    [HttpGet("zero-results")]
    public async Task<ActionResult<IEnumerable<ZeroResultQuery>>> GetZeroResultQueries([FromQuery] int limit = 50, [FromQuery] DateTime? startDate = null, [FromQuery] DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var zeroResultQueries = await _analyticsService.GetZeroResultQueriesAsync(limit, startDate, endDate, cancellationToken);
            return Ok(zeroResultQueries);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting zero result queries");
            return StatusCode(500, new { error = "An error occurred while getting zero result queries" });
        }
    }

    [HttpGet("content-types")]
    public async Task<ActionResult<IEnumerable<SearchContentType>>> GetContentTypes([FromQuery] bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        try
        {
            var contentTypes = await _contentTypeService.GetAllAsync(activeOnly, cancellationToken);
            return Ok(contentTypes);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting content types");
            return StatusCode(500, new { error = "An error occurred while getting content types" });
        }
    }

    [HttpPost("content-types")]
    public async Task<ActionResult<SearchContentType>> RegisterContentType([FromBody] RegisterContentTypeRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var contentType = new SearchContentType
            {
                ServiceName = request.ServiceName,
                EntityType = request.EntityType,
                Category = request.Category,
                TypeLabel = request.TypeLabel,
                IconKey = request.IconKey,
                UrlPattern = request.UrlPattern,
                IsActive = request.IsActive
            };

            var registered = await _contentTypeService.RegisterAsync(contentType, cancellationToken);
            return Ok(registered);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while registering content type");
            return StatusCode(500, new { error = "An error occurred while registering content type" });
        }
    }

    [HttpPut("content-types/{id}")]
    public async Task<ActionResult> UpdateContentType(Guid id, [FromBody] UpdateContentTypeRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var existing = await _contentTypeService.GetByIdAsync(id, cancellationToken);
            if (existing == null)
            {
                return NotFound(new { error = "Content type not found" });
            }

            if (request.Category != null) existing.Category = request.Category;
            if (request.TypeLabel != null) existing.TypeLabel = request.TypeLabel;
            if (request.IconKey != null) existing.IconKey = request.IconKey;
            if (request.UrlPattern != null) existing.UrlPattern = request.UrlPattern;
            if (request.IsActive.HasValue) existing.IsActive = request.IsActive.Value;
            existing.UpdatedAt = DateTime.UtcNow;

            await _contentTypeService.UpdateAsync(existing, cancellationToken);
            return Ok(existing);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while updating content type");
            return StatusCode(500, new { error = "An error occurred while updating content type" });
        }
    }

    [HttpDelete("content-types/{id}")]
    public async Task<ActionResult> DeleteContentType(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await _contentTypeService.DeleteAsync(id, cancellationToken);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while deleting content type");
            return StatusCode(500, new { error = "An error occurred while deleting content type" });
        }
    }
}
