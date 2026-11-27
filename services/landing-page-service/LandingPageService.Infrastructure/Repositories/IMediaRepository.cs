// filepath: LandingPageService.Infrastructure/Repositories/IMediaRepository.cs
// layer:    Infrastructure / Repositories
// purpose:  Repository interface for media assets

using LandingPageService.Domain.Entities;

namespace LandingPageService.Infrastructure.Repositories;

/// <summary>
/// Repository interface for media asset operations.
/// </summary>
public interface IMediaRepository
{
    /// <summary>Gets all media assets.</summary>
    Task<IEnumerable<MediaAsset>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Gets a media asset by ID.</summary>
    Task<MediaAsset?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Gets media assets by category.</summary>
    Task<IEnumerable<MediaAsset>> GetByCategoryAsync(string category, CancellationToken ct = default);

    /// <summary>Gets all active media assets.</summary>
    Task<IEnumerable<MediaAsset>> GetActiveAsync(CancellationToken ct = default);

    /// <summary>Creates a new media asset.</summary>
    Task<MediaAsset> CreateAsync(MediaAsset asset, CancellationToken ct = default);

    /// <summary>Updates an existing media asset.</summary>
    Task<MediaAsset?> UpdateAsync(MediaAsset asset, CancellationToken ct = default);

    /// <summary>Deletes a media asset.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Checks if a file name exists.</summary>
    Task<bool> ExistsAsync(string fileName, CancellationToken ct = default);
}
