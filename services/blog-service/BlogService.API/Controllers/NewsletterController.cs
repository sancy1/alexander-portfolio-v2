// File: BlogService.API/Controllers/NewsletterController.cs
// layer:    API / Controllers
// purpose:  Newsletter subscribe/confirm/unsubscribe (S21). Public subscribe,
//           token-gated confirm, authenticated status.

using System.Security.Cryptography;
using BlogService.Application.Interfaces;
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

    public NewsletterController(IAuthContext auth, AppDbContext db)
    {
        _auth = auth;
        _db = db;
    }

    /// <summary>Subscribe an email (public). Returns confirm token for the caller
    /// to deliver via email — actual send is notification-service's job (S27).</summary>
    [HttpPost("subscribe")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Subscribe([FromBody] SubscribeRequest request, CancellationToken ct)
    {
        var email = request.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@') || email.Length > 320)
            return BadRequest(new { error = "invalid email" });

        var existing = await _db.NewsletterSubscriptions
            .FirstOrDefaultAsync(s => s.Email == email && s.UnsubscribedAt == null, ct);
        if (existing is not null)
        {
            // Resubscribe: refresh token, keep confirmed state
            existing.ConfirmToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            existing.UserId = _auth.Current.IsAuthenticated ? _auth.Current.UserId : existing.UserId;
            await _db.SaveChangesAsync(ct);
            return Ok(new { status = "pending_confirmation", confirmToken = existing.ConfirmToken });
        }

        var sub = new NewsletterSubscription
        {
            Email = email,
            UserId = _auth.Current.IsAuthenticated ? _auth.Current.UserId : null,
            Confirmed = false,
            ConfirmToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)),
            CreatedAt = DateTime.UtcNow,
        };
        _db.NewsletterSubscriptions.Add(sub);
        await _db.SaveChangesAsync(ct);
        return Ok(new { status = "pending_confirmation", confirmToken = sub.ConfirmToken });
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
        return Ok(new { status = "confirmed" });
    }

    /// <summary>Unsubscribe by token or authenticated email match.</summary>
    [HttpPost("unsubscribe")]
    [AllowAnonymous]
    public async Task<IActionResult> Unsubscribe([FromBody] UnsubscribeRequest request, CancellationToken ct)
    {
        NewsletterSubscription? sub = null;
        if (!string.IsNullOrWhiteSpace(request.Token))
        {
            sub = await _db.NewsletterSubscriptions
                .FirstOrDefaultAsync(s => s.ConfirmToken == request.Token && s.UnsubscribedAt == null, ct);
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
        return Ok(new { status = "unsubscribed" });
    }
}

public sealed record SubscribeRequest(string? Email);
public sealed record UnsubscribeRequest(string? Email, string? Token);
