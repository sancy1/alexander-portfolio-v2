// File: ProjectService.Infrastructure/Services/CategoryService.cs
// layer:    Infrastructure / Services
// purpose:  Admin + public category management for the project showcase.

using Microsoft.EntityFrameworkCore;
using ProjectService.Application.Interfaces;
using ProjectService.Domain.Entities;
using ProjectService.Infrastructure.Persistence;
using ProjectService.Infrastructure.Resilience;

namespace ProjectService.Infrastructure.Services;

public sealed class CategoryService : ICategoryService
{
    private readonly AppDbContext _db;

    public CategoryService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<CategoryDto>> ListAllAsync(bool includeInactive, CancellationToken ct = default)
    {
        var q = _db.ProjectCategories.AsNoTracking().AsQueryable();
        if (!includeInactive) q = q.Where(c => c.IsActive);

        var categories = await q.OrderBy(c => c.SortOrder).ToListAsync(ct);
        var counts = await _db.Projects.AsNoTracking()
            .Where(p => p.Status != ProjectStatus.Archived)
            .GroupBy(p => p.CategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Count, ct);

        return categories.Select(c => new CategoryDto(
            c.Id, c.Name, c.IconKey, c.SortOrder, c.IsActive,
            counts.TryGetValue(c.Id, out var n) ? n : 0)).ToList();
    }

    public async Task<CategoryDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var c = await _db.ProjectCategories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return null;
        var count = await _db.Projects.CountAsync(p => p.CategoryId == id && p.Status != ProjectStatus.Archived, ct);
        return new CategoryDto(c.Id, c.Name, c.IconKey, c.SortOrder, c.IsActive, count);
    }

    public async Task<AdminMutationResult> CreateAsync(CategoryUpsertRequest req, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var validation = Validate(req);
        if (validation is not null) return new AdminMutationResult(false, validation);

        var name = req.Name.Trim();
        var exists = await _db.ProjectCategories.AnyAsync(c => c.Name.ToLower() == name.ToLower(), ct);
        if (exists) return new AdminMutationResult(false, "name_taken");

        var category = new ProjectCategory
        {
            Id = Guid.NewGuid(),
            Name = name,
            IconKey = req.IconKey.Trim(),
            SortOrder = req.SortOrder,
            IsActive = req.IsActive,
            CreatedAt = DateTime.UtcNow,
        };

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            _db.ProjectCategories.Add(category);
            WriteAudit(category.Id, "created", actorId, $"Created category '{category.Name}'", ip);
            await _db.SaveChangesAsync(ct);
        }, ct);

        return new AdminMutationResult(true, null, category.Id);
    }

    public async Task<AdminMutationResult> UpdateAsync(Guid id, CategoryUpsertRequest req, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var category = await _db.ProjectCategories.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (category is null) return new AdminMutationResult(false, "not_found");

        var validation = Validate(req);
        if (validation is not null) return new AdminMutationResult(false, validation);

        var name = req.Name.Trim();
        var nameTaken = await _db.ProjectCategories.AnyAsync(c => c.Name.ToLower() == name.ToLower() && c.Id != id, ct);
        if (nameTaken) return new AdminMutationResult(false, "name_taken");

        category.Name = name;
        category.IconKey = req.IconKey.Trim();
        category.SortOrder = req.SortOrder;
        category.IsActive = req.IsActive;
        category.UpdatedAt = DateTime.UtcNow;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            WriteAudit(category.Id, "updated", actorId, $"Updated category '{category.Name}'", ip);
            await _db.SaveChangesAsync(ct);
        }, ct);

        return new AdminMutationResult(true, null, category.Id);
    }

    public async Task<AdminMutationResult> DeleteAsync(Guid id, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var category = await _db.ProjectCategories.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (category is null) return new AdminMutationResult(false, "not_found");

        var inUse = await _db.Projects.AnyAsync(p => p.CategoryId == id && p.Status != ProjectStatus.Archived, ct);
        if (inUse) return new AdminMutationResult(false, "category_in_use");

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            _db.ProjectCategories.Remove(category);
            WriteAudit(id, "deleted", actorId, $"Deleted category '{category.Name}'", ip);
            await _db.SaveChangesAsync(ct);
        }, ct);

        return new AdminMutationResult(true, null, id);
    }

    private static string? Validate(CategoryUpsertRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length > 100) return "invalid_name";
        if (string.IsNullOrWhiteSpace(req.IconKey) || req.IconKey.Length > 50) return "invalid_icon_key";
        if (req.SortOrder < 0) return "invalid_sort_order";
        return null;
    }

    private void WriteAudit(Guid entityId, string action, Guid actorId, string summary, string? ip)
    {
        _db.ProjectAuditLogs.Add(new ProjectAuditLog
        {
            Id = Guid.NewGuid(),
            EntityType = "category",
            EntityId = entityId,
            Action = action,
            ActorId = actorId,
            Summary = summary,
            IpAddress = ip,
            CreatedAt = DateTime.UtcNow,
        });
    }
}
