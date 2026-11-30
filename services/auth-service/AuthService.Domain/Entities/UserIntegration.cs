// File: AuthService.Domain/Entities/UserIntegration.cs
// Purpose: Connected third-party app integrations (GitHub, X, LinkedIn, Google)
// Layer: Domain

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AuthService.Domain.Entities;

/// <summary>
/// A third-party account connected to a user's profile (Settings > Integrations).
/// OAuth access tokens are stored AES-256-GCM encrypted — never plaintext.
/// </summary>
[Table("UserIntegrations")]
public class UserIntegration
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Owning social user.</summary>
    public Guid UserId { get; set; }

    /// <summary>Provider key: "github" | "google" | "x" | "linkedin".</summary>
    [MaxLength(50)]
    public string Provider { get; set; } = string.Empty;

    /// <summary>Provider-side account id.</summary>
    [MaxLength(200)]
    public string ProviderUserId { get; set; } = string.Empty;

    /// <summary>Display handle/name on the provider (e.g. GitHub login).</summary>
    [MaxLength(200)]
    public string? Username { get; set; }

    /// <summary>Avatar URL from the provider.</summary>
    [MaxLength(500)]
    public string? AvatarUrl { get; set; }

    /// <summary>Encrypted OAuth access token (AES-256-GCM, base64).</summary>
    [MaxLength(2000)]
    public string? AccessTokenEncrypted { get; set; }

    /// <summary>Encrypted OAuth refresh token (AES-256-GCM, base64). Google only — GitHub tokens don't expire.</summary>
    [MaxLength(2000)]
    public string? RefreshTokenEncrypted { get; set; }

    /// <summary>When the access token expires (null = non-expiring, e.g. GitHub).</summary>
    public DateTime? TokenExpiresAt { get; set; }

    /// <summary>Granted OAuth scopes.</summary>
    [MaxLength(500)]
    public string? Scopes { get; set; }

    /// <summary>"active" | "revoked" | "error".</summary>
    [MaxLength(20)]
    public string Status { get; set; } = "active";

    public DateTime ConnectedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastUsedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public void Revoke()
    {
        Status = "revoked";
        AccessTokenEncrypted = null;
        RefreshTokenEncrypted = null;
        TokenExpiresAt = null;
        UpdatedAt = DateTime.UtcNow;
    }
}
