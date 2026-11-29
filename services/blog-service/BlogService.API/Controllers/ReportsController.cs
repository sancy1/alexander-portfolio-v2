// File: BlogService.API/Controllers/ReportsController.cs
// layer:    API / Controllers
// purpose:  Content reports + admin moderation queue (S24).

using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers;

[ApiController]
[Route("api/v1/blog")]
[Authorize(Policy = "UserOrAdmin")]
[Produces("application/json")]
public sealed class ReportsController : ControllerBase
{
    private readonly IAuthContext _auth;
    private readonly AppDbContext _db;

    public ReportsController(IAuthContext auth, AppDbContext db)
    {
        _auth = auth;
        _db = db;
    }

    /// <summary>Report a post or comment.</summary>
    [HttpPost("reports")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create([FromBody] CreateReportRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        if (request.TargetType is not ("post" or "comment")) return BadRequest();
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 500) return BadRequest();

        // Target must exist
        var exists = request.TargetType == "post"
            ? await _db.Posts.AnyAsync(p => p.Id == request.TargetId && !p.IsDeleted, ct)
            : await _db.Comments.AnyAsync(c => c.Id == request.TargetId, ct);
        if (!exists) return NotFound();

        // One open report per reporter per target
        var dup = await _db.Reports.AnyAsync(r =>
            r.TargetType == request.TargetType && r.TargetId == request.TargetId
            && r.ReporterId == auth.UserId && r.Status == "open", ct);
        if (dup) return Ok(new { status = "already_reported" });

        var report = new Report
        {
            TargetType = request.TargetType,
            TargetId = request.TargetId,
            ReporterId = auth.UserId,
            Reason = request.Reason.Trim(),
            Status = "open",
            CreatedAt = DateTime.UtcNow,
        };
        _db.Reports.Add(report);
        await _db.SaveChangesAsync(ct);
        return Created($"/api/v1/blog/reports/{report.Id}", new { report.Id, status = report.Status });
    }

    /// <summary>Admin: list reports (filter by status).</summary>
    [HttpGet("admin/reports")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> List([FromQuery] string status = "open", [FromQuery] int limit = 50, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 100);
        var items = await _db.Reports.AsNoTracking()
            .Where(r => r.Status == status)
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);
        return Ok(new { items });
    }

    /// <summary>Admin: resolve or dismiss a report.</summary>
    [HttpPost("admin/reports/{id:guid}/resolve")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Resolve(Guid id, [FromBody] ResolveReportRequest request, CancellationToken ct)
    {
        var report = await _db.Reports.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (report is null) return NotFound();
        if (request.Action is not ("resolve" or "dismiss")) return BadRequest();

        report.Status = request.Action == "resolve" ? "resolved" : "dismissed";
        report.ResolvedBy = _auth.Current.UserId;
        report.ResolvedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(new { status = report.Status });
    }
}

public sealed record CreateReportRequest(string TargetType, Guid TargetId, string Reason);
public sealed record ResolveReportRequest(string Action);
