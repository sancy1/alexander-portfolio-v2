// File: ProjectService.API/Controllers/AdminProjectsController.cs
// Purpose: Admin-only CRUD + lifecycle for showcase projects.
//          All writes require the Admin role; every mutation is audited
//          and emits a project.* outbox event.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectService.API.DTOs;
using ProjectService.Application.Interfaces;

namespace ProjectService.API.Controllers;

[ApiController]
[Route("api/v1/admin/projects")]
[Authorize(Policy = "Admin")]
[Produces("application/json")]
public sealed class AdminProjectsController : ControllerBase
{
    private readonly IProjectAdminService _admin;
    private readonly IAuthContext _auth;

    public AdminProjectsController(IProjectAdminService admin, IAuthContext auth)
    {
        _admin = admin;
        _auth = auth;
    }

    private Guid ActorId => _auth.Current.UserId;
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>GET /api/v1/admin/projects?status=page=limit= — all projects incl. drafts.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int limit = 20,
        CancellationToken ct = default)
        => Ok(await _admin.ListAsync(status, page, limit, ct));

    /// <summary>GET /api/v1/admin/projects/{id} — full project incl. content jsonb.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var project = await _admin.GetByIdAsync(id, ct);
        if (project is null) return NotFound(new { error = "not_found" });
        return Ok(project);
    }

    /// <summary>POST /api/v1/admin/projects — create a draft project.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] ProjectUpsertRequestDto dto, CancellationToken ct)
    {
        var result = await _admin.CreateAsync(dto.ToRequest(), ActorId, Ip, ct);
        if (!result.Success) return BadRequest(new { error = result.Error });
        return CreatedAtAction(nameof(Get), new { id = result.EntityId }, new { id = result.EntityId });
    }

    /// <summary>PUT /api/v1/admin/projects/{id} — full update (optimistic concurrency via expectedVersion).</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, [FromBody] ProjectUpsertRequestDto dto, CancellationToken ct)
    {
        var result = await _admin.UpdateAsync(id, dto.ToRequest(), ActorId, Ip, ct);
        return result.Success ? Ok(new { id }) : MapError(result);
    }

    /// <summary>PATCH /api/v1/admin/projects/{id} — partial update (null fields unchanged).</summary>
    [HttpPatch("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Patch(Guid id, [FromBody] ProjectPatchRequestDto dto, CancellationToken ct)
    {
        var result = await _admin.PatchAsync(id, dto.ToRequest(), ActorId, Ip, ct);
        return result.Success ? Ok(new { id }) : MapError(result);
    }

    /// <summary>DELETE /api/v1/admin/projects/{id} — soft-delete (archives the project).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await _admin.DeleteAsync(id, ActorId, Ip, ct);
        return result.Success ? Ok(new { id }) : MapError(result);
    }

    /// <summary>POST /api/v1/admin/projects/{id}/publish — publish + snapshot version.</summary>
    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Publish(Guid id, CancellationToken ct)
    {
        var result = await _admin.PublishAsync(id, ActorId, Ip, ct);
        return result.Success ? Ok(new { id }) : MapError(result);
    }

    /// <summary>POST /api/v1/admin/projects/{id}/unpublish — revert to draft.</summary>
    [HttpPost("{id:guid}/unpublish")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unpublish(Guid id, CancellationToken ct)
    {
        var result = await _admin.UnpublishAsync(id, ActorId, Ip, ct);
        return result.Success ? Ok(new { id }) : MapError(result);
    }

    /// <summary>POST /api/v1/admin/projects/{id}/archive — archive (terminal state).</summary>
    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken ct)
    {
        var result = await _admin.ArchiveAsync(id, ActorId, Ip, ct);
        return result.Success ? Ok(new { id }) : MapError(result);
    }

    /// <summary>GET /api/v1/admin/projects/{id}/versions — publish snapshots.</summary>
    [HttpGet("{id:guid}/versions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Versions(Guid id, CancellationToken ct)
        => Ok(new { versions = await _admin.ListVersionsAsync(id, ct) });

    /// <summary>POST /api/v1/admin/projects/{id}/versions/{versionNumber}/restore — rollback.</summary>
    [HttpPost("{id:guid}/versions/{versionNumber:int}/restore")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RestoreVersion(Guid id, int versionNumber, CancellationToken ct)
    {
        var result = await _admin.RestoreVersionAsync(id, versionNumber, ActorId, Ip, ct);
        return result.Success ? Ok(new { id }) : MapError(result);
    }

    /// <summary>GET /api/v1/admin/projects/audit?entityId=limit= — audit trail.</summary>
    [HttpGet("audit")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Audit([FromQuery] Guid? entityId, [FromQuery] int limit = 50, CancellationToken ct = default)
        => Ok(new { entries = await _admin.ListAuditAsync(entityId, limit, ct) });

    /// <summary>POST /api/v1/admin/projects/{id}/preview — create a draft preview token.</summary>
    [HttpPost("{id:guid}/preview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreatePreview(Guid id, CancellationToken ct)
    {
        var result = await _admin.CreatePreviewTokenAsync(id, ActorId, ct);
        if (!result.Success) return NotFound(new { error = result.Error });
        return Ok(new { token = result.Token, expiresAt = result.ExpiresAt });
    }

    /// <summary>GET /api/v1/admin/projects/{id}/demo-stats — demo session analytics.</summary>
    [HttpGet("{id:guid}/demo-stats")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DemoStats(Guid id, CancellationToken ct)
    {
        var stats = await _admin.GetDemoStatsAsync(id, ct);
        if (stats is null) return NotFound(new { error = "not_found" });
        return Ok(stats);
    }

    private IActionResult MapError(AdminMutationResult result) => result.Error switch
    {
        "not_found" => NotFound(new { error = result.Error }),
        "version_conflict" => Conflict(new { error = result.Error }),
        _ => BadRequest(new { error = result.Error }),
    };
}
