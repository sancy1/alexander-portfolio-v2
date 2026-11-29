// File: BlogService.Infrastructure/Services/MediaService.cs
// layer:    Infrastructure / Services
// purpose:  Blog media asset persistence + ImageKit orchestration (S29).

using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BlogService.Infrastructure.Services;

public sealed class MediaService
{
    private readonly AppDbContext _db;
    private readonly ImageKitService _imageKit;

    public MediaService(AppDbContext db, ImageKitService imageKit)
    {
        _db = db;
        _imageKit = imageKit;
    }

    /// <summary>Upload + persist. Returns the asset, or null on validation/provider failure.</summary>
    public async Task<(MediaAsset? Asset, string? Error)> UploadAsync(
        Guid ownerId, Stream content, string fileName, string contentType, long length,
        string? altText, CancellationToken ct = default)
    {
        if (!ImageKitService.IsAllowedContentType(contentType)) return (null, "unsupported_type");
        if (length <= 0 || length > ImageKitService.MaxFileSizeBytes) return (null, "file_too_large");

        var safeName = ImageKitService.SanitizeFileName(fileName);
        var result = await _imageKit.UploadAsync(content, safeName, contentType, length, altText, ct);
        if (!result.Success) return (null, result.Error ?? "upload_failed");

        var asset = new MediaAsset
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            FileName = safeName,
            ContentType = contentType,
            FileSize = length,
            ImageKitFileId = result.FileId!,
            Url = result.Url!,
            ThumbnailUrl = result.ThumbnailUrl,
            Folder = "blog",
            AltText = altText,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        _db.MediaAssets.Add(asset);
        await _db.SaveChangesAsync(ct);
        return (asset, null);
    }

    /// <summary>List owner's active assets.</summary>
    public async Task<IReadOnlyList<MediaAsset>> ListAsync(Guid ownerId, int limit, CancellationToken ct = default)
        => await _db.MediaAssets.AsNoTracking()
            .Where(m => m.OwnerId == ownerId && m.IsActive && m.DeletedAt == null)
            .OrderByDescending(m => m.CreatedAt)
            .Take(Math.Clamp(limit, 1, 100))
            .ToListAsync(ct);

    /// <summary>Soft-delete own asset + best-effort ImageKit delete.</summary>
    public async Task<bool> DeleteAsync(Guid assetId, Guid ownerId, CancellationToken ct = default)
    {
        var asset = await _db.MediaAssets
            .FirstOrDefaultAsync(m => m.Id == assetId && m.OwnerId == ownerId && m.DeletedAt == null, ct);
        if (asset is null) return false;

        asset.DeletedAt = DateTime.UtcNow;
        asset.IsActive = false;
        await _db.SaveChangesAsync(ct);
        await _imageKit.DeleteAsync(asset.ImageKitFileId, ct);
        return true;
    }
}
