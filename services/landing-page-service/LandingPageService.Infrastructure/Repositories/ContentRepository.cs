// filepath: LandingPageService.Infrastructure/Repositories/ContentRepository.cs
// layer:    Infrastructure / Repositories
// purpose:  Repository implementation for content sections

using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LandingPageService.Infrastructure.Repositories;

/// <summary>
/// Repository implementation for content section operations.
/// </summary>
public sealed class ContentRepository : IContentRepository
{
    private readonly AppDbContext _dbContext;

    /// <summary>Creates the repository.</summary>
    /// <param name="dbContext">The database context.</param>
    public ContentRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<IEnumerable<ContentSection>> GetAllAsync(CancellationToken ct = default)
    {
        return await _dbContext.ContentSections
            .AsNoTracking()
            .OrderBy(s => s.SectionType)
            .ThenBy(s => s.DisplayOrder)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<ContentSection?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _dbContext.ContentSections
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    /// <inheritdoc />
    public async Task<ContentSection?> GetByTypeAsync(string sectionType, CancellationToken ct = default)
    {
        return await _dbContext.ContentSections
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SectionType == sectionType && s.IsPublished, ct);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<ContentSection>> GetPublishedAsync(CancellationToken ct = default)
    {
        return await _dbContext.ContentSections
            .AsNoTracking()
            .Where(s => s.IsPublished)
            .OrderBy(s => s.SectionType)
            .ThenBy(s => s.DisplayOrder)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<ContentSection> CreateAsync(ContentSection section, CancellationToken ct = default)
    {
        section.Id = Guid.NewGuid();
        section.CreatedAt = DateTime.UtcNow;
        section.UpdatedAt = DateTime.UtcNow;
        section.Version = 1;

        _dbContext.ContentSections.Add(section);
        await _dbContext.SaveChangesAsync(ct);

        return section;
    }

    /// <inheritdoc />
    public async Task<ContentSection?> UpdateAsync(ContentSection section, CancellationToken ct = default)
    {
        var existing = await _dbContext.ContentSections
            .FirstOrDefaultAsync(s => s.Id == section.Id, ct);

        if (existing == null)
        {
            return null;
        }

        existing.SectionType = section.SectionType;
        existing.Content = section.Content;
        existing.IsPublished = section.IsPublished;
        existing.DisplayOrder = section.DisplayOrder;
        existing.UpdatedAt = DateTime.UtcNow;
        existing.UpdatedBy = section.UpdatedBy;
        existing.Version++;

        await _dbContext.SaveChangesAsync(ct);
        return existing;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var section = await _dbContext.ContentSections
            .FirstOrDefaultAsync(s => s.Id == id, ct);

        if (section == null)
        {
            return false;
        }

        _dbContext.ContentSections.Remove(section);
        await _dbContext.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string sectionType, CancellationToken ct = default)
    {
        return await _dbContext.ContentSections
            .AnyAsync(s => s.SectionType == sectionType, ct);
    }
}
