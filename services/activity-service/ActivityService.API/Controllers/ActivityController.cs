// File: ActivityService.API/Controllers/ActivityController.cs
// Purpose: Member activity timeline API — feed, stats, trend, breakdown.
//          Owner-only: userId always comes from the JWT, never client input.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ActivityService.Application.Interfaces;
using ActivityService.Application.Interfaces.Services;

namespace ActivityService.API.Controllers;

[ApiController]
[Route("api/v1/activity")]
[Authorize(Policy = "UserOrAdmin")]
public sealed class ActivityController : ControllerBase
{
    private readonly IActivityQueryService _query;
    private readonly IAuthContext _auth;
    private readonly ILogger<ActivityController> _logger;

    public ActivityController(
        IActivityQueryService query,
        IAuthContext auth,
        ILogger<ActivityController> logger)
    {
        _query = query;
        _auth = auth;
        _logger = logger;
    }

    /// <summary>Cursor-paginated activity feed with optional type/search filters.</summary>
    [HttpGet]
    public async Task<IActionResult> Feed(
        [FromQuery] string? type,
        [FromQuery] string? q,
        [FromQuery] string? cursor,
        [FromQuery] int limit = 30,
        CancellationToken ct = default)
    {
        var userId = _auth.Current.UserId;
        if (userId == Guid.Empty) return Unauthorized();

        var result = await _query.GetFeedAsync(userId, type, q, cursor, limit, ct);
        return Ok(result);
    }

    /// <summary>Feed items grouped into Today/Yesterday/This week/date buckets.</summary>
    [HttpGet("day-groups")]
    public async Task<IActionResult> DayGroups(
        [FromQuery] string? type,
        [FromQuery] string? q,
        [FromQuery] string? cursor,
        [FromQuery] int limit = 60,
        CancellationToken ct = default)
    {
        var userId = _auth.Current.UserId;
        if (userId == Guid.Empty) return Unauthorized();

        var result = await _query.GetDayGroupsAsync(userId, type, q, cursor, limit, ct);
        return Ok(new { groups = result });
    }

    /// <summary>Period-scoped stat counters for the 4 stat cards.</summary>
    [HttpGet("stats")]
    public async Task<IActionResult> Stats(
        [FromQuery] string period = "week",
        CancellationToken ct = default)
    {
        var userId = _auth.Current.UserId;
        if (userId == Guid.Empty) return Unauthorized();

        var result = await _query.GetStatsAsync(userId, period, ct);
        return Ok(result);
    }

    /// <summary>Daily event counts for the trend bar chart.</summary>
    [HttpGet("trend")]
    public async Task<IActionResult> Trend(
        [FromQuery] int days = 7,
        CancellationToken ct = default)
    {
        var userId = _auth.Current.UserId;
        if (userId == Guid.Empty) return Unauthorized();

        var result = await _query.GetTrendAsync(userId, days, ct);
        return Ok(new { days, points = result });
    }

    /// <summary>Category distribution for the top-types widget.</summary>
    [HttpGet("breakdown")]
    public async Task<IActionResult> Breakdown(
        [FromQuery] string period = "week",
        CancellationToken ct = default)
    {
        var userId = _auth.Current.UserId;
        if (userId == Guid.Empty) return Unauthorized();

        var result = await _query.GetBreakdownAsync(userId, period, ct);
        return Ok(new { period, items = result });
    }
}
