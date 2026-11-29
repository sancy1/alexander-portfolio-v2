// File: BlogService.API/Controllers/MediaController.cs
// layer:    API / Controllers
// purpose:  JWT-side media uploads for the blog editor (S29 media, editor UX).
//           Same ImageKit pipeline as the external API — owner = JWT user.

using BlogService.Application.Interfaces;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BlogService.API.Controllers;

[ApiController]
[Route("api/v1/blog/me/media")]
[Authorize(Policy = "UserOrAdmin")]
[Produces("application/json")]
public sealed class MediaController : ControllerBase
{
    private readonly IAuthContext _auth;
    private readonly MediaService _media;

    public MediaController(IAuthContext auth, MediaService media)
    {
        _auth = auth;
        _media = media;
    }

    private static object ToDto(BlogService.Domain.Entities.MediaAsset m) => new
    {
        id = m.Id, fileName = m.FileName, contentType = m.ContentType, fileSize = m.FileSize,
        url = m.Url, thumbnailUrl = m.ThumbnailUrl, altText = m.AltText, createdAt = m.CreatedAt,
    };

    /// <summary>List the current user's media assets.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] int limit = 50, CancellationToken ct = default)
    {
        var items = await _media.ListAsync(_auth.Current.UserId, limit, ct);
        return Ok(new { items = items.Select(ToDto) });
    }

    /// <summary>Upload an image for the editor (jpeg/png/gif/webp, max 10 MB).</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Upload(IFormFile file, [FromForm] string? altText = null, CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "file is required" });

        await using var stream = file.OpenReadStream();
        var (asset, error) = await _media.UploadAsync(
            _auth.Current.UserId, stream, file.FileName, file.ContentType ?? "", file.Length, altText, ct);
        return asset is null
            ? BadRequest(new { error })
            : StatusCode(StatusCodes.Status201Created, ToDto(asset));
    }

    /// <summary>Delete own media asset.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var ok = await _media.DeleteAsync(id, _auth.Current.UserId, ct);
        return ok ? NoContent() : NotFound(new { error = "not_found" });
    }
}
