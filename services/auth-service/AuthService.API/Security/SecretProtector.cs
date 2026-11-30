// File: AuthService.API/Security/SecretProtector.cs
// Purpose: AES-256-GCM encryption for secrets at rest (TOTP seeds, future integration tokens)
// Layer: API

using System.Security.Cryptography;
using System.Text;

namespace AuthService.API.Security;

/// <summary>
/// Encrypts/decrypts short secrets with AES-256-GCM.
/// Key comes from the TOTP_ENCRYPTION_KEY env var (base64-encoded 32 bytes).
/// In development, falls back to a derived key from JWT_SECRET so local
/// dev works without extra config — production MUST set TOTP_ENCRYPTION_KEY.
/// </summary>
public static class SecretProtector
{
    private static byte[]? _key;

    private static byte[] GetKey()
    {
        if (_key != null) return _key;

        var b64 = Environment.GetEnvironmentVariable("TOTP_ENCRYPTION_KEY");
        if (!string.IsNullOrEmpty(b64))
        {
            var key = Convert.FromBase64String(b64);
            if (key.Length != 32)
                throw new InvalidOperationException("TOTP_ENCRYPTION_KEY must be a base64-encoded 32-byte key");
            _key = key;
            return _key;
        }

        // Dev fallback: derive from JWT_SECRET (never use in production)
        var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET")
                        ?? Environment.GetEnvironmentVariable("JWT_SECRET_KEY")
                        ?? "dev-only-insecure-secret";
        _key = SHA256.HashData(Encoding.UTF8.GetBytes("totp:" + jwtSecret));
        return _key;
    }

    /// <summary>Encrypts plaintext → base64(nonce | tag | ciphertext).</summary>
    public static string Encrypt(string plaintext)
    {
        var key = GetKey();
        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize); // 12 bytes
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var ciphertext = new byte[plaintextBytes.Length];
        var tag = new byte[AesGcm.TagByteSizes.MaxSize]; // 16 bytes

        using var aes = new AesGcm(key, AesGcm.TagByteSizes.MaxSize);
        aes.Encrypt(nonce, plaintextBytes, ciphertext, tag);

        var combined = new byte[nonce.Length + tag.Length + ciphertext.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, combined, nonce.Length, tag.Length);
        Buffer.BlockCopy(ciphertext, 0, combined, nonce.Length + tag.Length, ciphertext.Length);
        return Convert.ToBase64String(combined);
    }

    /// <summary>Decrypts base64(nonce | tag | ciphertext) → plaintext. Throws on tamper.</summary>
    public static string Decrypt(string protectedText)
    {
        var key = GetKey();
        var combined = Convert.FromBase64String(protectedText);
        var nonceSize = AesGcm.NonceByteSizes.MaxSize;
        var tagSize = AesGcm.TagByteSizes.MaxSize;
        if (combined.Length < nonceSize + tagSize + 1)
            throw new CryptographicException("Invalid protected payload");

        var nonce = combined[..nonceSize];
        var tag = combined[nonceSize..(nonceSize + tagSize)];
        var ciphertext = combined[(nonceSize + tagSize)..];
        var plaintext = new byte[ciphertext.Length];

        using var aes = new AesGcm(key, tagSize);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);
        return Encoding.UTF8.GetString(plaintext);
    }
}
