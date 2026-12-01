// File: ProjectService.API/Controllers/ProjectsController.cs
// Purpose: Public read API for the project showcase — faceted listing,
//          detail with prev/next, category facets. No auth required.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectService.Application.Interfaces;

namespace ProjectService.API.Controllers;

[ApiController]
[Route("api/v1/projects")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class ProjectsController : ControllerBase
{
    private readonly IProjectQueryService _queries;
    private readonly ICategoryService _categories;

    public ProjectsController(IProjectQueryService queries, ICategoryService categories)
    {
        _queries = queries;
        _categories = categories;
    }

    /// <summary>
    /// GET /api/v1/projects?tab=category=year=q=sort=page=limit=
    /// Faceted, paginated project grid. Only published projects are served.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? tab,
        [FromQuery] Guid? category,
        [FromQuery] int? year,
        [FromQuery] string? q,
        [FromQuery] string? sort,
        [FromQuery] int page = 1,
        [FromQuery] int limit = 6,
        CancellationToken ct = default)
    {
        var result = await _queries.ListAsync(
            new ProjectQuery(tab, category, year, q, sort, page, limit), ct);
        return Ok(result);
    }

    /// <summary>GET /api/v1/projects/categories — active categories with published counts.</summary>
    [HttpGet("categories")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Categories(CancellationToken ct)
    {
        var facets = await _queries.GetCategoriesAsync(ct);
        return Ok(new { categories = facets });
    }

    /// <summary>GET /api/v1/projects/{slug} — full project detail + prev/next.</summary>
    [HttpGet("{slug}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Detail(string slug, CancellationToken ct)
    {
        var detail = await _queries.GetBySlugAsync(slug, ct);
        if (detail is null) return NotFound(new { error = "project_not_found" });
        return Ok(detail);
    }

    /// <summary>GET /api/v1/projects/preview/{token} — view a draft project via preview token.</summary>
    [HttpGet("preview/{token}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Preview(string token, CancellationToken ct)
    {
        var detail = await _queries.GetByPreviewTokenAsync(token, ct);
        if (detail is null) return NotFound(new { error = "preview_token_invalid_or_expired" });
        return Ok(detail);
    }
}
