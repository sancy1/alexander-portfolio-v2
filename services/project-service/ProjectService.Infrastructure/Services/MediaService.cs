// File: ProjectService.Infrastructure/Services/MediaService.cs
// layer:    Infrastructure / Services
// purpose:  Record media asset persistence + ImageKit orchestration (S29).

using ProjectService.Application.Interfaces.Messaging;
using ProjectService.Domain.Entities;
using ProjectService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ProjectService.Infrastructure.Services;

public sealed class MediaService
{
    private readonly AppDbContext _db;
    private readonly ImageKitService _imageKit;
    private readonly IOutboxEmitter _outbox;

    public MediaService(AppDbContext db, ImageKitService imageKit, IOutboxEmitter outbox)
    {
        _db = db;
        _imageKit = imageKit;
        _outbox = outbox;
    }

    /// <summary>Upload + persist. Returns the asset, or null on validation/provider failure.</summary>
    public async Task<(MediaAsset? Asset, string? Error)> UploadAsync(
        Guid ownerId, Stream content, string fileName, string contentType, long length,
        string? altText, CancellationToken ct = default)
    {
        if (!ImageKitService.IsAllowedContentType(contentType)) return (null, "unsupported_type");
        if (length <= 0 || length > ImageKitService.MaxFileSizeBytes) return (null, "file_too_large");
        // Admin-only service — no member-status check needed.

        // Buffer only the first 12 bytes for magic-byte sniff (S36), then stream the rest.
        // This prevents memory exhaustion from large uploads.
        var sniffBuffer = new byte[12];
        var sniffRead = await content.ReadAsync(sniffBuffer.AsMemory(0, sniffBuffer.Length), ct);
        if (sniffRead < 4 || !SniffMatches(sniffBuffer, sniffRead, contentType))
            return (null, "content_type_mismatch");

        // Reconstruct stream: prepend sniffed bytes back to the remaining content
        var combinedStream = new MemoryStream();
        await combinedStream.WriteAsync(sniffBuffer.AsMemory(0, sniffRead), ct);
        await content.CopyToAsync(combinedStream, ct);
        combinedStream.Position = 0;

        var safeName = ImageKitService.SanitizeFileName(fileName);
        var result = await _imageKit.UploadAsync(combinedStream, safeName, contentType, length, altText, ct);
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
            Folder = "projects",
            AltText = altText,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        _db.MediaAssets.Add(asset);
        await _outbox.EmitAsync(
            ownerId, "admin", "project.media.uploaded", "project.media.uploaded",
            new { assetId = asset.Id, fileName = asset.FileName, contentType = asset.ContentType, fileSize = asset.FileSize }, ct: ct);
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
        await _outbox.EmitAsync(
            ownerId, "admin", "project.media.deleted", "project.media.deleted",
            new { assetId = asset.Id, fileName = asset.FileName }, ct: ct);
        await _db.SaveChangesAsync(ct);
        await _imageKit.DeleteAsync(asset.ImageKitFileId, ct);
        return true;
    }

    /// <summary>
    /// Verify the leading bytes match the declared content type.
    /// JPEG FFD8FF · PNG 89504E47 · GIF 47494638 · WEBP RIFF....WEBP ·
    /// PDF 25504446 · plain text/markdown (no NUL bytes in first 512).
    /// </summary>
    public static bool SniffMatches(byte[] head, int bytesRead, string contentType)
    {
        if (bytesRead < 4) return false;

        return contentType.ToLowerInvariant() switch
        {
            "image/jpeg" => head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF,
            "image/png" => head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47,
            "image/gif" => head[0] == 0x47 && head[1] == 0x49 && head[2] == 0x46 && head[3] == 0x38,
            "image/webp" => bytesRead >= 12
                && head[0] == 0x52 && head[1] == 0x49 && head[2] == 0x46 && head[3] == 0x46
                && head[8] == 0x57 && head[9] == 0x45 && head[10] == 0x42 && head[11] == 0x50,
            "application/pdf" => head[0] == 0x25 && head[1] == 0x50 && head[2] == 0x44 && head[3] == 0x46,
            "text/plain" or "text/markdown" => !head.Take(Math.Min(bytesRead, 512)).Contains((byte)0),
            _ => false,
        };
    }
}
