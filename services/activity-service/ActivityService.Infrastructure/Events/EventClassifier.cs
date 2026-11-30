// File: ActivityService.Infrastructure/Events/EventClassifier.cs
// Purpose: Maps (sourceService, eventType) → activity classification.
//          Table-driven so new services/events are added by extending the map.
//          Unmapped events fall back to system/unmapped — never dropped.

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
/// Static classifier. Each rule: eventType pattern → category, subtype, title/meta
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
    private static readonly Dictionary<string, Rule> Rules = new(StringComparer.OrdinalIgnoreCase)
    {
        // ---- auth-service: account lifecycle ----
        ["auth-service|social.user.registered"] = new("system", "account_created",
            "Joined the platform", null, null, null),
        ["auth-service|social.user.loggedin"] = new("system", "signed_in",
            "Signed in", null, null, null),
        ["auth-service|social.user.profile_updated"] = new("system", "profile_updated",
            "Updated profile", null, "user", P("userId", "displayName")),
        ["auth-service|social.user.soft_deleted"] = new("system", "account_deleted",
            "Account scheduled for deletion", null, null, null),
        ["auth-service|social.user.permanently_deleted"] = new("system", "account_deleted",
            "Account permanently deleted", null, null, null),
        ["auth-service|admin.loggedin"] = new("system", "signed_in",
            "Signed in", null, null, null),
        ["auth-service|admin.loggedout"] = new("system", "signed_out",
            "Signed out", null, null, null),
        ["auth-service|admin.registered"] = new("system", "account_created",
            "Admin account created", null, null, null),
        ["auth-service|admin.profile.updated"] = new("system", "profile_updated",
            "Updated admin profile", null, null, null),
        ["auth-service|security.failed_login"] = new("system", "security_alert",
            "Failed login attempt", null, null, null),
        ["auth-service|security.failed_oauth"] = new("system", "security_alert",
            "Failed social login", null, null, null),

        // ---- blog-service: writing / reading / social ----
        ["blog-service|post.published"] = new("writing", "post_published",
            "Published \"{title}\"", "{category}", "post", P("postId", "title")),
        ["blog-service|post.draft_saved"] = new("writing", "draft_saved",
            "Saved draft \"{title}\"", null, "post", P("postId", "title")),
        ["blog-service|post.created"] = new("writing", "post_created",
            "Created \"{title}\"", null, "post", P("postId", "title")),
        ["blog-service|post.updated"] = new("writing", "post_updated",
            "Updated \"{title}\"", null, "post", P("postId", "title")),
        ["blog-service|post.deleted"] = new("writing", "post_deleted",
            "Deleted \"{title}\"", null, "post", P("postId", "title")),
        ["blog-service|comment.created"] = new("social", "comment_posted",
            "Replied on \"{postTitle}\"", null, "comment", P("commentId", "postTitle")),
        ["blog-service|comment.received"] = new("social", "comment_received",
            "New comment on \"{postTitle}\"", "{preview}", "comment", P("commentId", "postTitle")),
        ["blog-service|reaction.created"] = new("social", "liked",
            "Liked \"{postTitle}\"", null, "post", P("postId", "postTitle")),
        ["blog-service|reaction.removed"] = new("social", "unliked",
            "Removed like on \"{postTitle}\"", null, "post", P("postId", "postTitle")),
        ["blog-service|post.bookmarked"] = new("reading", "saved",
            "Saved \"{postTitle}\"", "Added to Reading list", "post", P("postId", "postTitle")),
        ["blog-service|post.viewed"] = new("reading", "finished_reading",
            "Finished reading \"{postTitle}\"", "{readDuration} · {category}", "post", P("postId", "postTitle")),
        ["blog-service|post.shared"] = new("social", "shared",
            "Shared \"{postTitle}\"", null, "post", P("postId", "postTitle")),

        // ---- record-service: community record ----
        ["record-service|record.profile.updated"] = new("writing", "profile_updated",
            "Updated community record", null, "user", P("memberId", "username")),
        ["record-service|record.entry.created"] = new("writing", "entry_created",
            "Added \"{title}\" in {section}", null, "entry", P("entryId", "title")),
        ["record-service|record.entry.updated"] = new("writing", "entry_updated",
            "Updated \"{title}\" in {section}", null, "entry", P("entryId", "title")),
        ["record-service|record.entry.deleted"] = new("writing", "entry_deleted",
            "Removed \"{title}\" from {section}", null, "entry", P("entryId", "title")),
        ["record-service|record.section.replaced"] = new("writing", "section_replaced",
            "Rewrote {section} section", "{count} entries", "section", null),
        ["record-service|record.media.uploaded"] = new("writing", "media_uploaded",
            "Uploaded \"{fileName}\"", null, "media", P("assetId", "fileName")),
        ["record-service|record.media.deleted"] = new("writing", "media_deleted",
            "Deleted \"{fileName}\"", null, "media", P("assetId", "fileName")),

        // ---- ai-studio: AI generation ----
        ["ai-studio|ai.assist.completed"] = new("ai", "ai_draft",
            "AI studio generated {action} draft", null, "draft", P("jobId", "title")),
        ["ai-studio|ai.job.completed"] = new("ai", "ai_job",
            "AI job finished: {jobType}", null, null, null),
        ["ai-studio|ai.job.failed"] = new("ai", "ai_job_failed",
            "AI job failed: {jobType}", "{error}", null, null),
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
            var label = GetString(p, labelField) ?? GetString(p, "title") ?? GetString(p, "name");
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
