// filepath: LandingPageService.API/DTOs/MediaDtos.cs
// layer:    API / DTOs
// purpose:  Data transfer objects for media management

using Microsoft.AspNetCore.Http;

namespace LandingPageService.API.DTOs;

/// <summary>
/// DTO for media asset responses.
/// </summary>
public sealed class MediaAssetDto
{
    /// <summary>Asset ID.</summary>
    public Guid Id { get; set; }

    /// <summary>Original filename.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>MIME type.</summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>File size in bytes.</summary>
    public long FileSize { get; set; }

    /// <summary>Storage provider.</summary>
    public string StorageProvider { get; set; } = string.Empty;

    /// <summary>Public URL.</summary>
    public string PublicUrl { get; set; } = string.Empty;

    /// <summary>Asset category.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Alt text.</summary>
    public string? AltText { get; set; }

    /// <summary>Whether this asset is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>When the asset was uploaded.</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// DTO for uploading media assets.
/// </summary>
public sealed class UploadMediaRequest
{
    /// <summary>The file to upload.</summary>
    public IFormFile File { get; set; } = null!;

    /// <summary>Asset category (image, video, document, avatar).</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Alt text for accessibility.</summary>
    public string? AltText { get; set; }
}
