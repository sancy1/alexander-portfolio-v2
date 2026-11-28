// filepath: LandingPageService.API/Controllers/MediaController.cs
// layer:    API / Controllers
// purpose:  Media asset management endpoints with real database persistence

using LandingPageService.API.DTOs;
using LandingPageService.Application.Interfaces.Messaging;
using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Persistence;
using LandingPageService.Infrastructure.Repositories;
using LandingPageService.Infrastructure.Resilience;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LandingPageService.API.Controllers;

/// <summary>
/// Media asset management endpoints.
/// GET endpoints are public, POST/DELETE require Admin JWT.
/// </summary>
[ApiController]
[Route("api/v1/media")]
[Produces("application/json")]
public sealed class MediaController : ControllerBase
{
    private readonly IMediaRepository _mediaRepository;
    private readonly ILogger<MediaController> _logger;
    private readonly IOutboxEmitter _outboxEmitter;
    private readonly AppDbContext _dbContext;

    /// <summary>Creates the media controller.</summary>
    /// <param name="mediaRepository">The media repository.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="outboxEmitter">The outbox emitter for staging events.</param>
    /// <param name="dbContext">The database context.</param>
    public MediaController(
        IMediaRepository mediaRepository,
        ILogger<MediaController> logger,
        IOutboxEmitter outboxEmitter,
        AppDbContext dbContext)
    {
        _mediaRepository = mediaRepository;
        _logger = logger;
        _outboxEmitter = outboxEmitter;
        _dbContext = dbContext;
    }

    /// <summary>
    /// GET /api/v1/media - returns all media assets.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var assets = await _mediaRepository.GetActiveAsync(ct);
        var result = assets.Select(m => new MediaAssetDto
        {
            Id = m.Id,
            FileName = m.FileName,
            ContentType = m.ContentType,
            FileSize = m.FileSize,
            StorageProvider = m.StorageProvider,
            PublicUrl = m.PublicUrl,
            Category = m.Category,
            AltText = m.AltText,
            IsActive = m.IsActive,
            CreatedAt = m.CreatedAt
        });

        return Ok(result);
    }

    /// <summary>
    /// GET /api/v1/media/{id} - returns a specific media asset.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var asset = await _mediaRepository.GetByIdAsync(id, ct);
        if (asset == null)
        {
            return NotFound(new { error = "Media asset not found" });
        }

        return Ok(new MediaAssetDto
        {
            Id = asset.Id,
            FileName = asset.FileName,
            ContentType = asset.ContentType,
            FileSize = asset.FileSize,
            StorageProvider = asset.StorageProvider,
            PublicUrl = asset.PublicUrl,
            Category = asset.Category,
            AltText = asset.AltText,
            IsActive = asset.IsActive,
            CreatedAt = asset.CreatedAt
        });
    }

    /// <summary>
    /// GET /api/v1/media/category/{category} - returns media assets by category.
    /// </summary>
    [HttpGet("category/{category}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByCategory(string category, CancellationToken ct)
    {
        var assets = await _mediaRepository.GetByCategoryAsync(category, ct);
        var result = assets.Select(m => new MediaAssetDto
        {
            Id = m.Id,
            FileName = m.FileName,
            ContentType = m.ContentType,
            FileSize = m.FileSize,
            StorageProvider = m.StorageProvider,
            PublicUrl = m.PublicUrl,
            Category = m.Category,
            AltText = m.AltText,
            IsActive = m.IsActive,
            CreatedAt = m.CreatedAt
        });

        return Ok(result);
    }

    /// <summary>
    /// POST /api/v1/media - uploads a new media asset (Admin only).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "Admin")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Upload([FromForm] UploadMediaRequest request, CancellationToken ct = default)
    {
        if (request?.File == null || request.File.Length == 0)
        {
            return BadRequest(new { error = "No file provided" });
        }

        var file = request.File;
        var category = request.Category ?? "image";
        var altText = request.AltText;
        var userId = GetUserId() ?? Guid.Empty;
        var userType = User.FindFirst("userType")?.Value ?? "admin";

        // Validate file type (images only). SVG is excluded: it can embed scripts
        // and is a stored-XSS vector if ever served inline.
        var allowedTypes = new[] { "image/jpeg", "image/png", "image/gif", "image/webp" };
        if (string.IsNullOrWhiteSpace(file.ContentType) ||
            !allowedTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
        {
            return BadRequest(new { error = "Unsupported file type. Only images are allowed." });
        }

        // Validate file size (max 5 MB)
        const long maxFileSize = 5 * 1024 * 1024;
        if (file.Length > maxFileSize)
        {
            return BadRequest(new { error = "File size exceeds the 5 MB limit." });
        }

        // Sanitize filename to prevent path traversal / stored XSS
        var safeFileName = Path.GetFileName(file.FileName);
        safeFileName = string.Concat(safeFileName.Where(c => char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_'));
        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            safeFileName = $"upload-{Guid.NewGuid():N}";
        }

        // Check if file already exists
        if (await _mediaRepository.ExistsAsync(safeFileName, ct))
        {
            return BadRequest(new { error = "File with this name already exists" });
        }

        // For now, we'll store metadata only. In production, you'd upload to ImageKit/S3
        var asset = new MediaAsset
        {
            FileName = safeFileName,
            ContentType = file.ContentType,
            FileSize = file.Length,
            StorageProvider = "local", // Would be "imagekit" or "s3" in production
            StoragePath = $"/uploads/{safeFileName}",
            PublicUrl = $"https://example.com/media/{safeFileName}", // Would be actual CDN URL
            Category = category,
            AltText = altText,
            IsActive = true,
            UploadedBy = userId
        };

        MediaAsset? created = null;
        await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            created = await _mediaRepository.CreateAsync(asset, ct);
            _logger.LogInformation("Media file uploaded by admin {UserId}: {FileName}", User.Identity?.Name, file.FileName);

            // Emit event for notification-service
            var payload = new
            {
                mediaId = created.Id,
                fileName = created.FileName,
                contentType = created.ContentType,
                fileSize = created.FileSize,
                category = created.Category,
                uploadedBy = userId,
                timestamp = DateTime.UtcNow
            };

            await _outboxEmitter.EmitAsync(
                userId: userId,
                userType: userType,
                eventType: "media.uploaded",
                routingKey: "media.uploaded",
                payload: payload,
                priority: "normal",
                ct: ct);

            await _dbContext.SaveChangesAsync(ct);
        });

        if (created == null)
        {
            return StatusCode(500, new { error = "Failed to create media asset" });
        }

        return Ok(new MediaAssetDto
        {
            Id = created.Id,
            FileName = created.FileName,
            ContentType = created.ContentType,
            FileSize = created.FileSize,
            StorageProvider = created.StorageProvider,
            PublicUrl = created.PublicUrl,
            Category = created.Category,
            AltText = created.AltText,
            IsActive = created.IsActive,
            CreatedAt = created.CreatedAt
        });
    }

    /// <summary>
    /// DELETE /api/v1/media/{id} - deletes a media asset (Admin only).
    /// </summary>
    [HttpDelete("{id}")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = GetUserId() ?? Guid.Empty;
        var userType = User.FindFirst("userType")?.Value ?? "admin";
        var deleted = false;

        await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            deleted = await _mediaRepository.DeleteAsync(id, ct);
            if (!deleted)
            {
                return;
            }

            _logger.LogInformation("Media asset {MediaId} deleted by admin {UserId}", id, User.Identity?.Name);

            // Emit event for notification-service
            var payload = new
            {
                mediaId = id,
                deletedBy = userId,
                timestamp = DateTime.UtcNow
            };

            await _outboxEmitter.EmitAsync(
                userId: userId,
                userType: userType,
                eventType: "media.deleted",
                routingKey: "media.deleted",
                payload: payload,
                priority: "high", // High priority for deletions
                ct: ct);

            await _dbContext.SaveChangesAsync(ct);
        });

        if (!deleted)
        {
            return NotFound(new { error = "Media asset not found" });
        }

        return Ok(new { message = "Media asset deleted successfully" });
    }

    private Guid? GetUserId()
    {
        // Try multiple claim types that might contain the user ID
        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                       ?? User.FindFirst("sub")?.Value
                       ?? User.FindFirst("userId")?.Value
                       ?? User.FindFirst("nameid")?.Value;
        
        if (Guid.TryParse(userIdClaim, out var userId))
        {
            return userId;
        }
        return null;
    }
}
