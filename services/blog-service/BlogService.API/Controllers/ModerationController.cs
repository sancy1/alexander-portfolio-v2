// File: BlogService.API/Controllers/ModerationController.cs
// layer:    API / Controllers
// purpose:  Moderation queue, actions, user blocks (S24 completion).

using BlogService.Application.Interfaces;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers;

/// <summary>
/// Moderation endpoints. Queue + actions require admin or blog moderator
/// (blog_members.is_moderator). Blocks are per-user self-service.
/// </summary>
[ApiController]
[Route("api/v1/blog")]
[Authorize(Policy = "UserOrAdmin")]
[Produces("application/json")]
public sealed class ModerationController : ControllerBase
{
    private readonly ModerationService _mod;
    private readonly IAuthContext _auth;
    private readonly AppDbContext _db;

    public ModerationController(ModerationService mod, IAuthContext auth, AppDbContext db)
    {
        _mod = mod;
        _auth = auth;
        _db = db;
    }

    private Guid UserId => _auth.Current.UserId;

    private async Task<bool> RequireModeratorAsync(CancellationToken ct)
        => await _mod.IsModeratorAsync(UserId, _auth.Current.IsAdmin, ct);

    /// <summary>Moderation queue: open reports + hidden comments + recent actions.</summary>
    [HttpGet("moderation/queue")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Queue([FromQuery] int limit = 50, CancellationToken ct = default)
    {
        if (!await RequireModeratorAsync(ct)) return Forbid();
        return Ok(await _mod.GetQueueAsync(limit, ct));
    }

    /// <summary>Apply a moderation action to a post/comment, or suspend/unsuspend a user.</summary>
    [HttpPost("moderation/actions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Act([FromBody] ModerationActionRequest request, CancellationToken ct)
    {
        if (!await RequireModeratorAsync(ct)) return Forbid();

        if (request.TargetType == "user")
        {
            var ok = await _mod.SetUserStatusAsync(
                request.TargetId, request.Action, UserId, request.Reason, ct);
            return ok ? Ok(new { applied = true }) : NotFound();
        }

        var record = await _mod.ActOnContentAsync(
            request.TargetType, request.TargetId, request.Action, UserId, request.Reason, ct);
        return record is null ? NotFound() : Ok(record);
    }

    /// <summary>Block a user — their comments are hidden from the caller's views.</summary>
    [HttpPost("me/blocks/{blockedId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Block(Guid blockedId, CancellationToken ct)
    {
        var ok = await _mod.BlockAsync(UserId, blockedId, ct);
        return ok ? NoContent() : BadRequest();
    }

    /// <summary>Unblock a user.</summary>
    [HttpDelete("me/blocks/{blockedId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unblock(Guid blockedId, CancellationToken ct)
        => await _mod.UnblockAsync(UserId, blockedId, ct) ? NoContent() : NotFound();

    /// <summary>List users the caller has blocked.</summary>
    [HttpGet("me/blocks")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListBlocks(CancellationToken ct)
    {
        var ids = await _mod.ListBlockedAsync(UserId, ct);
        var members = await _db.BlogMembers.AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .Select(m => new { m.Id, m.Username, m.DisplayName, m.AvatarUrl })
            .ToListAsync(ct);
        return Ok(new { items = members });
    }
}

public sealed record ModerationActionRequest(
    string TargetType,   // post | comment | user
    Guid TargetId,
    string Action,       // remove | restore | warn | suspend | unsuspend | hide | unhide
    string? Reason);
