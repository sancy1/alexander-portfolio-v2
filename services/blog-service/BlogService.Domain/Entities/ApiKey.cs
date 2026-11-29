// File: BlogService.Domain/Entities/ApiKey.cs
// layer:    Domain / Entities
// purpose:  Developer API keys, scopes, usage, audit, IP rules, idempotency (S28/S29).

namespace BlogService.Domain.Entities;

/// <summary>Developer API key. Full secret is shown once at creation; only the
/// HMAC-SHA256 keyed hash (pepper) is stored. Personal keys never gain admin privileges.</summary>
public sealed class ApiKey
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }                 // owner (BlogMember id)
    public string Name { get; set; } = string.Empty; // user label, e.g. "my-script"
    public string Environment { get; set; } = "live"; // live | test
    public string PublicKeyId { get; set; } = string.Empty; // bp_{env}_{publicKeyId}_{secret} middle segment
    public string KeyPrefix { get; set; } = string.Empty;   // first chars for display, e.g. "bp_live_ab12"
    public string KeyHash { get; set; } = string.Empty;     // HMAC-SHA256(secret, pepper), hex
    public string Status { get; set; } = "active";          // active | suspended | revoked
    public string RateLimitTier { get; set; } = "free";     // free | standard | trusted (S30)
    public DateTime? ExpiresAt { get; set; }                // max 365 days from creation
    public DateTime? LastUsedAt { get; set; }
    public DateTime? SuspendedAt { get; set; }
    public string? SuspensionReason { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevocationReason { get; set; }
    public Guid? RotatedFromId { get; set; }                // set on the NEW key when rotating
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public ICollection<ApiKeyScope> Scopes { get; set; } = new List<ApiKeyScope>();
    public ICollection<ApiKeyIpRule> IpRules { get; set; } = new List<ApiKeyIpRule>();
}

/// <summary>Scope grant on an API key (join row). Scope format: "posts:read" etc.</summary>
public sealed class ApiKeyScope
{
    public Guid ApiKeyId { get; set; }
    public string Scope { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public ApiKey? ApiKey { get; set; }
}

/// <summary>Daily request counter per key (S30 rate limiting feed).</summary>
public sealed class ApiKeyUsageDaily
{
    public Guid ApiKeyId { get; set; }
    public DateOnly Date { get; set; }
    public long RequestCount { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Audit trail for key lifecycle + usage events.</summary>
public sealed class ApiKeyAuditLog
{
    public Guid Id { get; set; }
    public Guid ApiKeyId { get; set; }
    public Guid? ActorUserId { get; set; }       // who performed the action (null for system)
    public string Action { get; set; } = string.Empty; // create|rotate|revoke|suspend|use|auth_failure
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? Metadata { get; set; }        // JSON
    public DateTime CreatedAt { get; set; }
}

/// <summary>Optional CIDR allowlist entry for an API key.</summary>
public sealed class ApiKeyIpRule
{
    public Guid Id { get; set; }
    public Guid ApiKeyId { get; set; }
    public string Cidr { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public ApiKey? ApiKey { get; set; }
}

/// <summary>Stored idempotent response for external writes (24h TTL, S29).</summary>
public sealed class IdempotencyRecord
{
    public Guid Id { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public string Route { get; set; } = string.Empty;
    public int ResponseStatus { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}
