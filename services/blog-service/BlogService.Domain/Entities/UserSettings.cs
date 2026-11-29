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
    public DateTime? UpdatedAt { get; set; }
}
