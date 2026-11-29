// File: AuthService.Infrastructure/Security/RsaJwtKeyProvider.cs
// Purpose: RSA signing key + JWKS material for asymmetric JWT (S42 / M-07).
//          Enabled when JWT_RSA_PRIVATE_KEY (PEM) is set; HS256 remains the
//          fallback during the migration window.

using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace AuthService.Infrastructure.Security;

public sealed class RsaJwtKeyProvider : IDisposable
{
    public const string KeyId = "auth-rsa-1";

    private readonly RSA? _rsa;

    public RsaJwtKeyProvider()
    {
        var pem = Environment.GetEnvironmentVariable("JWT_RSA_PRIVATE_KEY");
        if (string.IsNullOrWhiteSpace(pem)) return;

        // Accept raw PEM or base64-encoded PEM (single-line env friendly).
        pem = pem.Replace("\\n", "\n");
        if (!pem.Contains("BEGIN"))
        {
            try { pem = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(pem)); }
            catch (FormatException) { /* leave as-is; ImportFromPem will fail below */ }
        }

        _rsa = RSA.Create();
        _rsa.ImportFromPem(pem);
    }

    public bool IsEnabled => _rsa is not null;

    /// <summary>RS256 signing credentials (private key) for token issuance.</summary>
    public SigningCredentials? SigningCredentials => _rsa is null
        ? null
        : new SigningCredentials(
            new RsaSecurityKey(_rsa) { KeyId = KeyId },
            SecurityAlgorithms.RsaSha256);

    /// <summary>Public-only RsaSecurityKey for token validation on this service.</summary>
    public RsaSecurityKey? PublicKey
    {
        get
        {
            if (_rsa is null) return null;
            var p = _rsa.ExportParameters(false);
            var pub = RSA.Create();
            pub.ImportParameters(p);
            return new RsaSecurityKey(pub) { KeyId = KeyId };
        }
    }

    /// <summary>Public key parameters for the JWKS endpoint.</summary>
    public (string N, string E)? PublicParameters
    {
        get
        {
            if (_rsa is null) return null;
            var p = _rsa.ExportParameters(false);
            return (Base64UrlEncoder.Encode(p.Modulus), Base64UrlEncoder.Encode(p.Exponent));
        }
    }

    public void Dispose() => _rsa?.Dispose();
}
