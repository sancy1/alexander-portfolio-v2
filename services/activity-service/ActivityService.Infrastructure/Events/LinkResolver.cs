// File: ActivityService.Infrastructure/Events/LinkResolver.cs
// Purpose: Maps (targetType, targetId, payload) to a frontend deep link.
//          Server-side only — the frontend never constructs activity URLs.
//          Prefers human slugs from the event payload; falls back to ids.

using System.Text.Json;

namespace ActivityService.Infrastructure.Events;

/// <summary>Resolves activity targets to frontend deep links.</summary>
public static class LinkResolver
{
    /// <summary>
    /// Returns a relative deep link for the target, or null when unresolvable.
    /// <paramref name="payload"/> is the projected event payload — used to prefer
    /// slugs (post slug, record section) over raw ids.
    /// </summary>
    public static string? Resolve(
        string? targetType, string? targetId, string? targetLabel,
        string sourceService, JsonElement? payload = null)
    {
        if (string.IsNullOrWhiteSpace(targetType))
            return null;

        return targetType.ToLowerInvariant() switch
        {
            // Blog posts: prefer slug, fall back to id.
            "post" => $"/blog/{Uri.EscapeDataString(Slug(payload) ?? targetId ?? "")}",
            // Comments live on their post — link to the post, not the comment id.
            "comment" => $"/blog/{Uri.EscapeDataString(Slug(payload) ?? targetId ?? "")}",
            // Community record: entries resolve to the record root with section hint.
            "entry" => Section(payload) is { } s ? $"/record?section={Uri.EscapeDataString(s)}" : "/record",
            "section" => Section(payload) is { } s2 ? $"/record?section={Uri.EscapeDataString(s2)}" : "/record",
            "user" => $"/u/{Uri.EscapeDataString(targetId ?? "")}",
            "draft" => "/studio",
            "media" => "/record/media",
            _ => null,
        };
    }

    private static string? Slug(JsonElement? payload)
        => payload is { } p ? GetStr(p, "slug") ?? GetStr(p, "postSlug") : null;

    private static string? Section(JsonElement? payload)
        => payload is { } p ? GetStr(p, "section") : null;

    private static string? GetStr(JsonElement el, string name)
        => el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;
}
