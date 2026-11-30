// File: RecordService.Infrastructure/Services/MediaService.cs
// layer:    Infrastructure / Services
// purpose:  Record media asset persistence + ImageKit orchestration (S29).

using RecordService.Application.Interfaces.Messaging;
using RecordService.Domain.Entities;
using RecordService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace RecordService.Infrastructure.Services;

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
        if (!await _db.RecordMembers.AnyAsync(m => m.Id == ownerId && m.Status == "active", ct))
            return (null, "account_inactive");

        // Buffer + magic-byte sniff (S36): declared content-type must match
        // the actual file signature — blocks polyglot/mislabeled uploads.
        var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        buffer.Position = 0;
        if (!SniffMatches(buffer, contentType)) return (null, "content_type_mismatch");
        buffer.Position = 0;

        var safeName = ImageKitService.SanitizeFileName(fileName);
        var result = await _imageKit.UploadAsync(buffer, safeName, contentType, length, altText, ct);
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
            Folder = "record",
            AltText = altText,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        _db.MediaAssets.Add(asset);
        await _outbox.EmitAsync(
            ownerId, "user", "record.media.uploaded", "record.media.uploaded",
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
        if (!await _db.RecordMembers.AnyAsync(m => m.Id == ownerId && m.Status == "active", ct))
            return false;

        asset.DeletedAt = DateTime.UtcNow;
        asset.IsActive = false;
        await _outbox.EmitAsync(
            ownerId, "user", "record.media.deleted", "record.media.deleted",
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
    public static bool SniffMatches(Stream stream, string contentType)
    {
        var head = new byte[12];
        var read = stream.Read(head, 0, head.Length);
        stream.Position = 0;
        if (read < 4) return false;

        return contentType.ToLowerInvariant() switch
        {
            "image/jpeg" => head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF,
            "image/png" => head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47,
            "image/gif" => head[0] == 0x47 && head[1] == 0x49 && head[2] == 0x46 && head[3] == 0x38,
            "image/webp" => read >= 12
                && head[0] == 0x52 && head[1] == 0x49 && head[2] == 0x46 && head[3] == 0x46
                && head[8] == 0x57 && head[9] == 0x45 && head[10] == 0x42 && head[11] == 0x50,
            "application/pdf" => head[0] == 0x25 && head[1] == 0x50 && head[2] == 0x44 && head[3] == 0x46,
            "text/plain" or "text/markdown" => !head.Take(Math.Min(read, 512)).Contains((byte)0),
            _ => false,
        };
    }
}
