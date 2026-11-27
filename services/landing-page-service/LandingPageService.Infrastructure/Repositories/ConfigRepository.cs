// filepath: LandingPageService.Infrastructure/Repositories/ConfigRepository.cs
// layer:    Infrastructure / Repositories
// purpose:  Repository implementation for site configuration

using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LandingPageService.Infrastructure.Repositories;

/// <summary>
/// Repository implementation for site configuration operations.
/// </summary>
public sealed class ConfigRepository : IConfigRepository
{
    private readonly AppDbContext _dbContext;

    /// <summary>Creates the repository.</summary>
    /// <param name="dbContext">The database context.</param>
    public ConfigRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<IEnumerable<SiteConfig>> GetAllAsync(CancellationToken ct = default)
    {
        return await _dbContext.SiteConfigs
            .AsNoTracking()
            .OrderBy(c => c.ConfigKey)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<SiteConfig?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _dbContext.SiteConfigs
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    /// <inheritdoc />
    public async Task<SiteConfig?> GetByKeyAsync(string configKey, CancellationToken ct = default)
    {
        return await _dbContext.SiteConfigs
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ConfigKey == configKey && c.IsActive, ct);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<SiteConfig>> GetActiveAsync(CancellationToken ct = default)
    {
        return await _dbContext.SiteConfigs
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.ConfigKey)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<SiteConfig> CreateAsync(SiteConfig config, CancellationToken ct = default)
    {
        config.Id = Guid.NewGuid();
        config.CreatedAt = DateTime.UtcNow;
        config.UpdatedAt = DateTime.UtcNow;
        config.Version = 1;

        _dbContext.SiteConfigs.Add(config);
        await _dbContext.SaveChangesAsync(ct);

        return config;
    }

    /// <inheritdoc />
    public async Task<SiteConfig?> UpdateAsync(SiteConfig config, CancellationToken ct = default)
    {
        var existing = await _dbContext.SiteConfigs
            .FirstOrDefaultAsync(c => c.Id == config.Id, ct);

        if (existing == null)
        {
            return null;
        }

        existing.ConfigKey = config.ConfigKey;
        existing.ConfigValue = config.ConfigValue;
        existing.Description = config.Description;
        existing.IsActive = config.IsActive;
        existing.UpdatedAt = DateTime.UtcNow;
        existing.UpdatedBy = config.UpdatedBy;
        existing.Version++;

        await _dbContext.SaveChangesAsync(ct);
        return existing;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var config = await _dbContext.SiteConfigs
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (config == null)
        {
            return false;
        }

        _dbContext.SiteConfigs.Remove(config);
        await _dbContext.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string configKey, CancellationToken ct = default)
    {
        return await _dbContext.SiteConfigs
            .AnyAsync(c => c.ConfigKey == configKey, ct);
    }
}
