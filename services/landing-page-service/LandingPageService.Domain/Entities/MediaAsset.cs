// filepath: LandingPageService.Domain/Entities/MediaAsset.cs
// layer:    Domain / Entities
// purpose:  Represents a media asset (image, video, document) uploaded to the landing page

namespace LandingPageService.Domain.Entities;

/// <summary>
/// A media asset uploaded to the landing page. Stores metadata about the file
/// and its storage location (ImageKit, local, etc.).
/// </summary>
public sealed class MediaAsset
{
    /// <summary>Primary key.</summary>
    public Guid Id { get; set; }

    /// <summary>Original filename.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>MIME type (image/jpeg, video/mp4, etc.).</summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>File size in bytes.</summary>
    public long FileSize { get; set; }

    /// <summary>Storage provider (imagekit, local, s3, etc.).</summary>
    public string StorageProvider { get; set; } = string.Empty;

    /// <summary>Storage path/key in the provider.</summary>
    public string StoragePath { get; set; } = string.Empty;

    /// <summary>Public URL to access the asset.</summary>
    public string PublicUrl { get; set; } = string.Empty;

    /// <summary>Asset category (image, video, document, avatar, etc.).</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Alt text for accessibility.</summary>
    public string? AltText { get; set; }

    /// <summary>Whether this asset is active/visible.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Version for optimistic concurrency.</summary>
    public int Version { get; set; } = 1;

    /// <summary>When the asset was uploaded.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>When the asset was last updated.</summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>User ID who uploaded this asset.</summary>
    public Guid? UploadedBy { get; set; }
}
