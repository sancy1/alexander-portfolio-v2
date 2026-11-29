// File: AuthService.API/Controllers/JwksController.cs
// Purpose: GET /.well-known/jwks.json — publishes the RSA public key so
//          resource servers can verify RS256 tokens (S42 / M-07).

using AuthService.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.API.Controllers;

[ApiController]
public sealed class JwksController : ControllerBase
{
    private readonly RsaJwtKeyProvider _keys;

    public JwksController(RsaJwtKeyProvider keys) => _keys = keys;

    [HttpGet(".well-known/jwks.json")]
    [Produces("application/json")]
    public IActionResult Get()
    {
        var pub = _keys.PublicParameters;
        if (pub is null)
        {
            // HS256-only mode: no asymmetric keys published.
            return Ok(new { keys = Array.Empty<object>() });
        }
        return Ok(new
        {
            keys = new[]
            {
                new
                {
                    kty = "RSA",
                    use = "sig",
                    alg = "RS256",
                    kid = RsaJwtKeyProvider.KeyId,
                    n = pub.Value.N,
                    e = pub.Value.E,
                },
            },
        });
    }
}
