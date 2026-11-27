// filepath: LandingPageService.Infrastructure/Repositories/IConfigRepository.cs
// layer:    Infrastructure / Repositories
// purpose:  Repository interface for site configuration

using LandingPageService.Domain.Entities;

namespace LandingPageService.Infrastructure.Repositories;

/// <summary>
/// Repository interface for site configuration operations.
/// </summary>
public interface IConfigRepository
{
    /// <summary>Gets all site configurations.</summary>
    Task<IEnumerable<SiteConfig>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Gets a site configuration by ID.</summary>
    Task<SiteConfig?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Gets a site configuration by key.</summary>
    Task<SiteConfig?> GetByKeyAsync(string configKey, CancellationToken ct = default);

    /// <summary>Gets all active site configurations.</summary>
    Task<IEnumerable<SiteConfig>> GetActiveAsync(CancellationToken ct = default);

    /// <summary>Creates a new site configuration.</summary>
    Task<SiteConfig> CreateAsync(SiteConfig config, CancellationToken ct = default);

    /// <summary>Updates an existing site configuration.</summary>
    Task<SiteConfig?> UpdateAsync(SiteConfig config, CancellationToken ct = default);

    /// <summary>Deletes a site configuration.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Checks if a config key exists.</summary>
    Task<bool> ExistsAsync(string configKey, CancellationToken ct = default);
}
