// File: BlogService.Domain/Entities/Analytics.cs
// layer:    Domain / Entities
// purpose:  Raw analytics events + daily rollups (S42).

namespace BlogService.Domain.Entities;

/// <summary>Raw engagement event (view/reaction/comment/share/bookmark/follow).</summary>
public sealed class AnalyticsEvent
{
    public Guid Id { get; set; }
    public Guid? PostId { get; set; }
    public string EventType { get; set; } = string.Empty;   // view|like|comment|share|bookmark|follow
    public Guid? ActorId { get; set; }
    public string? Referrer { get; set; }                   // traffic source (truncated)
    public DateTime CreatedAt { get; set; }
}

/// <summary>Daily per-post rollup maintained by PostStatsRollupJob.</summary>
public sealed class PostStatsDaily
{
    public Guid Id { get; set; }
    public Guid PostId { get; set; }
    public DateOnly Date { get; set; }
    public long Views { get; set; }
    public long Likes { get; set; }
    public long Comments { get; set; }
    public long Shares { get; set; }
    public long Bookmarks { get; set; }
    public DateTime UpdatedAt { get; set; }
}
