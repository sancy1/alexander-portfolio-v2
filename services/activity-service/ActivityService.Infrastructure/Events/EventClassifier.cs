// File: ActivityService.Infrastructure/Events/EventClassifier.cs
// Purpose: Maps (sourceService, eventType) → activity classification.
//          Table-driven so new services/events are added by extending the map.
//          Unmapped events fall back to system/unmapped — never dropped.
//          Rules verified against actual producer emitters (2026-11-30 audit).

using System.Text.Json;

namespace ActivityService.Infrastructure.Events;

/// <summary>The projected classification for one event.</summary>
public sealed record ActivityClassification(
    string Category,
    string Subtype,
    string Title,
    string? Meta,
    Guid? ActorId,
    string? TargetType,
    string? TargetId,
    string? TargetLabel);

/// <summary>
/// Static classifier. Each rule: eventType → category, subtype, title/meta
/// templates with {field} placeholders resolved from the event payload.
/// </summary>
public static class EventClassifier
{
    private sealed record Rule(
        string Category,
        string Subtype,
        string TitleTemplate,
        string? MetaTemplate,
        string? TargetType,
        Func<JsonElement?, (string? Id, string? Label)>? TargetExtractor);

    // ---- Rule table -------------------------------------------------------
    // Key: "sourceService|eventType" (sourceService may be "*" for global match).
    // Verified against producer emitters — see docs/new tasks/activity-center-design.md §3.
    private static readonly Dictionary<string, Rule> Rules = new(StringComparer.OrdinalIgnoreCase)
    {
        // ---- auth-service: account lifecycle & security ----
        ["auth-service|social.user.registered"] = new("system", "account_created",
            "Joined the platform", null, null, null),
        ["auth-service|social.user.loggedin"] = new("system", "signed_in",
            "Signed in", null, null, null),
        ["auth-service|social.user.public_profile_updated"] = new("system", "profile_updated",
            "Updated public profile", null, "user", P("userId", "displayName")),
        ["auth-service|social.user.soft_deleted"] = new("system", "account_deleted",
            "Account scheduled for deletion", null, null, null),
        ["auth-service|social.user.permanently_deleted"] = new("system", "account_deleted",
            "Account permanently deleted", null, null, null),
        ["auth-service|admin.registered"] = new("system", "account_created",
            "Admin account created", null, null, null),
        ["auth-service|admin.loggedout"] = new("system", "signed_out",
            "Signed out", null, null, null),
        ["auth-service|admin.profile.updated"] = new("system", "profile_updated",
            "Updated admin profile", null, null, null),
        ["auth-service|admin.public_profile_updated"] = new("system", "profile_updated",
            "Updated public profile", null, null, null),
        ["auth-service|admin.password.changed"] = new("system", "password_changed",
            "Changed password", null, null, null),
        ["auth-service|admin.account.soft_deleted"] = new("system", "account_deleted",
            "Admin account scheduled for deletion", null, null, null),
        ["auth-service|admin.account.permanently_deleted"] = new("system", "account_deleted",
            "Admin account permanently deleted", null, null, null),
        ["auth-service|security.failed_login"] = new("system", "security_alert",
            "Failed login attempt", null, null, null),
        ["auth-service|security.failed_oauth"] = new("system", "security_alert",
            "Failed social login", null, null, null),
        ["auth-service|security.failed_password_reset"] = new("system", "security_alert",
            "Failed password reset attempt", null, null, null),
        ["auth-service|security.password_reset"] = new("system", "password_reset",
            "Password reset completed", null, null, null),
        ["auth-service|security.failed_password_change"] = new("system", "security_alert",
            "Failed password change attempt", null, null, null),
        ["auth-service|user.unblocked"] = new("system", "unblocked",
            "Account unblocked", null, "user", P("userId", "displayName")),

        // ---- blog-service: writing / reading / social ----
        // Actor-side events (userId = the person who did the thing).
        ["blog-service|blog.post.created"] = new("writing", "post_created",
            "Created \"{title}\"", "{status}", "post", P("postId", "title")),
        ["blog-service|blog.post.updated"] = new("writing", "post_updated",
            "Updated \"{title}\"", "{status}", "post", P("postId", "title")),
        ["blog-service|blog.post.deleted"] = new("writing", "post_deleted",
            "Deleted \"{title}\"", null, "post", P("postId", "title")),
        ["blog-service|blog.post.published"] = new("writing", "post_published",
            "Published \"{title}\"", "{category}", "post", P("postId", "title")),
        ["blog-service|blog.post.scheduled"] = new("writing", "post_scheduled",
            "Scheduled \"{title}\"", null, "post", P("postId", "title")),
        ["blog-service|blog.post.reacted"] = new("social", "reacted",
            "Reacted to \"{postTitle}\"", "{type}", "post", P("postId", "postTitle")),
        ["blog-service|blog.post.bookmarked"] = new("reading", "saved",
            "Saved \"{postTitle}\"", "Added to Reading list", "post", P("postId", "postTitle")),
        ["blog-service|blog.post.share"] = new("social", "shared",
            "Shared \"{postTitle}\"", "{platform}", "post", P("postId", "postTitle")),
        ["blog-service|blog.comment.posted"] = new("social", "comment_posted",
            "Replied on \"{postTitle}\"", null, "comment", P("commentId", "postTitle")),
        ["blog-service|blog.user.follow"] = new("social", "following",
            "Started following a member", null, "user", P("followeeId", "displayName")),
        // Recipient-side events (userId = the person who received the action).
        ["blog-service|blog.post.reaction"] = new("social", "reaction_received",
            "Your post received a {type}", null, "post", P("postId", "postTitle")),
        ["blog-service|blog.post.shared"] = new("social", "share_received",
            "Your post was shared", "{platform}", "post", P("postId", "postTitle")),
        ["blog-service|blog.comment.created"] = new("social", "comment_received",
            "New comment on \"{postTitle}\"", null, "comment", P("commentId", "postTitle")),
        ["blog-service|blog.comment.quarantined"] = new("system", "moderation",
            "A comment on your post was flagged", null, "comment", P("commentId", null)),
        ["blog-service|blog.user.followed"] = new("social", "new_follower",
            "Gained a new follower", null, "user", P("followerId", "displayName")),
        ["blog-service|blog.user.suspended"] = new("system", "moderation",
            "Account suspended", null, null, null),
        ["blog-service|blog.user.unsuspended"] = new("system", "moderation",
            "Account reinstated", null, null, null),
        ["blog-service|blog.author.deleted"] = new("system", "account_deleted",
            "Blog profile deleted", null, null, null),

        // ---- record-service: community record ----
        ["record-service|record.profile.updated"] = new("writing", "profile_updated",
            "Updated community record", null, "user", P("memberId", "username")),
        ["record-service|record.member.deleted"] = new("system", "account_deleted",
            "Community record deleted", null, null, null),
        ["record-service|record.entry.created"] = new("writing", "entry_created",
            "Added \"{title}\" in {section}", null, "entry", P("entryId", "title")),
        ["record-service|record.entry.updated"] = new("writing", "entry_updated",
            "Updated an entry in {section}", null, "entry", P("entryId", null)),
        ["record-service|record.entry.deleted"] = new("writing", "entry_deleted",
            "Removed an entry from {section}", null, "entry", P("entryId", null)),
        ["record-service|record.section.replaced"] = new("writing", "section_replaced",
            "Rewrote {section} section", "{count} entries", "section", null),
        ["record-service|record.media.uploaded"] = new("writing", "media_uploaded",
            "Uploaded \"{fileName}\"", null, "media", P("assetId", "fileName")),
        ["record-service|record.media.deleted"] = new("writing", "media_deleted",
            "Deleted \"{fileName}\"", null, "media", P("assetId", "fileName")),

        // ---- project-service: showcase projects (admin-curated) ----
        ["project-service|project.created"] = new("writing", "project_created",
            "Created project \"{name}\"", "{tab}", "project", P("projectId", "name")),
        ["project-service|project.updated"] = new("writing", "project_updated",
            "Updated project \"{slug}\"", null, "project", P("projectId", "slug")),
        ["project-service|project.deleted"] = new("writing", "project_deleted",
            "Archived project \"{slug}\"", null, "project", P("projectId", "slug")),
        ["project-service|project.published"] = new("writing", "project_published",
            "Published project \"{slug}\"", "v{version}", "project", P("projectId", "slug")),
        ["project-service|project.unpublished"] = new("writing", "project_unpublished",
            "Unpublished project \"{slug}\"", null, "project", P("projectId", "slug")),
        ["project-service|project.archived"] = new("writing", "project_archived",
            "Archived project \"{slug}\"", null, "project", P("projectId", "slug")),
        ["project-service|project.restored"] = new("writing", "project_restored",
            "Restored project \"{slug}\" to v{restoredFrom}", null, "project", P("projectId", "slug")),
        ["project-service|project.media.uploaded"] = new("writing", "media_uploaded",
            "Uploaded \"{fileName}\"", null, "media", P("assetId", "fileName")),
        ["project-service|project.media.deleted"] = new("writing", "media_deleted",
            "Deleted \"{fileName}\"", null, "media", P("assetId", "fileName")),

        // ---- ai-studio: AI generation (flat payload, userId at root) ----
        ["ai-studio|ai.generation.completed"] = new("ai", "ai_generation",
            "AI generated content", "{provider} · {model}", "draft", P("jobId", "model")),
        ["ai-studio|ai.automation.completed"] = new("ai", "ai_automation",
            "AI automation finished", null, null, null),
        ["ai-studio|ai.automation.failed"] = new("ai", "ai_job_failed",
            "AI automation failed", null, null, null),
    };

    /// <summary>
    /// Classify an event. Returns system/unmapped for unknown types.
    /// </summary>
    public static ActivityClassification Classify(
        string eventType, string sourceService, JsonElement? payload)
    {
        var key = $"{sourceService}|{eventType}";
        if (!Rules.TryGetValue(key, out var rule))
        {
            // Try global match (sourceService = "*") for cross-service event types.
            if (!Rules.TryGetValue($"*|{eventType}", out rule))
            {
                return new ActivityClassification(
                    Category: "system",
                    Subtype: "unmapped",
                    Title: Humanize(eventType),
                    Meta: sourceService,
                    ActorId: null,
                    TargetType: null,
                    TargetId: null,
                    TargetLabel: null);
            }
        }

        var (targetId, targetLabel) = rule.TargetExtractor?.Invoke(payload) ?? (null, null);

        return new ActivityClassification(
            Category: rule.Category,
            Subtype: rule.Subtype,
            Title: Render(rule.TitleTemplate, payload),
            Meta: rule.MetaTemplate is null ? null : Render(rule.MetaTemplate, payload),
            ActorId: null, // actor = event userId, resolved by caller
            TargetType: rule.TargetType,
            TargetId: targetId,
            TargetLabel: targetLabel);
    }

    // ---- Helpers ----------------------------------------------------------

    /// <summary>Extractor: pull id + label fields from payload.</summary>
    private static Func<JsonElement?, (string? Id, string? Label)> P(string idField, string labelField)
        => payload =>
        {
            if (payload is not { } p) return (null, null);
            var id = GetString(p, idField) ?? GetString(p, "id");
            var label = labelField is null ? null
                : GetString(p, labelField) ?? GetString(p, "title") ?? GetString(p, "name") ?? GetString(p, "displayName");
            return (id, label);
        };

    private static string? GetString(JsonElement el, string name)
        => el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;

    /// <summary>Render {field} placeholders from payload; missing → empty.</summary>
    private static string Render(string template, JsonElement? payload)
    {
        if (payload is not { } p) return template;
        var result = template;
        foreach (var prop in p.EnumerateObject())
        {
            if (prop.Value.ValueKind == JsonValueKind.String)
            {
                result = result.Replace("{" + prop.Name + "}", prop.Value.GetString() ?? "", StringComparison.Ordinal);
            }
        }
        // Strip unresolved placeholders.
        var open = result.IndexOf('{');
        while (open >= 0)
        {
            var close = result.IndexOf('}', open);
            if (close < 0) break;
            result = result.Remove(open, close - open + 1);
            open = result.IndexOf('{');
        }
        return result.Trim();
    }

    private static string Humanize(string eventType)
    {
        var parts = eventType.Split('.');
        var last = parts.Length > 0 ? parts[^1] : eventType;
        return string.Join(' ', System.Text.RegularExpressions.Regex
            .Split(last, "(?<=[a-z])(?=[A-Z])|_")
            .Where(s => s.Length > 0));
    }
}
