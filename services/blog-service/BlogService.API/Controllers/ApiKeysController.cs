// File: BlogService.API/Controllers/ApiKeysController.cs
// layer:    API / Controllers
// purpose:  Developer API key management — JWT-only (S28).
//           Key management is NEVER available via API key auth (spec §6.4).

using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BlogService.API.Controllers;

[ApiController]
[Route("api/v1/me/api-keys")]
[Authorize(Policy = "UserOrAdmin")]
[Produces("application/json")]
public sealed class ApiKeysController : ControllerBase
{
    private readonly ApiKeyService _keys;
    private readonly IAuthContext _auth;

    public ApiKeysController(ApiKeyService keys, IAuthContext auth)
    {
        _keys = keys;
        _auth = auth;
    }

    private Guid UserId => _auth.Current.UserId;

    public sealed record CreateKeyRequest(string Name, string Environment, string[] Scopes, int? ExpiresInDays);
    public sealed record RevokeKeyRequest(string? Reason);

    private static object ToDto(ApiKey k) => new
    {
        id = k.Id,
        name = k.Name,
        environment = k.Environment,
        publicKeyId = k.PublicKeyId,
        keyPrefix = k.KeyPrefix,
        status = k.Status,
        rateLimitTier = k.RateLimitTier,
        scopes = k.Scopes.Select(s => s.Scope),
        expiresAt = k.ExpiresAt,
        lastUsedAt = k.LastUsedAt,
        createdAt = k.CreatedAt,
    };

    /// <summary>List the caller's API keys (secrets/hashes never returned).</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var keys = await _keys.ListAsync(UserId, ct);
        return Ok(new { items = keys.Select(ToDto) });
    }

    /// <summary>Create a key. The full secret is returned ONCE in this response.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateKeyRequest request, CancellationToken ct)
    {
        var result = await _keys.CreateAsync(
            UserId, request.Name, request.Environment ?? "live",
            request.Scopes ?? Array.Empty<string>(), request.ExpiresInDays, ct);
        if (result is null) return BadRequest(new { error = "Invalid request or key limit reached" });

        var (key, fullKey) = result.Value;
        return CreatedAtAction(nameof(List), new
        {
            id = key.Id,
            key = fullKey, // shown once — store it now
            keyDto = ToDto(key),
        });
    }

    /// <summary>Revoke a key (owner or admin).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(Guid id, [FromBody] RevokeKeyRequest? request, CancellationToken ct)
    {
        var ok = await _keys.RevokeAsync(id, UserId, _auth.Current.IsAdmin, request?.Reason, ct);
        return ok ? NoContent() : NotFound();
    }
}
