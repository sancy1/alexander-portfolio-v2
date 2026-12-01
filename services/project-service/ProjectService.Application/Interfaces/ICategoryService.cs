// File: ProjectService.Application/Interfaces/ICategoryService.cs
// Purpose: Admin + public category management.
// Layer: Application

using ProjectService.Domain.Entities;

namespace ProjectService.Application.Interfaces;

/// <summary>Category create/update payload.</summary>
public sealed record CategoryUpsertRequest(
    string Name,
    string IconKey,
    int SortOrder,
    bool IsActive);

/// <summary>Admin category DTO.</summary>
public sealed record CategoryDto(
    Guid Id,
    string Name,
    string IconKey,
    int SortOrder,
    bool IsActive,
    int ProjectCount);

/// <summary>Category service — admin writes, public reads.</summary>
public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> ListAllAsync(bool includeInactive, CancellationToken ct = default);
    Task<CategoryDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<AdminMutationResult> CreateAsync(CategoryUpsertRequest request, Guid actorId, string? ip, CancellationToken ct = default);
    Task<AdminMutationResult> UpdateAsync(Guid id, CategoryUpsertRequest request, Guid actorId, string? ip, CancellationToken ct = default);
    Task<AdminMutationResult> DeleteAsync(Guid id, Guid actorId, string? ip, CancellationToken ct = default);
}
