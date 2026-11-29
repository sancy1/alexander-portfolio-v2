// File: BlogService.API/Controllers/External/ExternalMediaController.cs
// layer:    API / Controllers
// purpose:  External media API — ImageKit-hosted uploads (S29).

using BlogService.API.Security;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;

namespace BlogService.API.Controllers.External;

[ApiController]
[Route("api/v1/external/media")]
public sealed class ExternalMediaController : ExternalControllerBase
{
    private readonly MediaService _media;

    public ExternalMediaController(IApiKeyContext apiKey, IdempotencyService idempotency, MediaService media)
        : base(apiKey, idempotency) => _media = media;

    private static object ToDto(BlogService.Domain.Entities.MediaAsset m) => new
    {
        id = m.Id, fileName = m.FileName, contentType = m.ContentType, fileSize = m.FileSize,
        url = m.Url, thumbnailUrl = m.ThumbnailUrl, altText = m.AltText, createdAt = m.CreatedAt,
    };

    /// <summary>List the key owner's media assets.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List([FromQuery] int limit = 50, CancellationToken ct = default)
    {
        if (RequireScope("media:read") is { } denied) return denied;
        var items = await _media.ListAsync(UserId, limit, ct);
        return Ok(new { items = items.Select(ToDto) });
    }

    /// <summary>Upload an image (jpeg/png/gif/webp, max 10 MB) to ImageKit folder "blog".</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Upload(IFormFile file, [FromForm] string? altText = null, CancellationToken ct = default)
    {
        if (RequireScope("media:upload") is { } denied) return denied;
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "file is required" });

        return await IdempotentAsync(async () =>
        {
            await using var stream = file.OpenReadStream();
            var (asset, error) = await _media.UploadAsync(
                UserId, stream, file.FileName, file.ContentType ?? "", file.Length, altText, ct);
            return asset is null
                ? (StatusCodes.Status400BadRequest, (object)new { error })
                : (StatusCodes.Status201Created, ToDto(asset));
        }, ct);
    }

    /// <summary>Delete own media asset (soft-delete + ImageKit delete).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (RequireScope("media:delete") is { } denied) return denied;

        return await IdempotentAsync(async () =>
        {
            var ok = await _media.DeleteAsync(id, UserId, ct);
            return ok
                ? (StatusCodes.Status204NoContent, (object)new { })
                : (StatusCodes.Status404NotFound, (object)new { error = "not_found" });
        }, ct);
    }
}
