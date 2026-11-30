// File: BlogService.Domain/Entities/UserSettings.cs
// layer:    Domain / Entities
// purpose:  Blog-specific user settings (S26).

namespace BlogService.Domain.Entities;

/// <summary>Per-user blog preferences. One row per user.</summary>
public sealed class UserSettings
{
    public Guid UserId { get; set; }
    public string DefaultSort { get; set; } = "newest";   // newest|popular|trending|oldest
    public bool ShowReadingTime { get; set; } = true;
    public bool NewsletterOptIn { get; set; }
    /// <summary>When true the user's analytics are excluded from public aggregates (S26).</summary>
    public bool HideAnalytics { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
