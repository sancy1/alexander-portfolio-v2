// File: AuthService.Domain/Entities/UserUiPrefs.cs
// Purpose: Cross-cutting UI preferences (theme, locale, density, etc.) owned by auth-service
// Layer: Domain

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AuthService.Domain.Entities;

/// <summary>
/// Per-user UI preferences that are not owned by any domain service
/// (theme, accent color, density, font size, locale, timezone, date format).
/// Stored as a single JSONB blob so new keys can be added without migrations.
/// </summary>
[Table("UserUiPrefs")]
public class UserUiPrefs
{
    /// <summary>Primary key = owning social user id (1:1).</summary>
    [Key]
    public Guid UserId { get; set; }

    /// <summary>JSONB blob of UI preferences. Keys are camelCase.</summary>
    [Column(TypeName = "jsonb")]
    public string Prefs { get; set; } = "{}";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public void Update(string prefsJson)
    {
        Prefs = prefsJson;
        UpdatedAt = DateTime.UtcNow;
    }
}
