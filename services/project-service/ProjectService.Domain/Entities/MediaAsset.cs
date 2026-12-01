// File: ProjectService.Domain/Entities/MediaAsset.cs
// layer:    Domain / Entities
// purpose:  Project media asset metadata — files hosted on ImageKit (folder "projects").

namespace ProjectService.Domain.Entities;

/// <summary>A media asset uploaded to ImageKit on behalf of the project admin (screenshots, demo assets).</summary>
public sealed class MediaAsset
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }                    // Admin user id (logical ref)
    public string FileName { get; set; } = string.Empty; // sanitized original name
    public string ContentType { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string ImageKitFileId { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;      // public delivery URL
    public string? ThumbnailUrl { get; set; }
    public string Folder { get; set; } = "projects";
    public string? AltText { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}
