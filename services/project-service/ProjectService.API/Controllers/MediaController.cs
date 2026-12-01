// File: ProjectService.API/Controllers/MediaController.cs
// Purpose: Admin-only media upload/list/delete for project assets
//          (screenshots, demo images) hosted on ImageKit.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectService.Application.Interfaces;
using ProjectService.Infrastructure.Services;

namespace ProjectService.API.Controllers;

[ApiController]
[Route("api/v1/admin/media")]
[Authorize(Policy = "Admin")]
[Produces("application/json")]
public sealed class MediaController : ControllerBase
{
    private readonly MediaService _media;
    private readonly IAuthContext _auth;

    public MediaController(MediaService media, IAuthContext auth)
    {
        _media = media;
        _auth = auth;
    }

    /// <summary>POST /api/v1/admin/media/upload — multipart file upload to ImageKit.</summary>
    [HttpPost("upload")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Upload(IFormFile file, [FromForm] string? altText, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "file_required" });

        await using var stream = file.OpenReadStream();
        var (asset, error) = await _media.UploadAsync(
            _auth.Current.UserId, stream, file.FileName, file.ContentType, file.Length, altText, ct);

        if (asset is null)
            return BadRequest(new { error = error ?? "upload_failed" });

        return Ok(new
        {
            id = asset.Id,
            fileName = asset.FileName,
            url = asset.Url,
            thumbnailUrl = asset.ThumbnailUrl,
            contentType = asset.ContentType,
            fileSize = asset.FileSize,
            altText = asset.AltText,
        });
    }

    /// <summary>GET /api/v1/admin/media?limit= — list own uploaded assets.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] int limit = 50, CancellationToken ct = default)
    {
        var assets = await _media.ListAsync(_auth.Current.UserId, limit, ct);
        return Ok(new
        {
            items = assets.Select(a => new
            {
                id = a.Id,
                fileName = a.FileName,
                url = a.Url,
                thumbnailUrl = a.ThumbnailUrl,
                contentType = a.ContentType,
                fileSize = a.FileSize,
                altText = a.AltText,
                createdAt = a.CreatedAt,
            }),
        });
    }

    /// <summary>DELETE /api/v1/admin/media/{id} — soft-delete + ImageKit cleanup.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var deleted = await _media.DeleteAsync(id, _auth.Current.UserId, ct);
        return deleted ? Ok(new { id }) : NotFound(new { error = "not_found" });
    }
}
