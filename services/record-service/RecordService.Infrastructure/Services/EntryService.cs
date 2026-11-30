// File: RecordService.Infrastructure/Services/EntryService.cs
// layer:    Infrastructure / Services
// purpose:  Community-record section/entry CRUD with spec validation
//           (title<=160, subtitle<=180, description<=3000, tags<=500, https-only url,
//           max 30 entries per section) and outbox events inside the caller transaction.

using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RecordService.Application.Interfaces.Messaging;
using RecordService.Domain.Entities;
using RecordService.Infrastructure.Persistence;
using RecordService.Infrastructure.Resilience;

namespace RecordService.Infrastructure.Services;

/// <summary>Validation + persistence for portfolio section entries.</summary>
public sealed partial class EntryService
{
    public static readonly IReadOnlySet<string> Sections = new HashSet<string>(StringComparer.Ordinal)
    {
        "about", "projects", "interest", "resume", "experience",
        "technology", "awards", "certifications", "contact", "now"
    };

    private const int MaxEntriesPerSection = 30;
    private const int TitleMax = 160;
    private const int SubtitleMax = 180;
    private const int DescriptionMax = 3000;
    private const int TagsMax = 500;
    private const int UrlMax = 1000;
    private const int ExtraMaxBytes = 64 * 1024;

    private static readonly Regex HttpsUrl = new(@"^https://", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly AppDbContext _db;
    private readonly IOutboxEmitter _outbox;
    private readonly ILogger<EntryService> _logger;

    public EntryService(AppDbContext db, IOutboxEmitter outbox, ILogger<EntryService> logger)
    {
        _db = db;
        _outbox = outbox;
        _logger = logger;
    }

    /// <summary>All entries for a member grouped by section (public read).</summary>
    public async Task<IReadOnlyList<PortfolioEntry>> ListByMemberAsync(Guid memberId, CancellationToken ct = default)
        => await _db.PortfolioEntries.AsNoTracking()
            .Where(e => e.MemberId == memberId)
            .OrderBy(e => e.Section).ThenBy(e => e.SortOrder).ThenBy(e => e.CreatedAt)
            .ToListAsync(ct);

    /// <summary>Entries of one section for a member.</summary>
    public async Task<IReadOnlyList<PortfolioEntry>> ListSectionAsync(
        Guid memberId, string section, CancellationToken ct = default)
        => await _db.PortfolioEntries.AsNoTracking()
            .Where(e => e.MemberId == memberId && e.Section == section)
            .OrderBy(e => e.SortOrder).ThenBy(e => e.CreatedAt)
            .ToListAsync(ct);

    /// <summary>Create an entry. Returns null on validation failure.</summary>
    public async Task<PortfolioEntry?> CreateAsync(
        Guid memberId, string section, string title, string? subtitle, string? description,
        string? tags, string? url, string? extraJson, CancellationToken ct = default)
    {
        if (!Validate(section, title, subtitle, description, tags, url, out var error))
        {
            _logger.LogWarning("Entry create rejected for member {MemberId}: {Error}", memberId, error);
            return null;
        }
        if (!IsValidExtra(extraJson)) return null;
        if (!await IsActiveMemberAsync(memberId, ct)) return null;

        var count = await _db.PortfolioEntries.CountAsync(
            e => e.MemberId == memberId && e.Section == section, ct);
        if (count >= MaxEntriesPerSection) return null;

        var entry = new PortfolioEntry
        {
            MemberId = memberId,
            Section = section,
            SortOrder = count,
            Title = title.Trim(),
            Subtitle = subtitle?.Trim(),
            Description = description,
            Tags = tags?.Trim(),
            Url = NormalizeUrl(url),
            Slug = await GenerateSlugAsync(memberId, title, null, ct),
            Extra = extraJson,
            CreatedAt = DateTime.UtcNow
        };

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            _db.PortfolioEntries.Add(entry);
            await _outbox.EmitAsync(
                memberId, "user", "record.entry.created", "record.entry.created",
                new { entryId = entry.Id, memberId, section, title = entry.Title }, ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        return entry;
    }

    /// <summary>Update an owned entry. Returns null when missing/forbidden/invalid.</summary>
    public async Task<PortfolioEntry?> UpdateAsync(
        Guid entryId, Guid memberId,
        string? title, string? subtitle, string? description,
        string? tags, string? url, string? extraJson, int? sortOrder, CancellationToken ct = default)
    {
        var entry = await _db.PortfolioEntries.FirstOrDefaultAsync(
            e => e.Id == entryId && e.MemberId == memberId, ct);
        if (entry is null) return null;

        var newTitle = title?.Trim() ?? entry.Title;
        var newSubtitle = subtitle?.Trim() ?? entry.Subtitle;
        var newDescription = description ?? entry.Description;
        var newTags = tags?.Trim() ?? entry.Tags;
        var newUrl = url is null ? entry.Url : NormalizeUrl(url);

        if (!Validate(entry.Section, newTitle, newSubtitle, newDescription, newTags, newUrl, out var error))
        {
            _logger.LogWarning("Entry update rejected for {EntryId}: {Error}", entryId, error);
            return null;
        }
        if (extraJson is not null && !IsValidExtra(extraJson)) return null;
        if (!await IsActiveMemberAsync(memberId, ct)) return null;

        entry.Title = newTitle;
        entry.Subtitle = newSubtitle;
        entry.Description = newDescription;
        entry.Tags = newTags;
        entry.Url = newUrl;
        if (extraJson is not null) entry.Extra = extraJson;
        if (sortOrder.HasValue) entry.SortOrder = sortOrder.Value;
        entry.UpdatedAt = DateTime.UtcNow;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            await _outbox.EmitAsync(
                memberId, "user", "record.entry.updated", "record.entry.updated",
                new { entryId = entry.Id, memberId, section = entry.Section }, ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        return entry;
    }

    /// <summary>Delete an owned entry.</summary>
    public async Task<bool> DeleteAsync(Guid entryId, Guid memberId, CancellationToken ct = default)
    {
        var entry = await _db.PortfolioEntries.FirstOrDefaultAsync(
            e => e.Id == entryId && e.MemberId == memberId, ct);
        if (entry is null) return false;
        if (!await IsActiveMemberAsync(memberId, ct)) return false;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            _db.PortfolioEntries.Remove(entry);
            await _outbox.EmitAsync(
                memberId, "user", "record.entry.deleted", "record.entry.deleted",
                new { entryId, memberId, section = entry.Section }, priority: "high", ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        return true;
    }

    /// <summary>Reorder entries within a section (ids in desired order).</summary>
    public async Task<bool> ReorderAsync(Guid memberId, string section, IReadOnlyList<Guid> orderedIds, CancellationToken ct = default)
    {
        if (!Sections.Contains(section) || orderedIds.Count > MaxEntriesPerSection) return false;
        if (!await IsActiveMemberAsync(memberId, ct)) return false;

        var entries = await _db.PortfolioEntries
            .Where(e => e.MemberId == memberId && e.Section == section)
            .ToListAsync(ct);
        var byId = entries.ToDictionary(e => e.Id);

        var order = 0;
        foreach (var id in orderedIds)
        {
            if (byId.TryGetValue(id, out var e)) e.SortOrder = order++;
        }
        // Entries not in the list keep their relative order after the listed ones.
        foreach (var e in entries.Where(e => !orderedIds.Contains(e.Id)).OrderBy(e => e.SortOrder))
        {
            e.SortOrder = order++;
        }

        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Replace an entire section atomically (Studio publish / bulk save).</summary>
    /// <remarks>Per-key merge semantics: only the named section is replaced; other
    /// sections are untouched (E0.3 from the implementation plan).</remarks>
    public async Task<bool> ReplaceSectionAsync(
        Guid memberId, string section, IReadOnlyList<EntryDraft> drafts, CancellationToken ct = default)
    {
        if (!await CanWriteSectionAsync(memberId, section, drafts, ct)) return false;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            await ReplaceSectionCoreAsync(memberId, section, drafts, ct);
        }, ct);

        return true;
    }

    /// <summary>
    /// Replace multiple sections inside ONE transaction (Studio full publish).
    /// All-or-nothing: any invalid section rolls back every replacement.
    /// </summary>
    public async Task<bool> ReplaceSectionsAsync(
        Guid memberId, IReadOnlyDictionary<string, List<EntryDraft>> sections, CancellationToken ct = default)
    {
        if (sections.Count == 0) return true;
        foreach (var (section, drafts) in sections)
        {
            if (!await CanWriteSectionAsync(memberId, section, drafts, ct)) return false;
        }

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            foreach (var (section, drafts) in sections)
            {
                await ReplaceSectionCoreAsync(memberId, section, drafts, ct);
            }
        }, ct);

        return true;
    }

    /// <summary>
    /// Transactional core for section replacement — performs the delete+insert+outbox
    /// and SaveChanges. Caller must supply the ambient transaction (or accept that
    /// this method opens none of its own; safe to call inside ExecuteInResilientTransactionAsync).
    /// </summary>
    internal async Task ReplaceSectionCoreAsync(
        Guid memberId, string section, IReadOnlyList<EntryDraft> drafts, CancellationToken ct)
    {
        var existing = await _db.PortfolioEntries
            .Where(e => e.MemberId == memberId && e.Section == section)
            .ToListAsync(ct);
        _db.PortfolioEntries.RemoveRange(existing);

        // R2 mitigation: reuse slugs by title match so detail-page links and
        // verification rows survive Studio regeneration.
        var slugByTitle = existing
            .Where(e => e.Slug is not null)
            .GroupBy(e => e.Title.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Slug!, StringComparer.OrdinalIgnoreCase);
        var usedSlugs = (await _db.PortfolioEntries
                .Where(e => e.MemberId == memberId && e.Slug != null && e.Section != section)
                .Select(e => e.Slug!)
                .ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        // Slugs of the section being replaced are freed; reused ones are
        // re-added below as they are assigned.
        foreach (var old in existing.Where(e => e.Slug is not null))
            usedSlugs.Remove(old.Slug!);

        var now = DateTime.UtcNow;
        var order = 0;
        foreach (var d in drafts)
        {
            var slug = slugByTitle.TryGetValue(d.Title.Trim(), out var reused) && !usedSlugs.Contains(reused)
                ? reused
                : await GenerateUniqueSlugAsync(memberId, d.Title, usedSlugs, ct);
            usedSlugs.Add(slug);

            _db.PortfolioEntries.Add(new PortfolioEntry
            {
                MemberId = memberId,
                Section = section,
                SortOrder = order++,
                Title = d.Title.Trim(),
                Subtitle = d.Subtitle?.Trim(),
                Description = d.Description,
                Tags = d.Tags?.Trim(),
                Url = NormalizeUrl(d.Url),
                Slug = slug,
                Extra = d.ExtraJson,
                CreatedAt = now
            });
        }

        await _outbox.EmitAsync(
            memberId, "user", "record.section.replaced", "record.section.replaced",
            new { memberId, section, count = drafts.Count }, ct: ct);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Shared pre-flight checks for section writes: active member + valid drafts.</summary>
    internal async Task<bool> CanWriteSectionAsync(
        Guid memberId, string section, IReadOnlyList<EntryDraft> drafts, CancellationToken ct)
    {
        if (!Sections.Contains(section) || drafts.Count > MaxEntriesPerSection) return false;
        if (!await IsActiveMemberAsync(memberId, ct)) return false;
        foreach (var d in drafts)
        {
            if (!Validate(section, d.Title, d.Subtitle, d.Description, d.Tags, d.Url, out _)) return false;
            if (!IsValidExtra(d.ExtraJson)) return false;
        }
        return true;
    }

    /// <summary>Suspended/deleted members must not mutate public content (F-04).</summary>
    private async Task<bool> IsActiveMemberAsync(Guid memberId, CancellationToken ct)
        => await _db.RecordMembers.AnyAsync(m => m.Id == memberId && m.Status == "active", ct);

    /// <summary>extra must be valid JSON and bounded (F-06) — stored verbatim in jsonb.</summary>
    private static bool IsValidExtra(string? extraJson)
    {
        if (extraJson is null) return true;
        if (System.Text.Encoding.UTF8.GetByteCount(extraJson) > ExtraMaxBytes) return false;
        try { using var _ = JsonDocument.Parse(extraJson); return true; }
        catch (JsonException) { return false; }
    }

    /// <summary>Draft for bulk section writes.</summary>
    public sealed record EntryDraft(
        string Title, string? Subtitle, string? Description,
        string? Tags, string? Url, string? ExtraJson);

    private static bool Validate(
        string section, string title, string? subtitle, string? description,
        string? tags, string? url, out string? error)
    {
        error = null;
        if (!Sections.Contains(section)) { error = "unknown section"; return false; }
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > TitleMax) { error = "invalid title"; return false; }
        if (subtitle is not null && subtitle.Length > SubtitleMax) { error = "subtitle too long"; return false; }
        if (description is not null && description.Length > DescriptionMax) { error = "description too long"; return false; }
        if (tags is not null && tags.Length > TagsMax) { error = "tags too long"; return false; }
        if (url is not null && url.Length > UrlMax) { error = "url too long"; return false; }
        if (!string.IsNullOrWhiteSpace(url) && !HttpsUrl.IsMatch(url.Trim())) { error = "url must be https"; return false; }
        return true;
    }

    private static string? NormalizeUrl(string? url)
        => string.IsNullOrWhiteSpace(url) ? null : url.Trim();

    // ------------------------------------------------------------------
    // Slug generation (F7 / E0.1) — stable per member, [a-z0-9-], max 80.
    // ------------------------------------------------------------------

    private async Task<string?> GenerateSlugAsync(Guid memberId, string title, string? excludeEntryId, CancellationToken ct)
    {
        var used = (await _db.PortfolioEntries
                .Where(e => e.MemberId == memberId && e.Slug != null)
                .Select(e => e.Slug!)
                .ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        return await GenerateUniqueSlugAsync(memberId, title, used, ct);
    }

    private static async Task<string> GenerateUniqueSlugAsync(
        Guid memberId, string title, HashSet<string> used, CancellationToken ct)
    {
        var baseSlug = Slugify(title);
        if (used.Add(baseSlug)) return baseSlug;
        for (var i = 2; i < 100; i++)
        {
            var candidate = $"{baseSlug}-{i}";
            if (candidate.Length <= 80 && used.Add(candidate)) return candidate;
        }
        return $"{baseSlug}-{Guid.NewGuid():N}"[..80];
    }

    private static string Slugify(string title)
    {
        var chars = title.Trim().ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : '-')
            .ToArray();
        var slug = string.Join('-', new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (slug.Length > 80) slug = slug[..80].TrimEnd('-');
        return string.IsNullOrEmpty(slug) ? "entry" : slug;
    }
}
