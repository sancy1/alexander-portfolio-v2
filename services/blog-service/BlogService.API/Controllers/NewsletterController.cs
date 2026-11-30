// File: BlogService.API/Controllers/NewsletterController.cs
// layer:    API / Controllers
// purpose:  Newsletter subscribe/confirm/unsubscribe + admin management +
//           service-to-service subscriber export (S21/S27).
//           Lifecycle events are emitted to the outbox so notification-service
//           can deliver confirmation emails and campaign fan-out. In-app
//           notifications keep working even when no email channel is configured.

using System.Security.Cryptography;
using BlogService.Application.Interfaces;
using BlogService.Application.Interfaces.Messaging;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers;

[ApiController]
[Route("api/v1/blog/newsletter")]
[Produces("application/json")]
public sealed class NewsletterController : ControllerBase
{
    private readonly IAuthContext _auth;
    private readonly AppDbContext _db;
    private readonly IOutboxEmitter _outbox;
    private readonly IConfiguration _configuration;
    private readonly ILogger<NewsletterController> _logger;

    public NewsletterController(
        IAuthContext auth,
        AppDbContext db,
        IOutboxEmitter outbox,
        IConfiguration configuration,
        ILogger<NewsletterController> logger)
    {
        _auth = auth;
        _db = db;
        _outbox = outbox;
        _configuration = configuration;
        _logger = logger;
    }

    private static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24));

    private (Guid userId, string userType) ActorFor(Guid? subscriberUserId)
    {
        if (_auth.Current.IsAuthenticated)
            return (_auth.Current.UserId, "user");
        return (subscriberUserId ?? Guid.Empty, "system");
    }

    private async Task EmitSubscribedAsync(NewsletterSubscription sub, bool resubscribe, CancellationToken ct)
    {
        var (uid, utype) = ActorFor(sub.UserId);
        await _outbox.EmitAsync(uid, utype, "blog.newsletter.subscribed", "blog.newsletter.subscribed",
            new
            {
                email = sub.Email,
                subscriptionId = sub.Id,
                resubscribe,
                confirmToken = sub.ConfirmToken,
                unsubscribeToken = sub.UnsubscribeToken,
            }, ct: ct);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Subscribe an email (public, double opt-in). Emits
    /// blog.newsletter.subscribed so notification-service sends the confirmation email.</summary>
    [HttpPost("subscribe")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Subscribe([FromBody] SubscribeRequest request, CancellationToken ct)
    {
        var email = request.Email?.Trim().ToLowerInvariant();
        // Strict charset: printable ASCII local-part + @ + domain only.
        // Rejects CRLF/control chars (SMTP header injection), spaces, angle brackets.
        if (string.IsNullOrWhiteSpace(email) || email.Length > 320 ||
            !System.Text.RegularExpressions.Regex.IsMatch(email,
                @"^[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}$"))
            return BadRequest(new { error = "invalid email" });

        var existing = await _db.NewsletterSubscriptions
            .FirstOrDefaultAsync(s => s.Email == email && s.UnsubscribedAt == null, ct);
        if (existing is not null)
        {
            // Resubscribe: refresh tokens, keep confirmed state
            existing.ConfirmToken = NewToken();
            existing.UnsubscribeToken ??= NewToken();
            existing.UserId = _auth.Current.IsAuthenticated ? _auth.Current.UserId : existing.UserId;
            await _db.SaveChangesAsync(ct);
            await EmitSubscribedAsync(existing, resubscribe: true, ct);
            // Never return the confirm token — the email link is the only proof of ownership.
            return Ok(new { status = "pending_confirmation" });
        }

        var sub = new NewsletterSubscription
        {
            Email = email,
            UserId = _auth.Current.IsAuthenticated ? _auth.Current.UserId : null,
            Confirmed = false,
            ConfirmToken = NewToken(),
            UnsubscribeToken = NewToken(),
            CreatedAt = DateTime.UtcNow,
        };
        _db.NewsletterSubscriptions.Add(sub);
        await _db.SaveChangesAsync(ct);
        await EmitSubscribedAsync(sub, resubscribe: false, ct);
        // Never return the confirm token — the email link is the only proof of ownership.
        return Ok(new { status = "pending_confirmation" });
    }

    /// <summary>Confirm subscription via token (public — link from email).</summary>
    [HttpGet("confirm")]
    [AllowAnonymous]
    public async Task<IActionResult> Confirm([FromQuery] string token, CancellationToken ct)
    {
        var sub = await _db.NewsletterSubscriptions
            .FirstOrDefaultAsync(s => s.ConfirmToken == token && s.UnsubscribedAt == null, ct);
        if (sub is null) return NotFound();
        sub.Confirmed = true;
        sub.ConfirmToken = null;
        await _db.SaveChangesAsync(ct);
        var (uid, utype) = ActorFor(sub.UserId);
        await _outbox.EmitAsync(uid, utype, "blog.newsletter.confirmed", "blog.newsletter.confirmed",
            new
            {
                email = sub.Email,
                subscriptionId = sub.Id,
                unsubscribeToken = sub.UnsubscribeToken,
            }, ct: ct);
        await _db.SaveChangesAsync(ct);
        return Ok(new { status = "confirmed" });
    }

    /// <summary>Unsubscribe via unsubscribe token (email link) or authenticated
    /// email match. The unsubscribe token survives confirmation — required for
    /// CAN-SPAM/GDPR-compliant campaign emails.</summary>
    [HttpPost("unsubscribe")]
    [AllowAnonymous]
    public async Task<IActionResult> Unsubscribe([FromBody] UnsubscribeRequest request, CancellationToken ct)
    {
        NewsletterSubscription? sub = null;
        if (!string.IsNullOrWhiteSpace(request.Token))
        {
            // Accept either the confirm token (pre-confirmation) or the
            // long-lived unsubscribe token (post-confirmation campaign links).
            sub = await _db.NewsletterSubscriptions
                .FirstOrDefaultAsync(s =>
                    (s.ConfirmToken == request.Token || s.UnsubscribeToken == request.Token)
                    && s.UnsubscribedAt == null, ct);
        }
        else if (_auth.Current.IsAuthenticated && !string.IsNullOrWhiteSpace(request.Email))
        {
            var email = request.Email.Trim().ToLowerInvariant();
            sub = await _db.NewsletterSubscriptions
                .FirstOrDefaultAsync(s => s.Email == email && s.UserId == _auth.Current.UserId && s.UnsubscribedAt == null, ct);
        }
        if (sub is null) return NotFound();
        sub.UnsubscribedAt = DateTime.UtcNow;
        sub.ConfirmToken = null;
        await _db.SaveChangesAsync(ct);
        var (uid, utype) = ActorFor(sub.UserId);
        await _outbox.EmitAsync(uid, utype, "blog.newsletter.unsubscribed", "blog.newsletter.unsubscribed",
            new { email = sub.Email, subscriptionId = sub.Id }, ct: ct);
        await _db.SaveChangesAsync(ct);
        return Ok(new { status = "unsubscribed" });
    }

    /// <summary>One-click unsubscribe via GET link — the RFC 8058
    /// List-Unsubscribe target used by mail clients (Gmail/Yahoo bulk-sender
    /// requirement). Accepts the long-lived unsubscribe token only.</summary>
    [HttpGet("unsubscribe")]
    [AllowAnonymous]
    public async Task<IActionResult> UnsubscribeOneClick([FromQuery] string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token))
            return BadRequest(new { error = "token required" });

        var sub = await _db.NewsletterSubscriptions
            .FirstOrDefaultAsync(s => s.UnsubscribeToken == token && s.UnsubscribedAt == null, ct);
        if (sub is null) return NotFound();
        sub.UnsubscribedAt = DateTime.UtcNow;
        sub.ConfirmToken = null;
        await _db.SaveChangesAsync(ct);
        var (uid, utype) = ActorFor(sub.UserId);
        await _outbox.EmitAsync(uid, utype, "blog.newsletter.unsubscribed", "blog.newsletter.unsubscribed",
            new { email = sub.Email, subscriptionId = sub.Id, oneClick = true }, ct: ct);
        await _db.SaveChangesAsync(ct);
        return Ok(new { status = "unsubscribed" });
    }

    // ---------- admin management ----------

    /// <summary>Admin: paginated subscriber list. Filters: status=all|pending|confirmed|unsubscribed.</summary>
    [HttpGet("subscribers")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> ListSubscribers(
        [FromQuery] string status = "all",
        [FromQuery] string? q = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = _db.NewsletterSubscriptions.AsNoTracking().AsQueryable();
        query = status switch
        {
            "pending" => query.Where(s => !s.Confirmed && s.UnsubscribedAt == null),
            "confirmed" => query.Where(s => s.Confirmed && s.UnsubscribedAt == null),
            "unsubscribed" => query.Where(s => s.UnsubscribedAt != null),
            _ => query,
        };
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = $"%{q.Trim().ToLowerInvariant()}%";
            query = query.Where(s => EF.Functions.ILike(s.Email, term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new
            {
                s.Id,
                s.Email,
                s.UserId,
                s.Confirmed,
                s.CreatedAt,
                s.UnsubscribedAt,
            })
            .ToListAsync(ct);

        return Ok(new { items, total, page, pageSize });
    }

    /// <summary>Admin: subscriber counts by state.</summary>
    [HttpGet("stats")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Stats(CancellationToken ct)
    {
        var total = await _db.NewsletterSubscriptions.CountAsync(ct);
        var confirmed = await _db.NewsletterSubscriptions.CountAsync(s => s.Confirmed && s.UnsubscribedAt == null, ct);
        var pending = await _db.NewsletterSubscriptions.CountAsync(s => !s.Confirmed && s.UnsubscribedAt == null, ct);
        var unsubscribed = await _db.NewsletterSubscriptions.CountAsync(s => s.UnsubscribedAt != null, ct);
        var last7d = await _db.NewsletterSubscriptions.CountAsync(s => s.CreatedAt >= DateTime.UtcNow.AddDays(-7), ct);
        return Ok(new { total, confirmed, pending, unsubscribed, newLast7Days = last7d });
    }

    /// <summary>Admin: delete a subscriber record entirely (GDPR erasure).</summary>
    [HttpDelete("subscribers/{id:guid}")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSubscriber(Guid id, CancellationToken ct)
    {
        var sub = await _db.NewsletterSubscriptions.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (sub is null) return NotFound();
        _db.NewsletterSubscriptions.Remove(sub);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Admin: force-unsubscribe a subscriber by id.</summary>
    [HttpPost("subscribers/{id:guid}/unsubscribe")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ForceUnsubscribe(Guid id, CancellationToken ct)
    {
        var sub = await _db.NewsletterSubscriptions
            .FirstOrDefaultAsync(s => s.Id == id && s.UnsubscribedAt == null, ct);
        if (sub is null) return NotFound();
        sub.UnsubscribedAt = DateTime.UtcNow;
        sub.ConfirmToken = null;
        await _db.SaveChangesAsync(ct);
        var (uid, utype) = ActorFor(sub.UserId);
        await _outbox.EmitAsync(uid, utype, "blog.newsletter.unsubscribed", "blog.newsletter.unsubscribed",
            new { email = sub.Email, subscriptionId = sub.Id, forcedByAdmin = true }, ct: ct);
        await _db.SaveChangesAsync(ct);
        return Ok(new { status = "unsubscribed" });
    }

    /// <summary>Admin: resubscribe a previously unsubscribed address (reactivates
    /// the row and re-sends confirmation).</summary>
    [HttpPost("subscribers/{id:guid}/resubscribe")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resubscribe(Guid id, CancellationToken ct)
    {
        var sub = await _db.NewsletterSubscriptions.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (sub is null) return NotFound();
        sub.UnsubscribedAt = null;
        sub.Confirmed = false;
        sub.ConfirmToken = NewToken();
        sub.UnsubscribeToken ??= NewToken();
        await _db.SaveChangesAsync(ct);
        await EmitSubscribedAsync(sub, resubscribe: true, ct);
        return Ok(new { status = "pending_confirmation" });
    }

    // ---------- service-to-service export (notification-service campaign fan-out) ----------

    /// <summary>Internal: confirmed subscriber export for campaign fan-out.
    /// Auth: X-Api-Key bound to notification-service (or legacy shared key).</summary>
    [HttpGet("internal/subscribers")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ExportSubscribers(
        [FromQuery] bool confirmedOnly = true,
        [FromQuery] int limit = 500,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        var legacyKey = Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY")
            ?? _configuration["InterService:ApiKey"];
        if (!Request.Headers.TryGetValue("X-Api-Key", out var extracted)
            || !InterServiceAuth.TryAuthenticate(extracted.ToString(), legacyKey, out var identity))
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }
        // Only the bound notification-service consumer may export subscriber PII.
        // The legacy shared key (empty identity) is no longer accepted.
        if (identity != "notification-service")
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Forbidden consumer" });
        }

        limit = Math.Clamp(limit, 1, 1000);
        offset = Math.Max(0, offset);

        var query = _db.NewsletterSubscriptions.AsNoTracking().AsQueryable();
        if (confirmedOnly)
        {
            query = query.Where(s => s.Confirmed && s.UnsubscribedAt == null);
        }
        else
        {
            query = query.Where(s => s.UnsubscribedAt == null);
        }

        var items = await query
            .OrderBy(s => s.Id)
            .Skip(offset)
            .Take(limit)
            .Select(s => new { s.Email, s.UnsubscribeToken })
            .ToListAsync(ct);

        return Ok(new { subscribers = items, count = items.Count, offset, limit });
    }
}

public sealed record SubscribeRequest(string? Email);
public sealed record UnsubscribeRequest(string? Email, string? Token);
public sealed record CampaignRequest(string? Subject, string? BodyMarkdown, Guid? PostId);
