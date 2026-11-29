// File: BlogService.Infrastructure/Services/ApiKeyService.cs
// layer:    Infrastructure / Services
// purpose:  Developer API key lifecycle + verification (S28).
//           Format: bp_{env}_{publicKeyId}_{secret}; store HMAC-SHA256(secret, pepper).

using System.Security.Cryptography;
using System.Text;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BlogService.Infrastructure.Services;

public sealed class ApiKeyService
{
    /// <summary>Allowed scopes per spec §6.2. Anything else is rejected at creation.</summary>
    public static readonly IReadOnlySet<string> AllowedScopes = new HashSet<string>(StringComparer.Ordinal)
    {
        "posts:read", "posts:create", "posts:update", "posts:delete",
        "posts:publish", "posts:schedule",
        "comments:read", "comments:create", "comments:moderate",
        "media:read", "media:upload", "media:delete",
        "analytics:read", "profile:read",
    };

    public const int MaxKeysPerUser = 10;
    public const int MaxExpiryDays = 365;
    private const int PublicKeyIdLength = 16;   // base62 chars
    private const int SecretBytes = 32;         // 256-bit CSPRNG secret
    private const string Base62 = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    private readonly AppDbContext _db;
    private readonly byte[] _pepper;

    public ApiKeyService(AppDbContext db, IConfiguration configuration)
    {
        _db = db;
        var pepperHex = Environment.GetEnvironmentVariable("API_KEY_PEPPER")
            ?? configuration["ApiKey:Pepper"]
            ?? throw new InvalidOperationException("API_KEY_PEPPER is not set. Check .env");
        _pepper = Convert.FromHexString(pepperHex);
        if (_pepper.Length < 32)
        {
            throw new InvalidOperationException("API_KEY_PEPPER must be at least 32 bytes (64 hex chars).");
        }
    }

    private static string RandomBase62(int length)
    {
        var chars = new char[length];
        var buffer = new byte[length];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(buffer);
        for (var i = 0; i < length; i++) chars[i] = Base62[buffer[i] % Base62.Length];
        return new string(chars);
    }

    private static string RandomSecret()
    {
        var bytes = new byte[SecretBytes];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        // Hex encoding — no underscores, keeps bp_{env}_{id}_{secret} parseable.
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>HMAC-SHA256(secret, pepper) — keyed hash, NOT Argon2id (spec M-13).</summary>
    public string HashSecret(string secret)
    {
        using var hmac = new HMACSHA256(_pepper);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>Parse "bp_{env}_{publicKeyId}_{secret}". Returns null on malformed input.</summary>
    public static (string Env, string PublicKeyId, string Secret)? ParseKey(string rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey) || rawKey.Length > 256) return null;
        var parts = rawKey.Split('_');
        // bp_{env}_{publicKeyId}_{secret} — secret is base64url (no underscores)
        if (parts.Length != 4 || parts[0] != "bp") return null;
        var env = parts[1];
        if (env is not ("live" or "test")) return null;
        var publicKeyId = parts[2];
        var secret = parts[3];
        if (publicKeyId.Length is < 8 or > 32 || secret.Length < 32) return null;
        return (env, publicKeyId, secret);
    }

    /// <summary>Create a key. Returns the full key ONCE — it is never retrievable again.</summary>
    public async Task<(ApiKey Key, string FullKey)?> CreateAsync(
        Guid userId, string name, string environment, IReadOnlyList<string> scopes,
        int? expiresInDays, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) return null;
        if (environment is not ("live" or "test")) return null;

        var validScopes = scopes.Where(s => AllowedScopes.Contains(s)).Distinct().ToList();
        if (validScopes.Count == 0) validScopes.Add("posts:read"); // default per spec

        var activeCount = await _db.ApiKeys.CountAsync(
            k => k.UserId == userId && k.Status != "revoked", ct);
        if (activeCount >= MaxKeysPerUser) return null;

        var days = expiresInDays ?? MaxExpiryDays;
        if (days < 1 || days > MaxExpiryDays) return null;

        var publicKeyId = RandomBase62(PublicKeyIdLength);
        var secret = RandomSecret();
        var fullKey = $"bp_{environment}_{publicKeyId}_{secret}";
        var now = DateTime.UtcNow;

        var key = new ApiKey
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = name.Trim(),
            Environment = environment,
            PublicKeyId = publicKeyId,
            KeyPrefix = $"bp_{environment}_{publicKeyId[..4]}",
            KeyHash = HashSecret(secret),
            Status = "active",
            RateLimitTier = "free",
            ExpiresAt = now.AddDays(days),
            CreatedAt = now,
            UpdatedAt = now,
        };
        foreach (var scope in validScopes)
        {
            key.Scopes.Add(new ApiKeyScope { ApiKeyId = key.Id, Scope = scope, CreatedAt = now });
        }

        _db.ApiKeys.Add(key);
        _db.ApiKeyAuditLogs.Add(new ApiKeyAuditLog
        {
            Id = Guid.NewGuid(), ApiKeyId = key.Id, ActorUserId = userId,
            Action = "create", CreatedAt = now,
        });
        await _db.SaveChangesAsync(ct);
        return (key, fullKey);
    }

    /// <summary>Authenticate a raw key. Returns the key with scopes, or null.
    /// Performs constant-time hash comparison. Updates LastUsedAt on success.</summary>
    public async Task<ApiKey?> AuthenticateAsync(string rawKey, CancellationToken ct = default)
    {
        var parsed = ParseKey(rawKey);
        if (parsed is null) return null;
        var (_, publicKeyId, secret) = parsed.Value;

        var key = await _db.ApiKeys
            .Include(k => k.Scopes)
            .Include(k => k.IpRules)
            .FirstOrDefaultAsync(k => k.PublicKeyId == publicKeyId, ct);
        if (key is null) return null;

        // Constant-time compare of HMAC hashes.
        var candidate = HashSecret(secret);
        var storedBytes = Convert.FromHexString(key.KeyHash);
        var candidateBytes = Convert.FromHexString(candidate);
        if (storedBytes.Length != candidateBytes.Length
            || !CryptographicOperations.FixedTimeEquals(storedBytes, candidateBytes))
        {
            return null;
        }

        if (key.Status != "active") return null;
        if (key.ExpiresAt is not null && key.ExpiresAt <= DateTime.UtcNow) return null;

        key.LastUsedAt = DateTime.UtcNow;
        key.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return key;
    }

    /// <summary>Check caller IP against the key's CIDR allowlist (empty = allow all).</summary>
    public static bool IpAllowed(ApiKey key, System.Net.IPAddress? ip)
    {
        if (key.IpRules.Count == 0 || ip is null) return true;
        foreach (var rule in key.IpRules)
        {
            if (CidrMatches(rule.Cidr, ip)) return true;
        }
        return false;
    }

    private static bool CidrMatches(string cidr, System.Net.IPAddress ip)
    {
        try
        {
            var parts = cidr.Split('/');
            if (!System.Net.IPAddress.TryParse(parts[0], out var network)) return false;
            var prefix = parts.Length > 1 ? int.Parse(parts[1]) : (network.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 32 : 128);
            var ipBytes = ip.GetAddressBytes();
            var netBytes = network.GetAddressBytes();
            if (ipBytes.Length != netBytes.Length) return false;
            var fullBytes = prefix / 8;
            var remainingBits = prefix % 8;
            for (var i = 0; i < fullBytes; i++)
                if (ipBytes[i] != netBytes[i]) return false;
            if (remainingBits > 0 && fullBytes < ipBytes.Length)
            {
                var mask = (byte)(0xFF << (8 - remainingBits));
                if ((ipBytes[fullBytes] & mask) != (netBytes[fullBytes] & mask)) return false;
            }
            return true;
        }
        catch { return false; }
    }

    /// <summary>Rotate a key: creates a NEW key with the same scopes/name/env.
    /// overlapHours &gt; 0 keeps the old key active until it expires naturally is NOT supported —
    /// instead the old key is revoked after overlapHours via ExpiresAt shortening.
    /// Returns (newKey, fullKey) — fullKey shown once.</summary>
    public async Task<(ApiKey Key, string FullKey)?> RotateAsync(
        Guid keyId, Guid actorId, bool isAdmin, int overlapHours, CancellationToken ct = default)
    {
        var old = await _db.ApiKeys.Include(k => k.Scopes)
            .FirstOrDefaultAsync(k => k.Id == keyId, ct);
        if (old is null || (old.UserId != actorId && !isAdmin)) return null;
        if (old.Status == "revoked") return null;

        var scopes = old.Scopes.Select(s => s.Scope).ToList();
        var result = await CreateAsync(old.UserId, old.Name, old.Environment, scopes,
            old.ExpiresAt is null ? null : Math.Max(1, (int)Math.Ceiling((old.ExpiresAt.Value - DateTime.UtcNow).TotalDays)), ct);
        if (result is null) return null;

        var (newKey, fullKey) = result.Value;
        newKey.RotatedFromId = old.Id;
        var now = DateTime.UtcNow;

        if (overlapHours <= 0)
        {
            // Immediate revoke of old key.
            old.Status = "revoked";
            old.RevokedAt = now;
            old.RevocationReason = "rotated";
            old.UpdatedAt = now;
        }
        else
        {
            // Overlap window: old key expires at now + overlapHours.
            old.ExpiresAt = now.AddHours(overlapHours);
            old.UpdatedAt = now;
        }

        _db.ApiKeyAuditLogs.Add(new ApiKeyAuditLog
        {
            Id = Guid.NewGuid(), ApiKeyId = newKey.Id, ActorUserId = actorId,
            Action = "rotate", Metadata = $"{{\"oldKeyId\":\"{old.Id}\",\"overlapHours\":{overlapHours}}}",
            CreatedAt = now,
        });
        await _db.SaveChangesAsync(ct);
        return (newKey, fullKey);
    }

    /// <summary>Suspend or resume a key (owner or admin).</summary>
    public async Task<bool> SetSuspendedAsync(Guid keyId, Guid actorId, bool isAdmin, bool suspend, string? reason, CancellationToken ct = default)
    {
        var key = await _db.ApiKeys.FirstOrDefaultAsync(k => k.Id == keyId, ct);
        if (key is null || (key.UserId != actorId && !isAdmin)) return false;
        if (key.Status == "revoked") return false;

        var now = DateTime.UtcNow;
        if (suspend && key.Status != "suspended")
        {
            key.Status = "suspended";
            key.SuspendedAt = now;
            key.SuspensionReason = reason;
        }
        else if (!suspend && key.Status == "suspended")
        {
            key.Status = "active";
            key.SuspendedAt = null;
            key.SuspensionReason = null;
        }
        else return true; // already in requested state

        key.UpdatedAt = now;
        _db.ApiKeyAuditLogs.Add(new ApiKeyAuditLog
        {
            Id = Guid.NewGuid(), ApiKeyId = key.Id, ActorUserId = actorId,
            Action = suspend ? "suspend" : "resume", Metadata = reason, CreatedAt = now,
        });
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Admin: set a key's rate-limit tier (free|standard|trusted).</summary>
    public async Task<bool> SetRateLimitTierAsync(Guid keyId, string tier, CancellationToken ct = default)
    {
        var key = await _db.ApiKeys.FirstOrDefaultAsync(k => k.Id == keyId, ct);
        if (key is null) return false;
        key.RateLimitTier = tier;
        key.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Add a CIDR allowlist rule to a key (owner or admin).</summary>
    public async Task<bool> AddIpRuleAsync(Guid keyId, Guid actorId, bool isAdmin, string cidr, CancellationToken ct = default)
    {
        var key = await _db.ApiKeys.FirstOrDefaultAsync(k => k.Id == keyId, ct);
        if (key is null || (key.UserId != actorId && !isAdmin)) return false;
        if (string.IsNullOrWhiteSpace(cidr) || cidr.Length > 64 || !IsValidCidr(cidr)) return false;

        var exists = await _db.ApiKeyIpRules.AnyAsync(r => r.ApiKeyId == keyId && r.Cidr == cidr, ct);
        if (exists) return true;
        _db.ApiKeyIpRules.Add(new ApiKeyIpRule
        {
            Id = Guid.NewGuid(), ApiKeyId = keyId, Cidr = cidr, CreatedAt = DateTime.UtcNow,
        });
        await _db.SaveChangesAsync(ct);
        return true;
    }

    private static bool IsValidCidr(string cidr)
    {
        var parts = cidr.Split('/');
        if (parts.Length > 2) return false;
        if (!System.Net.IPAddress.TryParse(parts[0], out var ip)) return false;
        if (parts.Length == 2 && (!int.TryParse(parts[1], out var p) || p < 0 || p > (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 32 : 128))) return false;
        return true;
    }

    /// <summary>Remove an IP rule (owner or admin).</summary>
    public async Task<bool> RemoveIpRuleAsync(Guid keyId, Guid ruleId, Guid actorId, bool isAdmin, CancellationToken ct = default)
    {
        var key = await _db.ApiKeys.FirstOrDefaultAsync(k => k.Id == keyId, ct);
        if (key is null || (key.UserId != actorId && !isAdmin)) return false;
        var rule = await _db.ApiKeyIpRules.FirstOrDefaultAsync(r => r.Id == ruleId && r.ApiKeyId == keyId, ct);
        if (rule is null) return false;
        _db.ApiKeyIpRules.Remove(rule);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>List caller's keys (never includes hash or secret).</summary>
    public async Task<IReadOnlyList<ApiKey>> ListAsync(Guid userId, CancellationToken ct = default)
        => await _db.ApiKeys.AsNoTracking()
            .Include(k => k.Scopes)
            .Where(k => k.UserId == userId && k.Status != "revoked")
            .OrderByDescending(k => k.CreatedAt)
            .ToListAsync(ct);

    /// <summary>Revoke own key (or admin). Returns false when not found/forbidden.</summary>
    public async Task<bool> RevokeAsync(Guid keyId, Guid actorId, bool isAdmin, string? reason, CancellationToken ct = default)
    {
        var key = await _db.ApiKeys.FirstOrDefaultAsync(k => k.Id == keyId, ct);
        if (key is null || (key.UserId != actorId && !isAdmin)) return false;
        if (key.Status == "revoked") return true;

        var now = DateTime.UtcNow;
        key.Status = "revoked";
        key.RevokedAt = now;
        key.RevocationReason = reason;
        key.UpdatedAt = now;
        _db.ApiKeyAuditLogs.Add(new ApiKeyAuditLog
        {
            Id = Guid.NewGuid(), ApiKeyId = key.Id, ActorUserId = actorId,
            Action = "revoke", Metadata = reason, CreatedAt = now,
        });
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Check whether the key grants a scope.</summary>
    public static bool HasScope(ApiKey key, string scope)
        => key.Scopes.Any(s => s.Scope == scope);
}
