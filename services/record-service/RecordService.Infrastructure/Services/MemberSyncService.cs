// filepath: RecordService.Infrastructure/Services/MemberSyncService.cs
// layer:    Infrastructure / Services
// purpose:  Upserts record.record_members from auth-service event envelopes
// spec:     BLOG_SCHEMA_MERGED.md section 4.1 — auth projection, never queries public.*

using System.Text.Json;
using System.Text.RegularExpressions;
using RecordService.Application.Interfaces.Messaging;
using RecordService.Domain.Entities;
using RecordService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace RecordService.Infrastructure.Services;

/// <summary>
/// Applies auth-service user lifecycle events to the local blog_members projection.
/// All methods are idempotent: replaying the same event produces the same row state.
/// </summary>
/// <remarks>
/// Payload contract (auth EventEnvelope, camelCase):
///   { eventId, eventType, sourceService, userId, userType, payload: { ... } }
/// Member fields are read defensively from the nested payload object — auth emits
/// different field sets per event (registration has displayName/email/provider;
/// profile updates may add username/avatarUrl/website/bio).
/// </remarks>
public sealed class MemberSyncService
{
    private static readonly Regex UsernameInvalidChars = new("[^a-z0-9_.-]", RegexOptions.Compiled);
    private const int UsernameMaxLength = 80;

    private readonly AppDbContext _db;
    private readonly ILogger<MemberSyncService> _logger;
    private readonly IDistributedCache _cache;
    private readonly IOutboxEmitter _outbox;

    /// <summary>Creates the sync service.</summary>
    public MemberSyncService(
        AppDbContext db,
        ILogger<MemberSyncService> logger,
        IDistributedCache cache,
        IOutboxEmitter outbox)
    {
        _db = db;
        _logger = logger;
        _cache = cache;
        _outbox = outbox;
    }

    /// <summary>Upsert on register/login/profile-update. Sets status=active.</summary>
    public Task UpsertActiveAsync(string payloadJson, CancellationToken ct = default)
        => ApplyAsync(payloadJson, MemberStatus.Active, ct);

    /// <summary>Soft-deleted account: member stays but is suspended from blog actions.</summary>
    public Task MarkSuspendedAsync(string payloadJson, CancellationToken ct = default)
        => ApplyAsync(payloadJson, MemberStatus.Suspended, ct);

    /// <summary>Permanently deleted account: terminal status, profile fields retained for referential display.</summary>
    public Task MarkDeletedAsync(string payloadJson, CancellationToken ct = default)
        => ApplyAsync(payloadJson, MemberStatus.Deleted, ct);

    private async Task ApplyAsync(string payloadJson, string status, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(payloadJson);
        var root = doc.RootElement;

        var userId = ReadGuid(root, "userId", "user_id");
        if (userId is null)
        {
            _logger.LogWarning("Member sync skipped: envelope has no userId. EventType={EventType}",
                ReadString(root, "eventType"));
            return;
        }

        var inner = ReadObject(root, "payload") ?? root;

        var member = await _db.RecordMembers.FirstOrDefaultAsync(m => m.Id == userId.Value, ct);
        var isNew = member is null;
        member ??= new RecordMember { Id = userId.Value, CreatedAt = DateTime.UtcNow };

        // ---- Identity fields (only overwrite when the event carries a value) ----
        var email = ReadString(inner, "email");
        if (!string.IsNullOrWhiteSpace(email)) member.Email = email.Trim();

        var displayName = ReadString(inner, "displayName", "display_name", "name");
        if (!string.IsNullOrWhiteSpace(displayName)) member.DisplayName = displayName.Trim();

        var avatarUrl = ReadString(inner, "avatarUrl", "avatar_url", "picture");
        if (!string.IsNullOrWhiteSpace(avatarUrl)) member.AvatarUrl = avatarUrl.Trim();

        var bio = ReadString(inner, "bio");
        if (bio is not null) member.Bio = bio;

        var website = ReadString(inner, "website", "websiteUrl", "website_url");
        if (website is not null) member.Website = website;

        // ---- Community-record profile fields (auth public-profile payload) ----
        var fullName = ReadString(inner, "fullName", "full_name");
        if (fullName is not null) member.FullName = fullName;

        var jobTitle = ReadString(inner, "jobTitle", "job_title");
        if (jobTitle is not null) member.JobTitle = jobTitle;

        var headline = ReadString(inner, "headline");
        if (headline is not null) member.Headline = headline;

        var tagline = ReadString(inner, "tagline");
        if (tagline is not null) member.Tagline = tagline;

        var phone = ReadString(inner, "phone");
        if (phone is not null) member.Phone = phone;

        var location = ReadString(inner, "location");
        if (location is not null) member.Location = location;

        var socialLinks = ReadString(inner, "socialLinks", "social_links");
        if (socialLinks is not null) member.SocialLinks = socialLinks;

        var contactEmail = ReadString(inner, "contactEmail", "contact_email");
        if (contactEmail is not null) member.ContactEmail = contactEmail.Trim().ToLowerInvariant();

        if (ReadBool(inner, "isAvailable", "is_available") is { } available)
            member.IsAvailable = available;

        var provider = ReadString(inner, "provider", "authProvider", "auth_provider");
        if (!string.IsNullOrWhiteSpace(provider)) member.AuthProvider = provider.ToLowerInvariant();

        var role = ReadString(inner, "role");
        if (!string.IsNullOrWhiteSpace(role) && IsValidRole(role)) member.Role = role.ToLowerInvariant();

        // Username: prefer explicit, else derive from email local-part. Only set on
        // create or when the member has none — auth remains authoritative for renames
        // via profile_updated events that carry username explicitly.
        var username = ReadString(inner, "username", "userName", "user_name");
        if (string.IsNullOrWhiteSpace(member.Username))
        {
            username ??= DeriveUsernameFromEmail(member.Email);
            if (!string.IsNullOrWhiteSpace(username))
            {
                member.Username = await EnsureUniqueUsernameAsync(username, member.Id, ct);
                member.NormalizedUsername = member.Username.ToLowerInvariant();
            }
        }
        else if (!string.IsNullOrWhiteSpace(username))
        {
            var normalized = username.Trim().ToLowerInvariant();
            var taken = await _db.RecordMembers
                .AnyAsync(m => m.NormalizedUsername == normalized && m.Id != member.Id, ct);
            if (!taken)
            {
                member.Username = username.Trim();
                member.NormalizedUsername = normalized;
            }
        }

        var wasDeleted = member.Status == MemberStatus.Deleted;
        member.Status = status;
        member.SyncedAt = DateTime.UtcNow;
        member.UpdatedAt = isNew ? null : DateTime.UtcNow;

        if (isNew)
        {
            _db.RecordMembers.Add(member);
        }

        // Terminal transition only: emit record.member.deleted once. Replays of the
        // same inbox event are deduped upstream; a retry after partial failure sees
        // wasDeleted=true and does not re-emit.
        if (status == MemberStatus.Deleted && !wasDeleted)
        {
            await _outbox.EmitAsync(
                member.Id,
                "user",
                "record.member.deleted",
                "record.member.deleted",
                new
                {
                    authorId = member.Id,
                    username = member.Username,
                    displayName = member.DisplayName,
                    deletedAt = DateTime.UtcNow
                },
                ct: ct);
        }

        await _db.SaveChangesAsync(ct);

        // Invalidate the cached public author profile on every sync — profile
        // fields may have changed (S05 contract: record:member:{userId}:profile).
        try
        {
            await _cache.RemoveAsync($"record:member:{member.Id}:profile", ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to invalidate author profile cache for {UserId}", member.Id);
        }

        _logger.LogInformation(
            "Member {Action} for user {UserId} (status={Status}, username={Username})",
            isNew ? "created" : "updated", member.Id, member.Status, member.Username);
    }

    private async Task<string> EnsureUniqueUsernameAsync(string candidate, Guid memberId, CancellationToken ct)
    {
        var baseName = SanitizeUsername(candidate);
        if (string.IsNullOrEmpty(baseName)) baseName = "user";

        var normalized = baseName.ToLowerInvariant();
        if (!await _db.RecordMembers.AnyAsync(m => m.NormalizedUsername == normalized && m.Id != memberId, ct))
        {
            return baseName;
        }

        // Collision: append short deterministic suffix from the member id
        var suffix = memberId.ToString("N")[..6];
        var withSuffix = Truncate(baseName, UsernameMaxLength - suffix.Length - 1) + "-" + suffix;
        return withSuffix;
    }

    private static string? DeriveUsernameFromEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var at = email.IndexOf('@');
        var local = at > 0 ? email[..at] : email;
        return SanitizeUsername(local);
    }

    private static string SanitizeUsername(string raw)
    {
        var cleaned = UsernameInvalidChars.Replace(raw.Trim().ToLowerInvariant(), "");
        cleaned = cleaned.Trim('.', '-', '_');
        return Truncate(cleaned, UsernameMaxLength);
    }

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : value[..max];

    private static bool IsValidRole(string role)
        => role.Equals("reader", StringComparison.OrdinalIgnoreCase)
        || role.Equals("author", StringComparison.OrdinalIgnoreCase)
        || role.Equals("admin", StringComparison.OrdinalIgnoreCase);

    private static string? ReadString(JsonElement el, params string[] names)
    {
        foreach (var name in names)
        {
            if (el.ValueKind == JsonValueKind.Object
                && el.TryGetProperty(name, out var prop)
                && prop.ValueKind == JsonValueKind.String)
            {
                var s = prop.GetString();
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
        }
        return null;
    }

    private static Guid? ReadGuid(JsonElement el, params string[] names)
    {
        foreach (var name in names)
        {
            if (el.ValueKind == JsonValueKind.Object
                && el.TryGetProperty(name, out var prop))
            {
                if (prop.ValueKind == JsonValueKind.String
                    && Guid.TryParse(prop.GetString(), out var g)) return g;
            }
        }
        return null;
    }

    private static bool? ReadBool(JsonElement el, params string[] names)
    {
        foreach (var name in names)
        {
            if (el.ValueKind == JsonValueKind.Object
                && el.TryGetProperty(name, out var prop)
                && prop.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                return prop.GetBoolean();
            }
        }
        return null;
    }

    private static JsonElement? ReadObject(JsonElement el, string name)
    {
        if (el.ValueKind == JsonValueKind.Object
            && el.TryGetProperty(name, out var prop)
            && prop.ValueKind == JsonValueKind.Object)
        {
            return prop;
        }
        return null;
    }

    private static class MemberStatus
    {
        public const string Active = "active";
        public const string Suspended = "suspended";
        public const string Deleted = "deleted";
    }
}
