// filepath: LandingPageService.Infrastructure/Repositories/MediaRepository.cs
// layer:    Infrastructure / Repositories
// purpose:  Repository implementation for media assets

using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LandingPageService.Infrastructure.Repositories;

/// <summary>
/// Repository implementation for media asset operations.
/// </summary>
public sealed class MediaRepository : IMediaRepository
{
    private readonly AppDbContext _dbContext;

    /// <summary>Creates the repository.</summary>
    /// <param name="dbContext">The database context.</param>
    public MediaRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<IEnumerable<MediaAsset>> GetAllAsync(CancellationToken ct = default)
    {
        return await _dbContext.MediaAssets
            .AsNoTracking()
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<MediaAsset?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _dbContext.MediaAssets
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id, ct);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<MediaAsset>> GetByCategoryAsync(string category, CancellationToken ct = default)
    {
        return await _dbContext.MediaAssets
            .AsNoTracking()
            .Where(m => m.Category == category && m.IsActive)
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<MediaAsset>> GetActiveAsync(CancellationToken ct = default)
    {
        return await _dbContext.MediaAssets
            .AsNoTracking()
            .Where(m => m.IsActive)
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<MediaAsset> CreateAsync(MediaAsset asset, CancellationToken ct = default)
    {
        asset.Id = Guid.NewGuid();
        asset.CreatedAt = DateTime.UtcNow;
        asset.UpdatedAt = DateTime.UtcNow;
        asset.Version = 1;

        _dbContext.MediaAssets.Add(asset);
        await _dbContext.SaveChangesAsync(ct);

        return asset;
    }

    /// <inheritdoc />
    public async Task<MediaAsset?> UpdateAsync(MediaAsset asset, CancellationToken ct = default)
    {
        var existing = await _dbContext.MediaAssets
            .FirstOrDefaultAsync(m => m.Id == asset.Id, ct);

        if (existing == null)
        {
            return null;
        }

        existing.FileName = asset.FileName;
        existing.ContentType = asset.ContentType;
        existing.FileSize = asset.FileSize;
        existing.StorageProvider = asset.StorageProvider;
        existing.StoragePath = asset.StoragePath;
        existing.PublicUrl = asset.PublicUrl;
        existing.Category = asset.Category;
        existing.AltText = asset.AltText;
        existing.IsActive = asset.IsActive;
        existing.UpdatedAt = DateTime.UtcNow;
        existing.UploadedBy = asset.UploadedBy;
        existing.Version++;

        await _dbContext.SaveChangesAsync(ct);
        return existing;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var asset = await _dbContext.MediaAssets
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        if (asset == null)
        {
            return false;
        }

        _dbContext.MediaAssets.Remove(asset);
        await _dbContext.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string fileName, CancellationToken ct = default)
    {
        return await _dbContext.MediaAssets
            .AnyAsync(m => m.FileName == fileName, ct);
    }
}
