// File: AuthService.Domain/Entities/UserSecuritySettings.cs
// Purpose: Per-user security settings — TOTP 2FA secret (encrypted) and status
// Layer: Domain

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AuthService.Domain.Entities;

/// <summary>
/// Per-user security settings. Currently holds TOTP 2FA state.
/// The TOTP secret is stored AES-256-GCM encrypted (base64) — never plaintext.
/// </summary>
[Table("UserSecuritySettings")]
public class UserSecuritySettings
{
    /// <summary>Primary key = owning social user id (1:1).</summary>
    [Key]
    public Guid UserId { get; set; }

    /// <summary>AES-256-GCM encrypted TOTP secret (base64: nonce|tag|ciphertext).</summary>
    [MaxLength(500)]
    public string? TotpSecretEncrypted { get; set; }

    /// <summary>True once the user has verified a TOTP code during enrollment.</summary>
    public bool TotpEnabled { get; set; }

    /// <summary>When 2FA was enabled.</summary>
    public DateTime? TotpEnabledAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public void SetPendingSecret(string encryptedSecret)
    {
        TotpSecretEncrypted = encryptedSecret;
        TotpEnabled = false;
        UpdatedAt = DateTime.UtcNow;
    }

    public void EnableTotp()
    {
        TotpEnabled = true;
        TotpEnabledAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    public void DisableTotp()
    {
        TotpEnabled = false;
        TotpSecretEncrypted = null;
        TotpEnabledAt = null;
        UpdatedAt = DateTime.UtcNow;
    }
}
