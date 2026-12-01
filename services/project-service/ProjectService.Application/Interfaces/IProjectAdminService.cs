// File: ProjectService.Application/Interfaces/IProjectAdminService.cs
// Purpose: Admin write-side for projects — CRUD, publish lifecycle, versions,
//          audit. All mutations emit outbox events + audit rows in one transaction.
// Layer: Application

using ProjectService.Domain.Entities;

namespace ProjectService.Application.Interfaces;

/// <summary>Create/update payload for a project (admin only).</summary>
public sealed record ProjectUpsertRequest(
    string Slug,
    string Name,
    string Description,
    string? Tags,
    Guid CategoryId,
    ProjectTab Tab,
    int Year,
    bool IsFeatured,
    string IconKey,
    string HueFrom,
    string HueTo,
    int SortOrder,
    string? Content,
    string? Seo,
    string? Links,
    string? Demo,
    int? ExpectedVersion);   // optimistic concurrency; null = skip check (create)

/// <summary>Partial update payload — null fields are left unchanged.</summary>
public sealed record ProjectPatchRequest(
    string? Slug,
    string? Name,
    string? Description,
    string? Tags,
    Guid? CategoryId,
    ProjectTab? Tab,
    int? Year,
    bool? IsFeatured,
    string? IconKey,
    string? HueFrom,
    string? HueTo,
    int? SortOrder,
    string? Content,
    string? Seo,
    string? Links,
    string? Demo,
    int? ExpectedVersion);

/// <summary>Preview token result.</summary>
public sealed record PreviewTokenResult(
    bool Success,
    string? Error,
    string? Token = null,
    DateTime? ExpiresAt = null);

/// <summary>Demo analytics for a project.</summary>
public sealed record DemoStatsResult(
    Guid ProjectId,
    int TotalSessions,
    int ActiveSessions,
    int ClosedSessions,
    int BlockedSessions,
    int TotalQueries,
    double AvgQueriesPerSession,
    DateTime? LastSessionAt);

/// <summary>Admin list item — includes draft/archived projects.</summary>
public sealed record AdminProjectDto(
    Guid Id,
    string Slug,
    string Name,
    string Status,
    string Tab,
    int Year,
    bool IsFeatured,
    Guid CategoryId,
    string? CategoryName,
    int Version,
    DateTime? PublishedAt,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary>Paged admin list result.</summary>
public sealed record AdminProjectListResult(
    IReadOnlyList<AdminProjectDto> Items,
    int Total,
    int Page,
    int PageSize);

/// <summary>Version snapshot metadata (without the full snapshot body).</summary>
public sealed record ProjectVersionDto(
    Guid Id,
    int VersionNumber,
    string? Note,
    Guid CreatedBy,
    DateTime CreatedAt);

/// <summary>Audit log entry.</summary>
public sealed record AuditLogDto(
    Guid Id,
    string EntityType,
    Guid EntityId,
    string Action,
    Guid ActorId,
    string? Summary,
    string? Details,
    string? IpAddress,
    DateTime CreatedAt);

/// <summary>Result of an admin mutation.</summary>
public sealed record AdminMutationResult(bool Success, string? Error, Guid? EntityId = null);

/// <summary>Admin write-side service — every method requires an admin caller.</summary>
public interface IProjectAdminService
{
    Task<AdminProjectListResult> ListAsync(string? status, int page, int pageSize, CancellationToken ct = default);
    Task<Project?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<AdminMutationResult> CreateAsync(ProjectUpsertRequest request, Guid actorId, string? ip, CancellationToken ct = default);
    Task<AdminMutationResult> UpdateAsync(Guid id, ProjectUpsertRequest request, Guid actorId, string? ip, CancellationToken ct = default);
    Task<AdminMutationResult> PatchAsync(Guid id, ProjectPatchRequest request, Guid actorId, string? ip, CancellationToken ct = default);
    Task<AdminMutationResult> DeleteAsync(Guid id, Guid actorId, string? ip, CancellationToken ct = default);
    Task<AdminMutationResult> PublishAsync(Guid id, Guid actorId, string? ip, CancellationToken ct = default);
    Task<AdminMutationResult> UnpublishAsync(Guid id, Guid actorId, string? ip, CancellationToken ct = default);
    Task<AdminMutationResult> ArchiveAsync(Guid id, Guid actorId, string? ip, CancellationToken ct = default);
    Task<IReadOnlyList<ProjectVersionDto>> ListVersionsAsync(Guid id, CancellationToken ct = default);
    Task<AdminMutationResult> RestoreVersionAsync(Guid id, int versionNumber, Guid actorId, string? ip, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogDto>> ListAuditAsync(Guid? entityId, int limit, CancellationToken ct = default);
    Task<PreviewTokenResult> CreatePreviewTokenAsync(Guid id, Guid actorId, CancellationToken ct = default);
    Task<DemoStatsResult?> GetDemoStatsAsync(Guid id, CancellationToken ct = default);
}
