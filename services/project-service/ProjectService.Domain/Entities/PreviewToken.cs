// File: ProjectService.Domain/Entities/PreviewToken.cs
// layer:    Domain / Entities
// purpose:  Short-lived draft preview token — allows stakeholders to view an
//           unpublished (draft) project via a shareable URL without admin auth.

namespace ProjectService.Domain.Entities;

/// <summary>A single-use, time-limited preview token for a draft project.</summary>
public sealed class PreviewToken
{
    public Guid Id { get; set; }

    /// <summary>Project being previewed.</summary>
    public Guid ProjectId { get; set; }

    /// <summary>URL-safe random token (base64url, 32 bytes).</summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>Admin user id who created the token.</summary>
    public Guid CreatedBy { get; set; }

    /// <summary>When the token expires (default 24h).</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>When the token was used (null = unused).</summary>
    public DateTime? UsedAt { get; set; }

    /// <summary>How many times the token has been used.</summary>
    public int UseCount { get; set; }

    /// <summary>Maximum uses before the token is invalidated (default 50).</summary>
    public int MaxUses { get; set; } = 50;

    public DateTime CreatedAt { get; set; }
}
