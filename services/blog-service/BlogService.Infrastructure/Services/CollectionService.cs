// File: BlogService.Infrastructure/Services/CollectionService.cs
// layer:    Infrastructure / Services
// purpose:  Collections + reading history (S25).

using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BlogService.Infrastructure.Services;

public sealed class CollectionService
{
    private readonly AppDbContext _db;

    public CollectionService(AppDbContext db) => _db = db;

    // ---- collections ----

    public async Task<IReadOnlyList<Collection>> ListAsync(Guid userId, CancellationToken ct = default)
        => await _db.Collections.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.UpdatedAt ?? c.CreatedAt)
            .ToListAsync(ct);

    public async Task<Collection?> CreateAsync(Guid userId, string name, string? description, bool isPublic, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 200) return null;
        var c = new Collection
        {
            UserId = userId, Name = name.Trim(), Description = description,
            IsPublic = isPublic, CreatedAt = DateTime.UtcNow
        };
        _db.Collections.Add(c);
        await _db.SaveChangesAsync(ct);
        return c;
    }

    public async Task<bool> DeleteAsync(Guid collectionId, Guid userId, bool isAdmin, CancellationToken ct = default)
    {
        var c = await _db.Collections.FirstOrDefaultAsync(x => x.Id == collectionId, ct);
        if (c is null || (c.UserId != userId && !isAdmin)) return false;
        _db.Collections.Remove(c); // cascade via FK config? ensure items deleted
        await _db.CollectionItems.Where(i => i.CollectionId == collectionId).ExecuteDeleteAsync(ct);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Add/remove post in collection. Returns new membership state.</summary>
    public async Task<bool?> ToggleItemAsync(Guid collectionId, Guid postId, Guid userId, CancellationToken ct = default)
    {
        var c = await _db.Collections.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == collectionId && x.UserId == userId, ct);
        if (c is null) return null;
        var postExists = await _db.Posts.AsNoTracking()
            .AnyAsync(p => p.Id == postId && p.Status == PostStatus.Published && !p.IsDeleted, ct);
        if (!postExists) return null;

        var existing = await _db.CollectionItems.FindAsync([collectionId, postId], ct);
        if (existing is null)
        {
            _db.CollectionItems.Add(new CollectionItem { CollectionId = collectionId, PostId = postId, AddedAt = DateTime.UtcNow });
            await _db.SaveChangesAsync(ct);
            return true;
        }
        _db.CollectionItems.Remove(existing);
        await _db.SaveChangesAsync(ct);
        return false;
    }

    /// <summary>Posts in a collection — owner or public collection.</summary>
    public async Task<(IReadOnlyList<Post> Items, int Total)?> ListItemsAsync(
        Guid collectionId, Guid? viewerId, CancellationToken ct = default)
    {
        var c = await _db.Collections.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == collectionId, ct);
        if (c is null) return null;
        if (!c.IsPublic && c.UserId != viewerId) return null;

        var query = _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.Status == PostStatus.Published && !p.IsDeleted
                     && _db.CollectionItems.Any(i => i.CollectionId == collectionId && i.PostId == p.Id));
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.PublishedAt).Take(100).ToListAsync(ct);
        return (items, total);
    }

    // ---- reading history ----

    /// <summary>Record a read (upsert). Called when an authenticated user opens an article.</summary>
    public async Task RecordReadAsync(Guid userId, Guid postId, int? progress = null, CancellationToken ct = default)
    {
        var existing = await _db.ReadingHistory.FindAsync([userId, postId], ct);
        var now = DateTime.UtcNow;
        if (existing is null)
        {
            _db.ReadingHistory.Add(new ReadingHistory
            {
                UserId = userId, PostId = postId,
                FirstReadAt = now, LastReadAt = now, ReadCount = 1,
                Progress = progress ?? 0
            });
        }
        else
        {
            existing.LastReadAt = now;
            existing.ReadCount += 1;
            if (progress is not null) existing.Progress = progress.Value;
        }
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Update reading progress without bumping read count (S25).</summary>
    public async Task<bool> UpdateProgressAsync(Guid userId, Guid postId, int progress, CancellationToken ct = default)
    {
        progress = Math.Clamp(progress, 0, 100);
        var existing = await _db.ReadingHistory.FindAsync([userId, postId], ct);
        if (existing is null)
        {
            var now = DateTime.UtcNow;
            _db.ReadingHistory.Add(new ReadingHistory
            {
                UserId = userId, PostId = postId,
                FirstReadAt = now, LastReadAt = now, ReadCount = 1,
                Progress = progress
            });
        }
        else
        {
            existing.Progress = progress;
            existing.LastReadAt = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Recently read posts for the dashboard.</summary>
    public async Task<IReadOnlyList<Post>> RecentReadsAsync(Guid userId, int limit, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 50);
        return await _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.Status == PostStatus.Published && !p.IsDeleted
                     && _db.ReadingHistory.Any(h => h.UserId == userId && h.PostId == p.Id))
            .OrderByDescending(p => _db.ReadingHistory
                .Where(h => h.UserId == userId && h.PostId == p.Id)
                .Select(h => h.LastReadAt).FirstOrDefault())
            .Take(limit)
            .ToListAsync(ct);
    }
}
