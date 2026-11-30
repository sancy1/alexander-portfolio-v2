// File: ActivityService.Infrastructure/Events/LinkResolver.cs
// Purpose: Maps (targetType, targetId, sourceService) to a frontend deep link.
//          Server-side only — the frontend never constructs activity URLs.

namespace ActivityService.Infrastructure.Events;

/// <summary>Resolves activity targets to frontend deep links.</summary>
public static class LinkResolver
{
    /// <summary>
    /// Returns a relative deep link for the target, or null when unresolvable.
    /// targetId may carry a composite "service:id" or "slug" form depending on source.
    /// </summary>
    public static string? Resolve(string? targetType, string? targetId, string? targetLabel, string sourceService)
    {
        if (string.IsNullOrWhiteSpace(targetType) || string.IsNullOrWhiteSpace(targetId))
            return null;

        return targetType.ToLowerInvariant() switch
        {
            // Blog posts: targetId is the post slug or id; prefer slug when label present.
            "post" => $"/blog/{Uri.EscapeDataString(targetId)}",
            "comment" => $"/blog/{Uri.EscapeDataString(targetId)}",
            // Community record entries: /record/{username}/{section}/{slug} — username unknown here,
            // so link to the record root; frontend can refine.
            "entry" => "/record",
            "section" => "/record",
            "user" => $"/u/{Uri.EscapeDataString(targetId)}",
            "draft" => "/studio",
            "media" => "/record/media",
            _ => null,
        };
    }
}
