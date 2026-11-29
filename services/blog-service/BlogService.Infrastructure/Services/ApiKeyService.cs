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
        "media:read", "media:upload",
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
        return Convert.ToBase64String(bytes)
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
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
