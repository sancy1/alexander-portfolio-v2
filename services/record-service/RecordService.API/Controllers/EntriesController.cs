// File: RecordService.API/Controllers/EntriesController.cs
// layer:    API / Controllers
// purpose:  Owner CRUD for community-record section entries.
//           All routes require JWT; ownership is enforced by member_id = caller.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RecordService.Application.Interfaces;
using RecordService.Infrastructure.Services;

namespace RecordService.API.Controllers;

[ApiController]
[Route("api/v1/entries")]
[Authorize]
public sealed class EntriesController : ControllerBase
{
    private readonly EntryService _entries;
    private readonly ProfileService _profiles;
    private readonly IAuthContext _auth;

    public EntriesController(EntryService entries, ProfileService profiles, IAuthContext auth)
    {
        _entries = entries;
        _profiles = profiles;
        _auth = auth;
    }

    /// <summary>List the caller's entries, optionally filtered by section.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? section, CancellationToken ct)
    {
        var memberId = _auth.Current.UserId;
        var items = string.IsNullOrWhiteSpace(section)
            ? await _entries.ListByMemberAsync(memberId, ct)
            : await _entries.ListSectionAsync(memberId, section, ct);
        return Ok(items.Select(ToDto));
    }

    /// <summary>Create an entry in a section.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] EntryRequest request, CancellationToken ct)
    {
        var entry = await _entries.CreateAsync(
            _auth.Current.UserId, request.Section, request.Title, request.Subtitle,
            request.Description, request.Tags, request.Url, request.ExtraJson, ct);

        if (entry is null)
            return BadRequest(new { message = "Validation failed or section limit reached (max 30)" });

        await InvalidateProfileAsync(ct);
        return CreatedAtAction(nameof(List), new { section = entry.Section }, ToDto(entry));
    }

    /// <summary>Update an owned entry.</summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] EntryUpdateRequest request, CancellationToken ct)
    {
        var entry = await _entries.UpdateAsync(
            id, _auth.Current.UserId, request.Title, request.Subtitle, request.Description,
            request.Tags, request.Url, request.ExtraJson, request.SortOrder, ct);

        if (entry is null) return NotFound(new { message = "Entry not found" });

        await InvalidateProfileAsync(ct);
        return Ok(ToDto(entry));
    }

    /// <summary>Delete an owned entry.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var ok = await _entries.DeleteAsync(id, _auth.Current.UserId, ct);
        if (!ok) return NotFound(new { message = "Entry not found" });

        await InvalidateProfileAsync(ct);
        return NoContent();
    }

    /// <summary>Reorder entries within a section.</summary>
    [HttpPost("reorder")]
    public async Task<IActionResult> Reorder([FromBody] ReorderRequest request, CancellationToken ct)
    {
        var ok = await _entries.ReorderAsync(
            _auth.Current.UserId, request.Section, request.OrderedIds, ct);
        if (!ok) return BadRequest(new { message = "Invalid section or entry ids" });
        return NoContent();
    }

    /// <summary>Replace an entire section atomically (Studio publish / bulk save).</summary>
    [HttpPut("section/{section}")]
    public async Task<IActionResult> ReplaceSection(string section, [FromBody] ReplaceSectionRequest request, CancellationToken ct)
    {
        var drafts = request.Entries.Select(e => new EntryService.EntryDraft(
            e.Title, e.Subtitle, e.Description, e.Tags, e.Url, e.ExtraJson)).ToList();

        var ok = await _entries.ReplaceSectionAsync(_auth.Current.UserId, section, drafts, ct);
        if (!ok) return BadRequest(new { message = "Validation failed or section limit reached" });

        await InvalidateProfileAsync(ct);
        return Ok(new { section, count = drafts.Count });
    }

    private async Task InvalidateProfileAsync(CancellationToken ct)
    {
        var member = await _profiles.GetByMemberIdAsync(_auth.Current.UserId, ct);
        if (member is not null)
            await _profiles.InvalidateAsync(member.Member.Username, ct);
    }

    private static object ToDto(Domain.Entities.PortfolioEntry e) => new
    {
        id = e.Id,
        section = e.Section,
        sortOrder = e.SortOrder,
        title = e.Title,
        subtitle = e.Subtitle,
        description = e.Description,
        tags = e.Tags,
        url = e.Url,
        slug = e.Slug,
        extra = string.IsNullOrEmpty(e.Extra)
            ? null
            : System.Text.Json.JsonSerializer.Deserialize<object>(e.Extra),
        createdAt = e.CreatedAt,
        updatedAt = e.UpdatedAt
    };

    public sealed class EntryRequest
    {
        public string Section { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string? Description { get; set; }
        public string? Tags { get; set; }
        public string? Url { get; set; }
        public string? ExtraJson { get; set; }
    }

    public sealed class EntryUpdateRequest
    {
        public string? Title { get; set; }
        public string? Subtitle { get; set; }
        public string? Description { get; set; }
        public string? Tags { get; set; }
        public string? Url { get; set; }
        public string? ExtraJson { get; set; }
        public int? SortOrder { get; set; }
    }

    public sealed class ReorderRequest
    {
        public string Section { get; set; } = string.Empty;
        public List<Guid> OrderedIds { get; set; } = new();
    }

    public sealed class ReplaceSectionRequest
    {
        public List<EntryRequest> Entries { get; set; } = new();
    }
}
