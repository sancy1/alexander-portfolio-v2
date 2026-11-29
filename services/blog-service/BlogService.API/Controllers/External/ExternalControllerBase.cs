// File: BlogService.API/Controllers/External/ExternalControllerBase.cs
// layer:    API / Controllers
// purpose:  Base for /api/v1/external/* — scope checks + idempotent writes (S29).

using BlogService.API.Security;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace BlogService.API.Controllers.External;

[ApiController]
[Route("api/v1/external")]
[Authorize(Policy = "ExternalApi")]
[EnableCors("ExternalApi")]
[Produces("application/json")]
public abstract class ExternalControllerBase : ControllerBase
{
    private readonly IApiKeyContext _apiKey;
    private readonly IdempotencyService _idempotency;

    protected ExternalControllerBase(IApiKeyContext apiKey, IdempotencyService idempotency)
    {
        _apiKey = apiKey;
        _idempotency = idempotency;
    }

    /// <summary>Owner user id from the API key principal.</summary>
    protected Guid UserId => _apiKey.Current?.UserId ?? Guid.Empty;

    /// <summary>True when the key grants the scope.</summary>
    protected bool HasScope(string scope) => _apiKey.Current is not null && _apiKey.HasScope(scope);

    /// <summary>403 when the key lacks the scope.</summary>
    protected IActionResult? RequireScope(string scope)
        => HasScope(scope) ? null : StatusCode(StatusCodes.Status403Forbidden, new { error = $"Missing scope: {scope}" });

    /// <summary>
    /// Execute a write with Idempotency-Key support. The header is REQUIRED —
    /// missing key → 400. A replay returns the stored response; otherwise the
    /// action runs and its result is stored for 24h.
    /// </summary>
    protected async Task<IActionResult> IdempotentAsync(
        Func<Task<(int Status, object Body)>> action, CancellationToken ct)
    {
        var key = Request.Headers[IdempotencyService.HeaderName].ToString();
        var route = $"{Request.Method} {Request.Path}";

        // Spec §6.4: Idempotency-Key is REQUIRED on all writes.
        if (string.IsNullOrWhiteSpace(key))
        {
            return BadRequest(new { error = "idempotency_key_required" });
        }

        var replay = await _idempotency.TryReplayAsync(UserId, key, route, ct);
        if (replay is not null)
        {
            return new ContentResult
            {
                Content = replay.Value.Body,
                ContentType = "application/json",
                StatusCode = replay.Value.Status,
            };
        }

        var (status, body) = await action();
        if (status < 500)
        {
            await _idempotency.StoreAsync(UserId, key, route, status, body, ct);
        }
        return new ObjectResult(body) { StatusCode = status };
    }
}
