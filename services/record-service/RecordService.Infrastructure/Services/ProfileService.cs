// File: RecordService.Infrastructure/Services/ProfileService.cs
// layer:    Infrastructure / Services
// purpose:  Community-record profile reads — public aggregate by username and
//           owner view by member id. Read-only; writes flow through auth-service.

using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using RecordService.Application.Interfaces.Messaging;
using RecordService.Domain.Entities;
using RecordService.Infrastructure.Persistence;
using RecordService.Infrastructure.Resilience;

namespace RecordService.Infrastructure.Services;

/// <summary>Profile read models and queries for the community record.</summary>
public sealed class ProfileService
{
    private const string CacheKeyPrefix = "record:profile:";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

    private static readonly Regex UsernamePattern = new(
        "^[a-z0-9][a-z0-9-]{1,48}[a-z0-9]$", RegexOptions.Compiled);

    private readonly AppDbContext _db;
    private readonly IDistributedCache _cache;
    private readonly IOutboxEmitter _outbox;
    private readonly ILogger<ProfileService> _logger;

    public ProfileService(
        AppDbContext db, IDistributedCache cache, IOutboxEmitter outbox,
        ILogger<ProfileService> logger)
    {
        _db = db;
        _cache = cache;
        _outbox = outbox;
        _logger = logger;
    }

    /// <summary>Public profile aggregate: member + entries grouped by section + stats.</summary>
    /// <returns>Null when the username does not exist or the member is deleted.</returns>
    public async Task<PublicProfile?> GetPublicByUsernameAsync(string username, CancellationToken ct = default)
    {
        var normalized = username.Trim().ToLowerInvariant();
        var cacheKey = CacheKeyPrefix + normalized;

        var member = await _db.RecordMembers.AsNoTracking()
            .FirstOrDefaultAsync(m => m.NormalizedUsername == normalized
                && m.Status == "active", ct);
        if (member is null) return null;

        var entries = await _db.PortfolioEntries.AsNoTracking()
            .Where(e => e.MemberId == member.Id)
            .OrderBy(e => e.Section).ThenBy(e => e.SortOrder).ThenBy(e => e.CreatedAt)
            .ToListAsync(ct);

        var sections = entries
            .GroupBy(e => e.Section)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<PortfolioEntry>)g.ToList());

        return new PublicProfile(member, sections, BuildStats(member, entries));
    }

    /// <summary>Owner view: member + all entries (same shape, used by the editor).</summary>
    public async Task<PublicProfile?> GetByMemberIdAsync(Guid memberId, CancellationToken ct = default)
    {
        var member = await _db.RecordMembers.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == memberId, ct);
        if (member is null) return null;

        var entries = await _db.PortfolioEntries.AsNoTracking()
            .Where(e => e.MemberId == member.Id)
            .OrderBy(e => e.Section).ThenBy(e => e.SortOrder).ThenBy(e => e.CreatedAt)
            .ToListAsync(ct);

        var sections = entries
            .GroupBy(e => e.Section)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<PortfolioEntry>)g.ToList());

        return new PublicProfile(member, sections, BuildStats(member, entries));
    }

    /// <summary>Check whether a username is already taken (for claim flows).</summary>
    public async Task<bool> IsUsernameTakenAsync(string username, Guid? excludeMemberId, CancellationToken ct = default)
    {
        var normalized = username.Trim().ToLowerInvariant();
        return await _db.RecordMembers.AnyAsync(m =>
            m.NormalizedUsername == normalized && m.Id != excludeMemberId, ct);
    }

    /// <summary>
    /// Owner profile update. Validates fields, enforces username uniqueness,
    /// persists inside a resilient transaction with a record.profile.updated
    /// outbox event, then invalidates the public cache.
    /// </summary>
    /// <returns>(member, null) on success; (null, errorCode) on failure.</returns>
    public async Task<(RecordMember? Member, string? Error)> UpdateProfileAsync(
        Guid memberId, ProfileUpdate update, CancellationToken ct = default)
    {
        var res = await UpdateProfileCoreAsync(memberId, update, ct);
        if (res.Member is null) return (null, res.Error);

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            await _db.SaveChangesAsync(ct);
        }, ct);

        if (res.OldUsername is not null) await InvalidateAsync(res.OldUsername, ct);
        if (!string.Equals(res.OldUsername, res.Member.NormalizedUsername, StringComparison.Ordinal))
            await InvalidateAsync(res.Member.NormalizedUsername, ct);

        _logger.LogInformation("Profile updated for member {MemberId}", memberId);
        return (res.Member, null);
    }

    /// <summary>
    /// Transactional core: validates, mutates the tracked member and stages the
    /// outbox event — but does NOT save. Caller owns the transaction/SaveChanges.
    /// Used by Studio full-publish to keep profile + sections atomic (F-09).
    /// </summary>
    internal async Task<ProfileUpdateResult> UpdateProfileCoreAsync(
        Guid memberId, ProfileUpdate update, CancellationToken ct = default)
    {
        var member = await _db.RecordMembers
            .FirstOrDefaultAsync(m => m.Id == memberId, ct);
        if (member is null) return new ProfileUpdateResult(null, "not_found", null);
        if (member.Status != "active") return new ProfileUpdateResult(null, "account_inactive", null);

        var error = Validate(update);
        if (error is not null) return new ProfileUpdateResult(null, error, null);

        var oldUsername = member.NormalizedUsername;

        // Username change — must be unique.
        if (update.Username is not null)
        {
            var normalized = update.Username.Trim().ToLowerInvariant();
            if (!UsernamePattern.IsMatch(normalized)) return new ProfileUpdateResult(null, "invalid_username", null);
            if (!string.Equals(normalized, member.NormalizedUsername, StringComparison.Ordinal))
            {
                var taken = await _db.RecordMembers.AnyAsync(m =>
                    m.NormalizedUsername == normalized && m.Id != memberId, ct);
                if (taken) return new ProfileUpdateResult(null, "username_taken", null);
                member.Username = normalized;
                member.NormalizedUsername = normalized;
            }
        }

        if (update.DisplayName is not null) member.DisplayName = Truncate(update.DisplayName, 120);
        if (update.FullName is not null) member.FullName = Truncate(update.FullName, 160);
        if (update.JobTitle is not null) member.JobTitle = Truncate(update.JobTitle, 120);
        if (update.Headline is not null) member.Headline = Truncate(update.Headline, 200);
        if (update.Tagline is not null) member.Tagline = Truncate(update.Tagline, 200);
        if (update.Bio is not null) member.Bio = Truncate(update.Bio, 5000);
        if (update.Phone is not null) member.Phone = Truncate(update.Phone, 40);
        if (update.Location is not null) member.Location = Truncate(update.Location, 120);
        if (update.Website is not null)
        {
            var site = update.Website.Trim();
            if (site.Length > 0 && !site.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return new ProfileUpdateResult(null, "invalid_website", null);
            member.Website = Truncate(site, 300);
        }
        if (update.SocialLinks is not null)
        {
            if (update.SocialLinks.Length > 4000) return new ProfileUpdateResult(null, "social_links_too_large", null);
            var normalized = NormalizeSocialLinks(update.SocialLinks);
            if (normalized is null) return new ProfileUpdateResult(null, "invalid_social_links", null);
            member.SocialLinks = normalized;
        }
        if (update.ContactEmail is not null)
        {
            var email = update.ContactEmail.Trim();
            if (email.Length > 0 && !email.Contains('@')) return new ProfileUpdateResult(null, "invalid_contact_email", null);
            member.ContactEmail = Truncate(email, 200);
        }
        if (update.IsAvailable is not null) member.IsAvailable = update.IsAvailable.Value;

        member.UpdatedAt = DateTime.UtcNow;

        await _outbox.EmitAsync(
            memberId, "user", "record.profile.updated", "record.profile.updated",
            new
            {
                memberId,
                username = member.Username,
                previousUsername = oldUsername == member.NormalizedUsername ? null : oldUsername,
                fields = new
                {
                    displayName = member.DisplayName,
                    headline = member.Headline,
                    contactEmail = member.ContactEmail,
                    isAvailable = member.IsAvailable,
                },
            },
            ct: ct);

        return new ProfileUpdateResult(member, null, oldUsername);
    }

    private static string? Validate(ProfileUpdate u)
    {
        if (u.DisplayName is { Length: > 120 }) return "display_name_too_long";
        if (u.FullName is { Length: > 160 }) return "full_name_too_long";
        if (u.JobTitle is { Length: > 120 }) return "job_title_too_long";
        if (u.Headline is { Length: > 200 }) return "headline_too_long";
        if (u.Tagline is { Length: > 200 }) return "tagline_too_long";
        if (u.Bio is { Length: > 5000 }) return "bio_too_long";
        if (u.Phone is { Length: > 40 }) return "phone_too_long";
        if (u.Location is { Length: > 120 }) return "location_too_long";
        if (u.Website is { Length: > 300 }) return "website_too_long";
        if (u.ContactEmail is { Length: > 200 }) return "contact_email_too_long";
        return null;
    }

    // F3: social handle validation. Known keys accept a handle or an https URL;
    // unknown keys are only allowed with https URLs. Anything else (javascript:,
    // spaces, overlong) is rejected.
    private static readonly IReadOnlyDictionary<string, Regex> SocialHandlePatterns =
        new Dictionary<string, Regex>(StringComparer.OrdinalIgnoreCase)
        {
            ["github"] = new(@"^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})$", RegexOptions.Compiled),
            ["x"] = new(@"^[A-Za-z0-9_]{1,15}$", RegexOptions.Compiled),
            ["twitter"] = new(@"^[A-Za-z0-9_]{1,15}$", RegexOptions.Compiled),
            ["linkedin"] = new(@"^[A-Za-z0-9-]{3,100}$", RegexOptions.Compiled),
            ["instagram"] = new(@"^[A-Za-z0-9._]{1,30}$", RegexOptions.Compiled),
            ["facebook"] = new(@"^[A-Za-z0-9.]{1,50}$", RegexOptions.Compiled),
            ["youtube"] = new(@"^@?[A-Za-z0-9_-]{1,50}$", RegexOptions.Compiled),
        };

    private static string? NormalizeSocialLinks(string json)
    {
        JsonElement root;
        try { root = JsonDocument.Parse(json).RootElement.Clone(); }
        catch (JsonException) { return null; }
        if (root.ValueKind != JsonValueKind.Object) return null;

        var output = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in root.EnumerateObject())
        {
            if (prop.Value.ValueKind != JsonValueKind.String) return null;
            var value = prop.Value.GetString()?.Trim();
            if (string.IsNullOrEmpty(value)) continue;
            if (value.Length > 300) return null;

            var isHttps = value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            if (SocialHandlePatterns.TryGetValue(prop.Name, out var pattern))
            {
                if (!isHttps && !pattern.IsMatch(value)) return null;
            }
            else if (!isHttps)
            {
                return null; // unknown keys must be https URLs
            }
            output[prop.Name.ToLowerInvariant()] = value;
        }
        return JsonSerializer.Serialize(output);
    }

    private static string? Truncate(string? value, int max)
    {
        if (value is null) return null;
        var trimmed = value.Trim();
        if (trimmed.Length == 0) return null;
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }

    /// <summary>Invalidate the cached public profile after a mutation.</summary>
    public async Task InvalidateAsync(string username, CancellationToken ct = default)
    {
        try
        {
            await _cache.RemoveAsync(CacheKeyPrefix + username.Trim().ToLowerInvariant(), ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to invalidate record profile cache for {Username}", username);
        }
    }

    private static ProfileStats BuildStats(RecordMember member, IReadOnlyList<PortfolioEntry> entries)
    {
        var projects = entries.Count(e => e.Section == "projects");
        var technologies = entries
            .Where(e => e.Section == "technology")
            .SelectMany(e => (e.Tags ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        var certifications = entries.Count(e => e.Section == "certifications");
        var awards = entries.Count(e => e.Section == "awards");
        var experience = entries.Count(e => e.Section == "experience");

        return new ProfileStats(projects, technologies, certifications, awards, experience, member.CreatedAt);
    }
}

/// <summary>Public profile aggregate returned by the read endpoints.</summary>
public sealed record PublicProfile(
    RecordMember Member,
    IReadOnlyDictionary<string, IReadOnlyList<PortfolioEntry>> Sections,
    ProfileStats Stats);

/// <summary>Header counters derived from section contents.</summary>
public sealed record ProfileStats(
    int Projects,
    int Technologies,
    int Certifications,
    int Awards,
    int Experience,
    DateTime MemberSince);

/// <summary>Result of the profile-update core (no save performed).</summary>
internal sealed record ProfileUpdateResult(RecordMember? Member, string? Error, string? OldUsername);

/// <summary>
/// Owner profile patch — every field optional; null means "leave unchanged".
/// Empty string clears a field (except Username, which must stay valid).
/// </summary>
public sealed record ProfileUpdate(
    string? Username = null,
    string? DisplayName = null,
    string? FullName = null,
    string? JobTitle = null,
    string? Headline = null,
    string? Tagline = null,
    string? Bio = null,
    string? Phone = null,
    string? Location = null,
    string? Website = null,
    string? SocialLinks = null,
    string? ContactEmail = null,
    bool? IsAvailable = null);
