// File: RecordService.API/Controllers/StudioController.cs
// layer:    API / Controllers
// purpose:  Portfolio Studio endpoints — AI generation (preview only) and
//           atomic publish of generated entries into a section.
//           All routes require JWT; generation forwards the caller's token to
//           ai-studio so usage limits and BYOK apply to the member.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RecordService.Application.Interfaces;
using RecordService.Infrastructure.Services;

namespace RecordService.API.Controllers;

[ApiController]
[Route("api/v1/studio")]
[Authorize]
public sealed class StudioController : ControllerBase
{
    private readonly StudioService _studio;
    private readonly IAuthContext _auth;

    public StudioController(StudioService studio, IAuthContext auth)
    {
        _studio = studio;
        _auth = auth;
    }

    /// <summary>Generate candidate entries for one section (preview — nothing saved).</summary>
    [HttpPost("generate/section")]
    public async Task<IActionResult> GenerateSection([FromBody] GenerateSectionRequest req, CancellationToken ct)
    {
        var result = await _studio.GenerateSectionAsync(
            _auth.Current.UserId, req.Section, req.Brief, BearerToken(), ct);
        return Result(result);
    }

    /// <summary>Generate a full portfolio draft across all sections (preview — nothing saved).</summary>
    [HttpPost("generate/full")]
    public async Task<IActionResult> GenerateFull([FromBody] GenerateFullRequest req, CancellationToken ct)
    {
        var brief = new StudioBrief(
            req.FullName, req.CurrentRole, req.YearsOfExperience, req.CompanyOrSchool,
            req.Location, req.KeySkills, req.ProjectsBuilt, req.Achievements,
            req.Education, req.Interests, req.Now, req.Tone, req.Audience, req.Notes);

        var result = await _studio.GenerateFullAsync(
            _auth.Current.UserId, brief, BearerToken(), ct);
        return Result(result);
    }

    /// <summary>Publish a full generated portfolio: profile headline/bio + all sections.</summary>
    [HttpPost("publish/full")]
    public async Task<IActionResult> PublishFull([FromBody] PublishFullRequest req, CancellationToken ct)
    {
        var sections = new Dictionary<string, List<EntryService.EntryDraft>>(StringComparer.Ordinal);
        foreach (var (section, entries) in req.Sections)
        {
            sections[section] = entries.Select(e => new EntryService.EntryDraft(
                e.Title, e.Subtitle, e.Description, e.Tags, e.Url, e.ExtraJson)).ToList();
        }

        var (ok, error) = await _studio.PublishFullAsync(_auth.Current.UserId,
            new StudioPublish(req.Headline, req.Bio, sections), ct);
        if (!ok) return BadRequest(new { message = error ?? "publish_failed" });
        return Ok(new { sections = sections.Count });
    }

    /// <summary>Publish entries into a section atomically (replaces existing entries).</summary>
    [HttpPost("publish/section")]
    public async Task<IActionResult> PublishSection([FromBody] PublishSectionRequest req, CancellationToken ct)
    {
        var drafts = req.Entries.Select(e => new EntryService.EntryDraft(
            e.Title, e.Subtitle, e.Description, e.Tags, e.Url, e.ExtraJson)).ToList();

        var ok = await _studio.PublishSectionAsync(_auth.Current.UserId, req.Section, drafts, ct);
        if (!ok) return BadRequest(new { message = "Validation failed or section limit reached" });
        return Ok(new { section = req.Section, count = drafts.Count });
    }

    private IActionResult Result(StudioGenerateResult r)
    {
        if (!r.Success)
            return StatusCode(StatusCodes.Status502BadGateway,
                new { error = r.ErrorCode, message = r.ErrorMessage });

        if (r.Sections is not null)
            return Ok(new { sections = r.Sections });

        return Ok(new { entries = r.Entries });
    }

    private string? BearerToken()
    {
        var header = Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? header[prefix.Length..].Trim()
            : null;
    }

    public sealed class GenerateSectionRequest
    {
        public string Section { get; set; } = string.Empty;
        public string Brief { get; set; } = string.Empty;
    }

    public sealed class GenerateFullRequest
    {
        public string? FullName { get; set; }
        public string? CurrentRole { get; set; }
        public string? YearsOfExperience { get; set; }
        public string? CompanyOrSchool { get; set; }
        public string? Location { get; set; }
        public string? KeySkills { get; set; }
        public string? ProjectsBuilt { get; set; }
        public string? Achievements { get; set; }
        public string? Education { get; set; }
        public string? Interests { get; set; }
        public string? Now { get; set; }
        public string? Tone { get; set; }
        public string? Audience { get; set; }
        public string? Notes { get; set; }
    }

    public sealed class PublishFullRequest
    {
        public string? Headline { get; set; }
        public string? Bio { get; set; }
        public Dictionary<string, List<StudioEntryRequest>> Sections { get; set; } = new();
    }

    public sealed class PublishSectionRequest
    {
        public string Section { get; set; } = string.Empty;
        public List<StudioEntryRequest> Entries { get; set; } = new();
    }

    public sealed class StudioEntryRequest
    {
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string? Description { get; set; }
        public string? Tags { get; set; }
        public string? Url { get; set; }
        public string? ExtraJson { get; set; }
    }
}
