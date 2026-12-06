using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SearchService.API.DTOs.ContentType;
using SearchService.Application.Interfaces.Services;
using SearchService.Domain.Entities;

namespace SearchService.API.Controllers;

[ApiController]
[Route("api/v1/search/content-types")]
[EnableRateLimiting("api")]
public class ContentTypeController : ControllerBase
{
    private readonly IContentTypeService _contentTypeService;
    private readonly ILogger<ContentTypeController> _logger;

    public ContentTypeController(IContentTypeService contentTypeService, ILogger<ContentTypeController> logger)
    {
        _contentTypeService = contentTypeService;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<ContentTypeResponse>>> GetAll([FromQuery] bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        try
        {
            var contentTypes = await _contentTypeService.GetAllAsync(activeOnly, cancellationToken);
            
            return Ok(contentTypes.Select(ct => new ContentTypeResponse
            {
                Id = ct.Id,
                ServiceName = ct.ServiceName,
                EntityType = ct.EntityType,
                Category = ct.Category,
                TypeLabel = ct.TypeLabel,
                IconKey = ct.IconKey,
                UrlPattern = ct.UrlPattern,
                IsActive = ct.IsActive,
                RegisteredAt = ct.RegisteredAt
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting content types");
            return StatusCode(500, new { error = "An error occurred while getting content types" });
        }
    }

    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<ActionResult<ContentTypeResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var contentType = await _contentTypeService.GetByIdAsync(id, cancellationToken);
            
            if (contentType == null)
            {
                return NotFound(new { error = "Content type not found" });
            }

            return Ok(new ContentTypeResponse
            {
                Id = contentType.Id,
                ServiceName = contentType.ServiceName,
                EntityType = contentType.EntityType,
                Category = contentType.Category,
                TypeLabel = contentType.TypeLabel,
                IconKey = contentType.IconKey,
                UrlPattern = contentType.UrlPattern,
                IsActive = contentType.IsActive,
                RegisteredAt = contentType.RegisteredAt
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting content type");
            return StatusCode(500, new { error = "An error occurred while getting content type" });
        }
    }

    [HttpPost]
    [Authorize(Roles = "Admin,Service")]
    public async Task<ActionResult<ContentTypeResponse>> Register([FromBody] RegisterContentTypeRequest request, CancellationToken cancellationToken)
    {
        try
        {
            // Validate input formats
            if (string.IsNullOrWhiteSpace(request.ServiceName) || !System.Text.RegularExpressions.Regex.IsMatch(request.ServiceName, @"^[a-z0-9-]+$"))
            {
                return BadRequest(new { error = "ServiceName must be lowercase alphanumeric with hyphens only" });
            }

            if (string.IsNullOrWhiteSpace(request.EntityType) || !System.Text.RegularExpressions.Regex.IsMatch(request.EntityType, @"^[a-z0-9-]+$"))
            {
                return BadRequest(new { error = "EntityType must be lowercase alphanumeric with hyphens only" });
            }

            if (string.IsNullOrWhiteSpace(request.Category) || request.Category.Length > 50)
            {
                return BadRequest(new { error = "Category is required and must be at most 50 characters" });
            }

            if (string.IsNullOrWhiteSpace(request.TypeLabel) || request.TypeLabel.Length > 50)
            {
                return BadRequest(new { error = "TypeLabel is required and must be at most 50 characters" });
            }

            var contentType = new SearchContentType
            {
                ServiceName = request.ServiceName,
                EntityType = request.EntityType,
                Category = request.Category,
                TypeLabel = request.TypeLabel,
                IconKey = request.IconKey,
                UrlPattern = request.UrlPattern,
                IsActive = true
            };

            var registered = await _contentTypeService.RegisterAsync(contentType, cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id = registered.Id }, new ContentTypeResponse
            {
                Id = registered.Id,
                ServiceName = registered.ServiceName,
                EntityType = registered.EntityType,
                Category = registered.Category,
                TypeLabel = registered.TypeLabel,
                IconKey = registered.IconKey,
                UrlPattern = registered.UrlPattern,
                IsActive = registered.IsActive,
                RegisteredAt = registered.RegisteredAt
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while registering content type");
            return StatusCode(500, new { error = "An error occurred while registering content type" });
        }
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin,Service")]
    public async Task<ActionResult<ContentTypeResponse>> Update(Guid id, [FromBody] UpdateContentTypeRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var contentType = await _contentTypeService.GetByIdAsync(id, cancellationToken);
            
            if (contentType == null)
            {
                return NotFound(new { error = "Content type not found" });
            }

            if (request.Category != null) contentType.Category = request.Category;
            if (request.TypeLabel != null) contentType.TypeLabel = request.TypeLabel;
            if (request.IconKey != null) contentType.IconKey = request.IconKey;
            if (request.UrlPattern != null) contentType.UrlPattern = request.UrlPattern;
            if (request.IsActive.HasValue) contentType.IsActive = request.IsActive.Value;

            await _contentTypeService.UpdateAsync(contentType, cancellationToken);

            return Ok(new ContentTypeResponse
            {
                Id = contentType.Id,
                ServiceName = contentType.ServiceName,
                EntityType = contentType.EntityType,
                Category = contentType.Category,
                TypeLabel = contentType.TypeLabel,
                IconKey = contentType.IconKey,
                UrlPattern = contentType.UrlPattern,
                IsActive = contentType.IsActive,
                RegisteredAt = contentType.RegisteredAt
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while updating content type");
            return StatusCode(500, new { error = "An error occurred while updating content type" });
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var contentType = await _contentTypeService.GetByIdAsync(id, cancellationToken);
            
            if (contentType == null)
            {
                return NotFound(new { error = "Content type not found" });
            }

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
