// File: RecordService.API/Controllers/ProfilesController.cs
// layer:    API / Controllers
// purpose:  Community-record profile endpoints.
//           GET  /api/v1/profiles/{username}  — public aggregate (no auth)
//           GET  /api/v1/profiles/me          — owner view (JWT)
//           GET  /api/v1/profiles/me/sections/{section} — owner section read

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RecordService.API.DTOs;
using RecordService.Application.Interfaces;
using RecordService.Infrastructure.Services;

namespace RecordService.API.Controllers;

[ApiController]
[Route("api/v1/profiles")]
public sealed class ProfilesController : ControllerBase
{
    private readonly ProfileService _profiles;
    private readonly BlogPostsService _blogPosts;
    private readonly AuthProfileSyncService _authSync;
    private readonly IAuthContext _auth;

    public ProfilesController(
        ProfileService profiles, BlogPostsService blogPosts,
        AuthProfileSyncService authSync, IAuthContext auth)
    {
        _profiles = profiles;
        _blogPosts = blogPosts;
        _authSync = authSync;
        _auth = auth;
    }

    /// <summary>Public community record by username — member + sections + stats.</summary>
    [HttpGet("{username}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPublic(string username, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Length > 80)
            return BadRequest(new { message = "Invalid username" });

        var profile = await _profiles.GetPublicByUsernameAsync(username, ct);
        if (profile is null) return NotFound(new { message = "Record not found" });

        return Ok(ToDto(profile));
    }

    /// <summary>Owner view of the caller's own record.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMine(CancellationToken ct)
    {
        var profile = await _profiles.GetByMemberIdAsync(_auth.Current.UserId, ct);
        if (profile is null) return NotFound(new { message = "Record not found — complete registration first" });

        return Ok(ToDto(profile));
    }

    /// <summary>Owner profile patch — all fields optional.</summary>
    [HttpPatch("me")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMine([FromBody] ProfileUpdateRequest req, CancellationToken ct)
    {
        var update = new ProfileUpdate(
            Username: req.Username,
            DisplayName: req.DisplayName,
            FullName: req.FullName,
            JobTitle: req.JobTitle,
            Headline: req.Headline,
            Tagline: req.Tagline,
            Bio: req.Bio,
            Phone: req.Phone,
            Location: req.Location,
            Website: req.Website,
            SocialLinks: req.SocialLinks,
            ContactEmail: req.ContactEmail,
            IsAvailable: req.IsAvailable);

        var (member, error) = await _profiles.UpdateProfileAsync(_auth.Current.UserId, update, ct);
        if (error is null)
        {
            // F2: keep auth-service SocialUser in sync (best-effort; auth's
            // profile_updated event re-syncs record_members afterwards).
            await _authSync.SyncAsync(update, BearerToken(), ct);
        }
        return error switch
        {
            null => Ok(new { ok = true, username = member!.Username }),
            "not_found" => NotFound(new { message = "Record not found — complete registration first" }),
            "account_inactive" => StatusCode(403, new { message = "Account is not active" }),
            "username_taken" => Conflict(new { message = "Username is already taken" }),
            "invalid_username" => BadRequest(new { message = "Username must be 3-50 chars: lowercase letters, digits, hyphens" }),
            "invalid_website" => BadRequest(new { message = "Website must start with http:// or https://" }),
            "invalid_contact_email" => BadRequest(new { message = "Contact email is invalid" }),
            "invalid_social_links" => BadRequest(new { message = "Social links must be valid handles or https URLs" }),
            _ when error.EndsWith("_too_long") || error == "social_links_too_large" =>
                BadRequest(new { message = "Field exceeds maximum length", code = error }),
            _ => BadRequest(new { message = error })
        };
    }

    /// <summary>Blog tab — published posts from blog-service for this username.</summary>
    [HttpGet("{username}/blog")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBlog(
        string username, [FromQuery] int page = 1, [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Length > 80)
            return BadRequest(new { message = "Invalid username" });

        page = Math.Clamp(page, 1, 100);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var items = await _blogPosts.ListPublishedAsync(username, page, pageSize, ct);
        return Ok(new { items, page, pageSize });
    }

    /// <summary>Check whether a username slug is available to claim.</summary>
    [HttpGet("check-username/{username}")]
    [Authorize]
    public async Task<IActionResult> CheckUsername(string username, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Length > 50)
            return BadRequest(new { message = "Invalid username" });

        var taken = await _profiles.IsUsernameTakenAsync(username, _auth.Current.UserId, ct);
        return Ok(new { username = username.Trim().ToLowerInvariant(), available = !taken });
    }

    private string? BearerToken()
    {
        var header = Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? header[prefix.Length..].Trim()
            : null;
    }

    private static object ToDto(PublicProfile p) => new
    {
        member = new
        {
            id = p.Member.Id,
            username = p.Member.Username,
            displayName = p.Member.DisplayName,
            fullName = p.Member.FullName,
            jobTitle = p.Member.JobTitle,
            headline = p.Member.Headline,
            tagline = p.Member.Tagline,
            bio = p.Member.Bio,
            phone = p.Member.Phone,
            location = p.Member.Location,
            website = p.Member.Website,
            avatarUrl = p.Member.AvatarUrl,
            contactEmail = p.Member.ContactEmail,
            socialLinks = string.IsNullOrEmpty(p.Member.SocialLinks)
                ? null
                : System.Text.Json.JsonSerializer.Deserialize<object>(p.Member.SocialLinks),
            isAvailable = p.Member.IsAvailable,
            role = p.Member.Role,
            createdAt = p.Member.CreatedAt
        },
        stats = new
        {
            projects = p.Stats.Projects,
            technologies = p.Stats.Technologies,
            certifications = p.Stats.Certifications,
            awards = p.Stats.Awards,
            experience = p.Stats.Experience,
            memberSince = p.Stats.MemberSince
        },
        sections = p.Sections.ToDictionary(
            kv => kv.Key,
            kv => (object)kv.Value.Select(e => new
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
            }).ToList())
    };
}
