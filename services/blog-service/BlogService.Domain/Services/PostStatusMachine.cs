// File: BlogService.Domain/Services/PostStatusMachine.cs
// layer:    Domain / Services
// purpose:  Legal post status transitions (app-enforced state machine)
// spec:     BLOG_SCHEMA_MERGED.md section 4.3 —
//           draft → scheduled → published → archived;
//           published → draft allowed (unpublish); deleted is orthogonal.

namespace BlogService.Domain.Services;

/// <summary>
/// Pure state machine for post status transitions. Throws
/// <see cref="InvalidPostTransitionException"/> on illegal moves so callers
/// get a domain error, not a silent no-op.
/// </summary>
public static class PostStatusMachine
{
    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> Allowed =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [BlogService.Domain.Entities.PostStatus.Draft] =
                new HashSet<string>(StringComparer.Ordinal)
                { BlogService.Domain.Entities.PostStatus.Scheduled,
                  BlogService.Domain.Entities.PostStatus.Published,
                  BlogService.Domain.Entities.PostStatus.Archived },
            [BlogService.Domain.Entities.PostStatus.Scheduled] =
                new HashSet<string>(StringComparer.Ordinal)
                { BlogService.Domain.Entities.PostStatus.Published,
                  BlogService.Domain.Entities.PostStatus.Draft,
                  BlogService.Domain.Entities.PostStatus.Archived },
            [BlogService.Domain.Entities.PostStatus.Published] =
                new HashSet<string>(StringComparer.Ordinal)
                { BlogService.Domain.Entities.PostStatus.Archived,
                  BlogService.Domain.Entities.PostStatus.Draft },   // unpublish
            [BlogService.Domain.Entities.PostStatus.Archived] =
                new HashSet<string>(StringComparer.Ordinal)
                { BlogService.Domain.Entities.PostStatus.Draft,
                  BlogService.Domain.Entities.PostStatus.Published }, // republish
        };

    /// <summary>True when from → to is a legal transition (same-status is a no-op, allowed).</summary>
    public static bool CanTransition(string from, string to)
    {
        if (string.Equals(from, to, StringComparison.Ordinal)) return true;
        return Allowed.TryGetValue(from, out var targets) && targets.Contains(to);
    }

    /// <summary>Validates and returns the target status, or throws.</summary>
    public static string EnsureTransition(string from, string to)
    {
        if (!CanTransition(from, to))
        {
            throw new InvalidPostTransitionException(from, to);
        }
        return to;
    }
}

/// <summary>Raised when a post status transition is not in the legal set.</summary>
public sealed class InvalidPostTransitionException : Exception
{
    public string From { get; }
    public string To { get; }

    public InvalidPostTransitionException(string from, string to)
        : base($"Illegal post status transition: {from} -> {to}")
    {
        From = from;
        To = to;
    }
}
