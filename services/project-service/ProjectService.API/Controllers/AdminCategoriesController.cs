// File: ProjectService.API/Controllers/AdminCategoriesController.cs
// Purpose: Admin-only CRUD for project categories.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectService.API.DTOs;
using ProjectService.Application.Interfaces;

namespace ProjectService.API.Controllers;

[ApiController]
[Route("api/v1/admin/categories")]
[Authorize(Policy = "Admin")]
[Produces("application/json")]
public sealed class AdminCategoriesController : ControllerBase
{
    private readonly ICategoryService _categories;
    private readonly IAuthContext _auth;

    public AdminCategoriesController(ICategoryService categories, IAuthContext auth)
    {
        _categories = categories;
        _auth = auth;
    }

    private Guid ActorId => _auth.Current.UserId;
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>GET /api/v1/admin/categories?includeInactive= — all categories.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive = false, CancellationToken ct = default)
        => Ok(new { categories = await _categories.ListAllAsync(includeInactive, ct) });

    /// <summary>POST /api/v1/admin/categories — create a category.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CategoryUpsertRequestDto dto, CancellationToken ct)
    {
        var result = await _categories.CreateAsync(dto.ToRequest(), ActorId, Ip, ct);
        if (!result.Success) return BadRequest(new { error = result.Error });
        return CreatedAtAction(nameof(List), new { id = result.EntityId }, new { id = result.EntityId });
    }

    /// <summary>PUT /api/v1/admin/categories/{id} — update a category.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, [FromBody] CategoryUpsertRequestDto dto, CancellationToken ct)
    {
        var result = await _categories.UpdateAsync(id, dto.ToRequest(), ActorId, Ip, ct);
        return result.Success ? Ok(new { id }) : MapError(result);
    }

    /// <summary>DELETE /api/v1/admin/categories/{id} — delete (blocked if in use).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await _categories.DeleteAsync(id, ActorId, Ip, ct);
        return result.Success ? Ok(new { id }) : MapError(result);
    }

    private IActionResult MapError(AdminMutationResult result) => result.Error switch
    {
        "not_found" => NotFound(new { error = result.Error }),
        _ => BadRequest(new { error = result.Error }),
    };
}
