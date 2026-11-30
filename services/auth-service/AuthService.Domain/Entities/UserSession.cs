// File: AuthService.Domain/Entities/UserSession.cs
// Purpose: Tracks active user sessions for the Settings > Security sessions list
// Layer: Domain

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AuthService.Domain.Entities;

/// <summary>
/// Represents an active authenticated session for a social user.
/// JWTs are stateless, so this table records session metadata (device, IP,
/// last seen) for the Settings > Security "Active sessions" UI and enables
/// per-session revocation via the token blacklist.
/// </summary>
[Table("UserSessions")]
public class UserSession
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Owning social user.</summary>
    public Guid UserId { get; set; }

    /// <summary>JWT ID (jti) claim of the session token, when available.</summary>
    [MaxLength(100)]
    public string? Jti { get; set; }

    /// <summary>Human-readable device label (e.g. "MacBook Pro · Lagos").</summary>
    [MaxLength(200)]
    public string? DeviceLabel { get; set; }

    /// <summary>User-Agent string captured at login.</summary>
    [MaxLength(500)]
    public string? UserAgent { get; set; }

    /// <summary>Client IP address at login / last refresh.</summary>
    [MaxLength(50)]
    public string? IpAddress { get; set; }

    /// <summary>When the session was created (login time).</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Last time this session was seen (refreshed on activity).</summary>
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;

    /// <summary>When the session was revoked (null = active).</summary>
    public DateTime? RevokedAt { get; set; }

    /// <summary>True while the session is active (not revoked, not expired).</summary>
    public bool IsActive => RevokedAt == null;

    public void Revoke()
    {
        RevokedAt = DateTime.UtcNow;
    }

    public void Touch()
    {
        LastSeenAt = DateTime.UtcNow;
    }
}
