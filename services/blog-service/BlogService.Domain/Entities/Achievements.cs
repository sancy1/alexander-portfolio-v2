// File: BlogService.Domain/Entities/Achievements.cs
// layer:    Domain / Entities
// purpose:  Achievement definitions + per-user unlocks (S26).

namespace BlogService.Domain.Entities;

/// <summary>Platform achievement definition. metric: posts|followers|reads|comments|likes|shares.</summary>
public sealed class Achievement
{
    public string Key { get; set; } = string.Empty;    // first_post, posts_10, followers_10, ...
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Metric { get; set; } = string.Empty;
    public long Threshold { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>One row per (user, achievement) — earned once, never revoked.</summary>
public sealed class UserAchievement
{
    public Guid UserId { get; set; }
    public string AchievementKey { get; set; } = string.Empty;
    public DateTime EarnedAt { get; set; }
}
