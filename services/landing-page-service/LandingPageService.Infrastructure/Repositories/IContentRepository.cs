// filepath: LandingPageService.Infrastructure/Repositories/IContentRepository.cs
// layer:    Infrastructure / Repositories
// purpose:  Repository interface for content sections

using LandingPageService.Domain.Entities;

namespace LandingPageService.Infrastructure.Repositories;

/// <summary>
/// Repository interface for content section operations.
/// </summary>
public interface IContentRepository
{
    /// <summary>Gets all content sections.</summary>
    Task<IEnumerable<ContentSection>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Gets a content section by ID.</summary>
    Task<ContentSection?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Gets a content section by type.</summary>
    Task<ContentSection?> GetByTypeAsync(string sectionType, CancellationToken ct = default);

    /// <summary>Gets all published content sections.</summary>
    Task<IEnumerable<ContentSection>> GetPublishedAsync(CancellationToken ct = default);

    /// <summary>Creates a new content section.</summary>
    Task<ContentSection> CreateAsync(ContentSection section, CancellationToken ct = default);

    /// <summary>Updates an existing content section.</summary>
    Task<ContentSection?> UpdateAsync(ContentSection section, CancellationToken ct = default);

    /// <summary>Deletes a content section.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Checks if a section type exists.</summary>
    Task<bool> ExistsAsync(string sectionType, CancellationToken ct = default);
}
