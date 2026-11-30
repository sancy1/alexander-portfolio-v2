// File: RecordService.API/Controllers/MediaController.cs
// layer:    API / Controllers
// purpose:  JWT-side file uploads for the community record — resume PDFs,
//           certificates, project attachments, images (ImageKit folder "record").

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RecordService.Application.Interfaces;
using RecordService.Infrastructure.Services;

namespace RecordService.API.Controllers;

[ApiController]
[Route("api/v1/record/me/media")]
[Authorize]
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

    private static object ToDto(Domain.Entities.MediaAsset m) => new
    {
        id = m.Id, fileName = m.FileName, contentType = m.ContentType, fileSize = m.FileSize,
        url = m.Url, thumbnailUrl = m.ThumbnailUrl, altText = m.AltText, createdAt = m.CreatedAt,
    };

    /// <summary>List the current user's uploaded files.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] int limit = 50, CancellationToken ct = default)
    {
        var items = await _media.ListAsync(_auth.Current.UserId, limit, ct);
        return Ok(new { items = items.Select(ToDto) });
    }

    /// <summary>
    /// Upload a file (jpeg/png/gif/webp/pdf/markdown, max 10 MB).
    /// Used for resume files, certificates, project attachments.
    /// </summary>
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

    /// <summary>Delete own file asset.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var ok = await _media.DeleteAsync(id, _auth.Current.UserId, ct);
        return ok ? NoContent() : NotFound(new { error = "not_found" });
    }
}
