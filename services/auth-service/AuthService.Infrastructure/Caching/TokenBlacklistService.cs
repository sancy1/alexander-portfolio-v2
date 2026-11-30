// File: AuthService.Infrastructure/Caching/TokenBlacklistService.cs
using AuthService.Application.Interfaces.Security;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using System.Text;

namespace AuthService.Infrastructure.Caching;

public class TokenBlacklistService : ITokenBlacklistService
{
    private readonly IRedisCacheService _redisCacheService;
    private readonly ILogger<TokenBlacklistService> _logger;
    private readonly TimeSpan _blacklistDuration = TimeSpan.FromDays(30);

    public TokenBlacklistService(
        IRedisCacheService redisCacheService,
        ILogger<TokenBlacklistService> logger)
    {
        _redisCacheService = redisCacheService;
        _logger = logger;
    }

    public async Task<bool> IsTokenBlacklistedAsync(string token)
    {
        // Exceptions propagate to the caller (JwtBlacklistMiddleware), which
        // decides fail-open vs fail-closed based on endpoint sensitivity.
        var tokenHash = ComputeHash(token);
        var key = $"blacklist:{tokenHash}";
        var result = await _redisCacheService.GetStrictAsync<string>(key);
        return result != null;
    }

    public async Task BlacklistTokenAsync(string token)
    {
        try
        {
            var tokenHash = ComputeHash(token);
            var key = $"blacklist:{tokenHash}";
            await _redisCacheService.SetAsync(key, "revoked", _blacklistDuration);
            _logger.LogInformation("Token blacklisted successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to blacklist token in Redis");
        }
    }

    public async Task BlacklistJtiAsync(string jti, TimeSpan? ttl = null)
    {
        try
        {
            var key = $"blacklist:jti:{jti}";
            await _redisCacheService.SetAsync(key, "revoked", ttl ?? _blacklistDuration);
            _logger.LogInformation("Token jti {Jti} blacklisted", jti);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to blacklist jti {Jti}", jti);
        }
    }

    public async Task<bool> IsJtiBlacklistedAsync(string jti)
    {
        // Exceptions propagate to the caller (JwtBlacklistMiddleware), which
        // decides fail-open vs fail-closed based on endpoint sensitivity.
        var key = $"blacklist:jti:{jti}";
        var result = await _redisCacheService.GetStrictAsync<string>(key);
        return result != null;
    }

    private static string UserRevocationKey(Guid userId) => $"user:tokensrevoked:{userId}";

    public async Task RevokeUserTokensAsync(Guid userId)
    {
        try
        {
            // Store the revocation timestamp; any token issued before this is dead.
            await _redisCacheService.SetAsync(UserRevocationKey(userId), DateTime.UtcNow.Ticks, _blacklistDuration);
            _logger.LogInformation("All tokens revoked for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to revoke tokens for user {UserId}", userId);
        }
    }

    public async Task<bool> IsUserTokenRevokedAsync(Guid userId, DateTime tokenIssuedAtUtc)
    {
        try
        {
            var ticks = await _redisCacheService.GetAsync<long>(UserRevocationKey(userId));
            if (ticks == 0)
            {
                return false;
            }

            var revokedAt = new DateTime(ticks, DateTimeKind.Utc);
            return tokenIssuedAtUtc < revokedAt;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "User token revocation check failed for {UserId}", userId);
            return false;
        }
    }

    private static string ComputeHash(string token)
    {
        using var sha256 = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(token);
        var hash = sha256.ComputeHash(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}