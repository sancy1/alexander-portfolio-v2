// File: ProjectService.Infrastructure/Services/ProjectAdminService.cs
// layer:    Infrastructure / Services
// purpose:  Admin write-side for projects — CRUD, publish lifecycle, version
//           snapshots, audit trail. Every mutation runs inside a resilient
//           transaction that also stages the outbox event + audit row.

using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProjectService.Application.Interfaces;
using ProjectService.Application.Interfaces.Messaging;
using ProjectService.Domain.Entities;
using ProjectService.Infrastructure.Persistence;
using ProjectService.Infrastructure.Resilience;

namespace ProjectService.Infrastructure.Services;

public sealed class ProjectAdminService : IProjectAdminService
{
    private readonly AppDbContext _db;
    private readonly IOutboxEmitter _outbox;
    private readonly ISearchIndexPublisher _searchIndex;

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public ProjectAdminService(AppDbContext db, IOutboxEmitter outbox, ISearchIndexPublisher searchIndex)
    {
        _db = db;
        _outbox = outbox;
        _searchIndex = searchIndex;
    }

    // ---- reads -------------------------------------------------------------

    public async Task<AdminProjectListResult> ListAsync(string? status, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.Projects.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ProjectStatus>(status, ignoreCase: true, out var s))
            q = q.Where(p => p.Status == s);

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var catIds = items.Select(i => i.CategoryId).Distinct().ToList();
        var catNames = await _db.ProjectCategories.AsNoTracking()
            .Where(c => catIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct);

        var dtos = items.Select(p => new AdminProjectDto(
            p.Id, p.Slug, p.Name, p.Status.ToString().ToLowerInvariant(),
            p.Tab.ToString().ToLowerInvariant(), p.Year, p.IsFeatured,
            p.CategoryId, catNames.TryGetValue(p.CategoryId, out var cn) ? cn : null,
            p.Version, p.PublishedAt, p.CreatedAt, p.UpdatedAt)).ToList();

        return new AdminProjectListResult(dtos, total, page, pageSize);
    }

    public Task<Project?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);

    // ---- writes ------------------------------------------------------------

    public async Task<AdminMutationResult> CreateAsync(ProjectUpsertRequest req, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var validation = await ValidateAsync(req, null, ct);
        if (validation is not null) return new AdminMutationResult(false, validation);

        var project = new Project
        {
            Id = Guid.NewGuid(),
            Slug = req.Slug.Trim().ToLowerInvariant(),
            Name = req.Name.Trim(),
            Description = req.Description.Trim(),
            Tags = req.Tags,
            CategoryId = req.CategoryId,
            Tab = req.Tab,
            Year = req.Year,
            IsFeatured = req.IsFeatured,
            IconKey = req.IconKey.Trim(),
            HueFrom = req.HueFrom.Trim(),
            HueTo = req.HueTo.Trim(),
            SortOrder = req.SortOrder,
            Status = ProjectStatus.Draft,
            Content = req.Content,
            Seo = req.Seo,
            Links = req.Links,
            Demo = req.Demo,
            Version = 1,
            CreatedBy = actorId,
            CreatedAt = DateTime.UtcNow,
        };

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            _db.Projects.Add(project);
            WriteAudit("project", project.Id, "created", actorId, $"Created project '{project.Slug}'", ip, ct);
            await _outbox.EmitAsync(actorId, "admin", "project.created", "project.created",
                new { projectId = project.Id, slug = project.Slug, name = project.Name, tab = project.Tab.ToString().ToLowerInvariant() }, ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        await _searchIndex.PublishAsync("create", "project", project.Id, ToSearchPayload(project), ct);

        return new AdminMutationResult(true, null, project.Id);
    }

    public async Task<AdminMutationResult> UpdateAsync(Guid id, ProjectUpsertRequest req, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return new AdminMutationResult(false, "not_found");

        var validation = await ValidateAsync(req, id, ct);
        if (validation is not null) return new AdminMutationResult(false, validation);

        if (req.ExpectedVersion is { } expected && expected != project.Version)
            return new AdminMutationResult(false, "version_conflict");

        var changed = new List<string>();
        void Set<T>(string field, T current, T next, Action<T> apply)
        {
            if (!EqualityComparer<T>.Default.Equals(current, next)) { changed.Add(field); apply(next); }
        }

        Set("slug", project.Slug, req.Slug.Trim().ToLowerInvariant(), v => project.Slug = v);
        Set("name", project.Name, req.Name.Trim(), v => project.Name = v);
        Set("description", project.Description, req.Description.Trim(), v => project.Description = v);
        Set("tags", project.Tags, req.Tags, v => project.Tags = v);
        Set("categoryId", project.CategoryId, req.CategoryId, v => project.CategoryId = v);
        Set("tab", project.Tab, req.Tab, v => project.Tab = v);
        Set("year", project.Year, req.Year, v => project.Year = v);
        Set("isFeatured", project.IsFeatured, req.IsFeatured, v => project.IsFeatured = v);
        Set("iconKey", project.IconKey, req.IconKey.Trim(), v => project.IconKey = v);
        Set("hueFrom", project.HueFrom, req.HueFrom.Trim(), v => project.HueFrom = v);
        Set("hueTo", project.HueTo, req.HueTo.Trim(), v => project.HueTo = v);
        Set("sortOrder", project.SortOrder, req.SortOrder, v => project.SortOrder = v);
        Set("content", project.Content, req.Content, v => project.Content = v);
        Set("seo", project.Seo, req.Seo, v => project.Seo = v);
        Set("links", project.Links, req.Links, v => project.Links = v);
        Set("demo", project.Demo, req.Demo, v => project.Demo = v);

        if (changed.Count == 0)
            return new AdminMutationResult(true, null, project.Id);

        project.UpdatedBy = actorId;
        project.UpdatedAt = DateTime.UtcNow;
        project.Version++;

        var changedFields = changed.ToArray();
        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            WriteAudit("project", project.Id, "updated", actorId,
                $"Updated project '{project.Slug}' ({string.Join(", ", changedFields)})", ip, ct,
                details: JsonSerializer.Serialize(new { fields = changedFields }, JsonOpts));
            await _outbox.EmitAsync(actorId, "admin", "project.updated", "project.updated",
                new { projectId = project.Id, slug = project.Slug, fields = changedFields }, ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        await _searchIndex.PublishAsync("update", "project", project.Id, ToSearchPayload(project), ct);

        return new AdminMutationResult(true, null, project.Id);
    }

    public async Task<AdminMutationResult> PatchAsync(Guid id, ProjectPatchRequest req, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return new AdminMutationResult(false, "not_found");

        if (req.ExpectedVersion is { } expected && expected != project.Version)
            return new AdminMutationResult(false, "version_conflict");

        var changed = new List<string>();
        void SetIf<T>(string field, T? next, T current, Action<T> apply) where T : struct
        {
            if (next.HasValue && !EqualityComparer<T>.Default.Equals(current, next.Value))
            { changed.Add(field); apply(next.Value); }
        }
        void SetIfRef<T>(string field, T? next, T current, Action<T> apply) where T : class
        {
            if (next is not null && !EqualityComparer<T>.Default.Equals(current, next))
            { changed.Add(field); apply(next); }
        }

        // Slug: validate format + immutability if changed
        if (req.Slug is not null)
        {
            var newSlug = req.Slug.Trim().ToLowerInvariant();
            if (project.Status == ProjectStatus.Published && !string.Equals(project.Slug, newSlug, StringComparison.OrdinalIgnoreCase))
                return new AdminMutationResult(false, "slug_immutable_after_publish");
            if (!System.Text.RegularExpressions.Regex.IsMatch(newSlug, "^[a-z0-9]+(?:-[a-z0-9]+)*$"))
                return new AdminMutationResult(false, "invalid_slug_format");
            if (await _db.Projects.AnyAsync(p => p.Slug == newSlug && p.Id != id, ct))
                return new AdminMutationResult(false, "slug_taken");
            if (!string.Equals(project.Slug, newSlug, StringComparison.OrdinalIgnoreCase))
            { changed.Add("slug"); project.Slug = newSlug; }
        }

        SetIfRef("name", req.Name is not null ? req.Name.Trim() : null, project.Name, v => project.Name = v);
        SetIfRef("description", req.Description is not null ? req.Description.Trim() : null, project.Description, v => project.Description = v);
        SetIfRef("tags", req.Tags, project.Tags ?? string.Empty, v => project.Tags = v);
        if (req.CategoryId is { } catId)
        {
            if (!await _db.ProjectCategories.AnyAsync(c => c.Id == catId && c.IsActive, ct))
                return new AdminMutationResult(false, "category_not_found");
            if (project.CategoryId != catId) { changed.Add("categoryId"); project.CategoryId = catId; }
        }
        if (req.Tab is { } tab) { if (project.Tab != tab) { changed.Add("tab"); project.Tab = tab; } }
        if (req.Year is { } yr) { if (project.Year != yr) { changed.Add("year"); project.Year = yr; } }
        if (req.IsFeatured is { } feat) { if (project.IsFeatured != feat) { changed.Add("isFeatured"); project.IsFeatured = feat; } }
        SetIfRef("iconKey", req.IconKey is not null ? req.IconKey.Trim() : null, project.IconKey, v => project.IconKey = v);
        SetIfRef("hueFrom", req.HueFrom is not null ? req.HueFrom.Trim() : null, project.HueFrom, v => project.HueFrom = v);
        SetIfRef("hueTo", req.HueTo is not null ? req.HueTo.Trim() : null, project.HueTo, v => project.HueTo = v);
        if (req.SortOrder is { } so) { if (project.SortOrder != so) { changed.Add("sortOrder"); project.SortOrder = so; } }
        SetIfRef("content", req.Content, project.Content ?? string.Empty, v => project.Content = v);
        SetIfRef("seo", req.Seo, project.Seo ?? string.Empty, v => project.Seo = v);
        SetIfRef("links", req.Links, project.Links ?? string.Empty, v => project.Links = v);
        SetIfRef("demo", req.Demo, project.Demo ?? string.Empty, v => project.Demo = v);

        // Validate JSONB fields that were provided
        if (ProjectJsonValidator.ValidateAll(req.Content, req.Seo, req.Links, req.Demo) is { } jsonErr)
            return new AdminMutationResult(false, jsonErr);

        if (changed.Count == 0)
            return new AdminMutationResult(true, null, project.Id);

        project.UpdatedBy = actorId;
        project.UpdatedAt = DateTime.UtcNow;
        project.Version++;

        var changedFields = changed.ToArray();
        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            WriteAudit("project", project.Id, "updated", actorId,
                $"Patched project '{project.Slug}' ({string.Join(", ", changedFields)})", ip, ct,
                details: JsonSerializer.Serialize(new { fields = changedFields, method = "patch" }, JsonOpts));
            await _outbox.EmitAsync(actorId, "admin", "project.updated", "project.updated",
                new { projectId = project.Id, slug = project.Slug, fields = changedFields, method = "patch" }, ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        await _searchIndex.PublishAsync("update", "project", project.Id, ToSearchPayload(project), ct);

        return new AdminMutationResult(true, null, project.Id);
    }

    public async Task<PreviewTokenResult> CreatePreviewTokenAsync(Guid id, Guid actorId, CancellationToken ct = default)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return new PreviewTokenResult(false, "not_found");

        // Invalidate previous unused tokens for this project
        var now = DateTime.UtcNow;
        var oldTokens = await _db.PreviewTokens
            .Where(t => t.ProjectId == id && t.UsedAt == null && t.ExpiresAt > now)
            .ToListAsync(ct);
        foreach (var t in oldTokens) t.ExpiresAt = now; // expire immediately

        var tokenBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToBase64String(tokenBytes)
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');

        var expiresAt = now.AddHours(24);
        var previewToken = new PreviewToken
        {
            Id = Guid.NewGuid(),
            ProjectId = id,
            Token = token,
            CreatedBy = actorId,
            ExpiresAt = expiresAt,
            MaxUses = 50,
            CreatedAt = now,
        };

        _db.PreviewTokens.Add(previewToken);
        await _db.SaveChangesAsync(ct);

        WriteAudit("project", id, "preview_token_created", actorId,
            $"Created preview token for '{project.Slug}'", null, ct);
        await _db.SaveChangesAsync(ct);

        return new PreviewTokenResult(true, null, token, expiresAt);
    }

    public async Task<DemoStatsResult?> GetDemoStatsAsync(Guid id, CancellationToken ct = default)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return null;

        var sessions = await _db.DemoSessions.AsNoTracking()
            .Where(s => s.ProjectId == id)
            .ToListAsync(ct);

        var total = sessions.Count;
        var active = sessions.Count(s => s.Status == DemoSessionStatus.Active);
        var closed = sessions.Count(s => s.Status == DemoSessionStatus.Closed);
        var blocked = sessions.Count(s => s.Status == DemoSessionStatus.Blocked);
        var totalQueries = sessions.Sum(s => s.QueryCount);
        var avgQueries = total > 0 ? (double)totalQueries / total : 0;
        var lastSession = sessions.Count > 0 ? sessions.Max(s => s.CreatedAt) : (DateTime?)null;

        return new DemoStatsResult(id, total, active, closed, blocked, totalQueries, avgQueries, lastSession);
    }

    public async Task<AdminMutationResult> DeleteAsync(Guid id, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return new AdminMutationResult(false, "not_found");

        // Soft-delete: archive rather than hard-delete to preserve audit/history.
        project.Status = ProjectStatus.Archived;
        project.UpdatedBy = actorId;
        project.UpdatedAt = DateTime.UtcNow;
        project.Version++;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            WriteAudit("project", project.Id, "deleted", actorId,
                $"Archived project '{project.Slug}'", ip, ct);
            await _outbox.EmitAsync(actorId, "admin", "project.deleted", "project.deleted",
                new { projectId = project.Id, slug = project.Slug }, ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        await _searchIndex.PublishAsync("delete", "project", project.Id, null, ct);

        return new AdminMutationResult(true, null, project.Id);
    }

    public async Task<AdminMutationResult> PublishAsync(Guid id, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return new AdminMutationResult(false, "not_found");
        if (project.Status == ProjectStatus.Published)
            return new AdminMutationResult(true, null, project.Id); // idempotent

        project.Status = ProjectStatus.Published;
        project.PublishedAt = DateTime.UtcNow;
        project.UpdatedBy = actorId;
        project.UpdatedAt = DateTime.UtcNow;
        project.Version++;

        var versionNumber = await _db.ProjectVersions
            .Where(v => v.ProjectId == id)
            .MaxAsync(v => (int?)v.VersionNumber, ct) + 1 ?? 1;

        var snapshot = JsonSerializer.Serialize(new
        {
            project.Slug, project.Name, project.Description, project.Tags,
            project.CategoryId, Tab = project.Tab.ToString().ToLowerInvariant(),
            project.Year, project.IsFeatured, project.IconKey, project.HueFrom, project.HueTo,
            project.SortOrder, project.Content, project.Seo, project.Links,
        }, JsonOpts);

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            _db.ProjectVersions.Add(new ProjectVersion
            {
                Id = Guid.NewGuid(),
                ProjectId = project.Id,
                VersionNumber = versionNumber,
                Snapshot = snapshot,
                CreatedBy = actorId,
                Note = "publish",
                CreatedAt = DateTime.UtcNow,
            });
            WriteAudit("project", project.Id, "published", actorId,
                $"Published project '{project.Slug}' (v{versionNumber})", ip, ct);
            await _outbox.EmitAsync(actorId, "admin", "project.published", "project.published",
                new { projectId = project.Id, slug = project.Slug, version = versionNumber }, ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        await _searchIndex.PublishAsync("update", "project", project.Id, ToSearchPayload(project), ct);

        return new AdminMutationResult(true, null, project.Id);
    }

    public async Task<AdminMutationResult> UnpublishAsync(Guid id, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return new AdminMutationResult(false, "not_found");
        if (project.Status == ProjectStatus.Draft)
            return new AdminMutationResult(true, null, project.Id);

        project.Status = ProjectStatus.Draft;
        project.UpdatedBy = actorId;
        project.UpdatedAt = DateTime.UtcNow;
        project.Version++;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            WriteAudit("project", project.Id, "unpublished", actorId,
                $"Unpublished project '{project.Slug}'", ip, ct);
            await _outbox.EmitAsync(actorId, "admin", "project.unpublished", "project.unpublished",
                new { projectId = project.Id, slug = project.Slug }, ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        await _searchIndex.PublishAsync("update", "project", project.Id, ToSearchPayload(project), ct);

        return new AdminMutationResult(true, null, project.Id);
    }

    public async Task<AdminMutationResult> ArchiveAsync(Guid id, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return new AdminMutationResult(false, "not_found");
        if (project.Status == ProjectStatus.Archived)
            return new AdminMutationResult(true, null, project.Id);

        project.Status = ProjectStatus.Archived;
        project.UpdatedBy = actorId;
        project.UpdatedAt = DateTime.UtcNow;
        project.Version++;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            WriteAudit("project", project.Id, "archived", actorId,
                $"Archived project '{project.Slug}'", ip, ct);
            await _outbox.EmitAsync(actorId, "admin", "project.archived", "project.archived",
                new { projectId = project.Id, slug = project.Slug }, ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        await _searchIndex.PublishAsync("delete", "project", project.Id, null, ct);

        return new AdminMutationResult(true, null, project.Id);
    }

    // ---- versions + audit ---------------------------------------------------

    public async Task<IReadOnlyList<ProjectVersionDto>> ListVersionsAsync(Guid id, CancellationToken ct = default)
        => await _db.ProjectVersions.AsNoTracking()
            .Where(v => v.ProjectId == id)
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new ProjectVersionDto(v.Id, v.VersionNumber, v.Note, v.CreatedBy, v.CreatedAt))
            .ToListAsync(ct);

    public async Task<AdminMutationResult> RestoreVersionAsync(Guid id, int versionNumber, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return new AdminMutationResult(false, "not_found");

        var version = await _db.ProjectVersions.AsNoTracking()
            .FirstOrDefaultAsync(v => v.ProjectId == id && v.VersionNumber == versionNumber, ct);
        if (version is null) return new AdminMutationResult(false, "version_not_found");

        using var doc = JsonDocument.Parse(version.Snapshot);
        var root = doc.RootElement;

        string? GetStr(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        int? GetInt(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
        bool? GetBool(string name) => root.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;

        project.Name = GetStr("name") ?? project.Name;
        project.Description = GetStr("description") ?? project.Description;
        project.Tags = GetStr("tags");
        if (Guid.TryParse(GetStr("categoryId"), out var catId)) project.CategoryId = catId;
        if (Enum.TryParse<ProjectTab>(GetStr("tab"), ignoreCase: true, out var tab)) project.Tab = tab;
        if (GetInt("year") is { } y) project.Year = y;
        if (GetBool("isFeatured") is { } f) project.IsFeatured = f;
        project.IconKey = GetStr("iconKey") ?? project.IconKey;
        project.HueFrom = GetStr("hueFrom") ?? project.HueFrom;
        project.HueTo = GetStr("hueTo") ?? project.HueTo;
        if (GetInt("sortOrder") is { } so) project.SortOrder = so;
        project.Content = GetStr("content");
        project.Seo = GetStr("seo");
        project.Links = GetStr("links");
        project.UpdatedBy = actorId;
        project.UpdatedAt = DateTime.UtcNow;
        project.Version++;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            WriteAudit("project", project.Id, "restored", actorId,
                $"Restored project '{project.Slug}' to v{versionNumber}", ip, ct);
            await _outbox.EmitAsync(actorId, "admin", "project.restored", "project.restored",
                new { projectId = project.Id, slug = project.Slug, restoredFrom = versionNumber }, ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        await _searchIndex.PublishAsync("update", "project", project.Id, ToSearchPayload(project), ct);

        return new AdminMutationResult(true, null, project.Id);
    }

    public async Task<IReadOnlyList<AuditLogDto>> ListAuditAsync(Guid? entityId, int limit, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 200);
        var q = _db.ProjectAuditLogs.AsNoTracking().AsQueryable();
        if (entityId is { } eid)
            q = q.Where(a => a.EntityId == eid);
        return await q
            .OrderByDescending(a => a.CreatedAt)
            .Take(limit)
            .Select(a => new AuditLogDto(a.Id, a.EntityType, a.EntityId, a.Action, a.ActorId, a.Summary, a.Details, a.IpAddress, a.CreatedAt))
            .ToListAsync(ct);
    }

    // ---- helpers ------------------------------------------------------------

    // Payload contract consumed by search-service ProjectIndexingAdapter.
    private static object ToSearchPayload(Project p)
    {
        var tags = (p.Tags ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return new
        {
            id = p.Id,
            title = p.Name,
            description = p.Description,
            content = p.Content,
            slug = p.Slug,
            category = p.Tab.ToString().ToLowerInvariant(),
            tags,
            technologies = tags,
            publishedAt = p.PublishedAt ?? p.CreatedAt,
            updatedAt = p.UpdatedAt ?? p.CreatedAt,
            visibility = p.Status == ProjectStatus.Published ? "public" : "private",
            popularityScore = 0m
        };
    }

    private async Task<string?> ValidateAsync(ProjectUpsertRequest req, Guid? excludeId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Slug) || req.Slug.Length > 160)
            return "invalid_slug";
        if (!System.Text.RegularExpressions.Regex.IsMatch(req.Slug.Trim(), "^[a-z0-9]+(?:-[a-z0-9]+)*$"))
            return "invalid_slug_format";
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length > 200)
            return "invalid_name";
        if (string.IsNullOrWhiteSpace(req.Description) || req.Description.Length > 500)
            return "invalid_description";
        if (req.Year is < 2020 or > 2100)
            return "invalid_year";
        if (string.IsNullOrWhiteSpace(req.IconKey) || req.IconKey.Length > 50)
            return "invalid_icon_key";
        if (string.IsNullOrWhiteSpace(req.HueFrom) || req.HueFrom.Length > 20)
            return "invalid_hue_from";
        if (string.IsNullOrWhiteSpace(req.HueTo) || req.HueTo.Length > 20)
            return "invalid_hue_to";

        // Slug immutability: published projects cannot change slug (breaks SEO/links).
        if (excludeId is { } eid)
        {
            var existing = await _db.Projects.AsNoTracking()
                .Where(p => p.Id == eid)
                .Select(p => new { p.Status, p.Slug })
                .FirstOrDefaultAsync(ct);
            if (existing is not null && existing.Status == ProjectStatus.Published)
            {
                var newSlug = req.Slug.Trim().ToLowerInvariant();
                if (!string.Equals(existing.Slug, newSlug, StringComparison.OrdinalIgnoreCase))
                    return "slug_immutable_after_publish";
            }
        }

        var slug = req.Slug.Trim().ToLowerInvariant();
        var slugExists = await _db.Projects.AnyAsync(p => p.Slug == slug && p.Id != excludeId, ct);
        if (slugExists) return "slug_taken";

        var catExists = await _db.ProjectCategories.AnyAsync(c => c.Id == req.CategoryId && c.IsActive, ct);
        if (!catExists) return "category_not_found";

        // JSONB schema validation (plan §9: Zod-equivalent on write)
        if (ProjectJsonValidator.ValidateAll(req.Content, req.Seo, req.Links, req.Demo) is { } jsonErr)
            return jsonErr;

        return null;
    }

    private void WriteAudit(string entityType, Guid entityId, string action, Guid actorId,
        string summary, string? ip, CancellationToken ct, string? details = null)
    {
        _db.ProjectAuditLogs.Add(new ProjectAuditLog
        {
            Id = Guid.NewGuid(),
            EntityType = entityType,
            EntityId = entityId,
            Action = action,
            ActorId = actorId,
            Summary = summary,
            Details = details,
            IpAddress = ip,
            CreatedAt = DateTime.UtcNow,
        });
    }
}
