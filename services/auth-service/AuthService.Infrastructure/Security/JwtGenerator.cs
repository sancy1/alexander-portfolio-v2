// File: AuthService.Infrastructure/Security/JwtGenerator.cs
// Purpose: JWT token generation for authentication
// Layer: Infrastructure

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using AuthService.Domain.Entities;
using AuthService.Domain.Interfaces;
using AuthService.Application.Common;

namespace AuthService.Infrastructure.Security;

public class JwtGenerator : IJwtGenerator
{
    private readonly JwtSettings _jwtSettings;
    private readonly RsaJwtKeyProvider? _rsaKeys;

    public JwtGenerator(IOptions<JwtSettings> jwtSettings, RsaJwtKeyProvider? rsaKeys = null)
    {
        _jwtSettings = jwtSettings.Value;
        _rsaKeys = rsaKeys;
    }

    /// <summary>RS256 when the RSA key is configured, else HS256 fallback (S42).</summary>
    private SigningCredentials GetCredentials()
    {
        if (_rsaKeys?.SigningCredentials is { } rsa) return rsa;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
        return new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public string GenerateAdminToken(Admin admin)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString()),
            new Claim(ClaimTypes.Name, admin.Username),
            new Claim(ClaimTypes.Email, admin.Email),
            new Claim(ClaimTypes.Role, admin.Role.ToString()),
            new Claim("type", "admin")
        };

        return GenerateToken(claims);
    }

    public string GenerateUserToken(SocialUser user)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Name, user.DisplayName),
            new Claim(ClaimTypes.Role, "User"),
            new Claim("type", "user"),
            new Claim("provider", user.Provider.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        return GenerateToken(claims);
    }

    private string GenerateToken(IEnumerable<Claim> claims)
    {
        var credentials = GetCredentials();

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRegistrationToken(Guid userId)
    {
        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim("purpose", "registration")
        };

        var credentials = GetCredentials();

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(15),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public Guid? ValidateRegistrationToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            var handler = new JwtSecurityTokenHandler();

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKeys = BuildValidationKeys(),
                ValidateIssuer = true,
                ValidIssuer = _jwtSettings.Issuer,
                ValidateAudience = true,
                ValidAudience = _jwtSettings.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };

            var principal = handler.ValidateToken(token, validationParameters, out var validatedToken);

            var purpose = principal.FindFirst("purpose")?.Value;
            if (purpose != "registration")
            {
                return null;
            }

            var sub = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (string.IsNullOrEmpty(sub) || !Guid.TryParse(sub, out var userId))
            {
                return null;
            }

            return userId;
        }
        catch
        {
            return null;
        }
    }

    public string GenerateTwoFactorPendingToken(Guid userId)
    {
        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim("purpose", "2fa_pending")
        };

        var credentials = GetCredentials();

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public Guid? ValidateTwoFactorPendingToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            var handler = new JwtSecurityTokenHandler();

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKeys = BuildValidationKeys(),
                ValidateIssuer = true,
                ValidIssuer = _jwtSettings.Issuer,
                ValidateAudience = true,
                ValidAudience = _jwtSettings.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };

            var principal = handler.ValidateToken(token, validationParameters, out var validatedToken);

            var purpose = principal.FindFirst("purpose")?.Value;
            if (purpose != "2fa_pending")
            {
                return null;
            }

            var sub = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (string.IsNullOrEmpty(sub) || !Guid.TryParse(sub, out var userId))
            {
                return null;
            }

            return userId;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>RS256 public key + HS256 symmetric key; HS256 omitted when JWT_ALLOW_HS256=false.</summary>
    private SecurityKey[] BuildValidationKeys()
    {
        var allowHs256 = !string.Equals(
            Environment.GetEnvironmentVariable("JWT_ALLOW_HS256"),
            "false", StringComparison.OrdinalIgnoreCase);

        var keys = new List<SecurityKey>();
        if (_rsaKeys?.PublicKey is { } rsaPub) keys.Add(rsaPub);
        if (allowHs256) keys.Add(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret)));
        return keys.ToArray();
    }
}