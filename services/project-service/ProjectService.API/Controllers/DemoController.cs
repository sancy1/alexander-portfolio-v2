// File: ProjectService.API/Controllers/DemoController.cs
// Purpose: Interactive demo endpoints — session lifecycle + proxied queries.
//          Public (anonymous visitors can try demos); rate-limited + SSRF-guarded.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectService.API.DTOs;
using ProjectService.Application.Interfaces;

namespace ProjectService.API.Controllers;

[ApiController]
[Route("api/v1/projects/{slug}/demo")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class DemoController : ControllerBase
{
    private readonly IDemoService _demo;

    public DemoController(IDemoService demo) => _demo = demo;

    /// <summary>
    /// POST /api/v1/projects/{slug}/demo/session — create a demo session.
    /// Returns the demo type + resolved target so the frontend can render
    /// embed/iframe/mock UIs or prepare for proxy_chat queries.
    /// </summary>
    [HttpPost("session")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateSession(string slug, [FromBody] DemoSessionRequest req, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var ua = Request.Headers.UserAgent.ToString();
        var result = await _demo.CreateSessionAsync(slug, req.VisitorId, req.CaptchaToken, ip, ua, ct);
        if (!result.Success)
            return result.Error switch
            {
                "project_not_found" => NotFound(new { error = result.Error }),
                "rate_limited" => StatusCode(StatusCodes.Status429TooManyRequests, new { error = result.Error }),
                _ => BadRequest(new { error = result.Error }),
            };
        return Ok(new
        {
            sessionId = result.SessionId,
            demoType = result.DemoType,
            targetUrl = result.TargetUrl,
        });
    }

    /// <summary>
    /// POST /api/v1/projects/{slug}/demo/query — execute a demo query.
    /// Only proxy_chat and mock demo types accept queries; embed/iframe are
    /// client-rendered and return demo_not_queryable.
    /// </summary>
    [HttpPost("query")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Query(string slug, [FromBody] DemoQueryRequest req, CancellationToken ct)
    {
        var result = await _demo.ExecuteQueryAsync(slug, req.SessionId, req.VisitorId, req.Query, ct);
        if (!result.Success)
            return result.Error switch
            {
                "project_not_found" or "session_not_found" => NotFound(new { error = result.Error }),
                "rate_limited" => StatusCode(StatusCodes.Status429TooManyRequests, new { error = result.Error }),
                _ => BadRequest(new { error = result.Error }),
            };
        return Ok(new { reply = result.Reply, citations = result.Citations, fallback = result.Fallback, statusCode = result.StatusCode });
    }

    /// <summary>POST /api/v1/projects/{slug}/demo/close — close a demo session.</summary>
    [HttpPost("close")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Close(string slug, [FromBody] DemoCloseRequest req, CancellationToken ct)
    {
        var closed = await _demo.CloseSessionAsync(req.SessionId, req.VisitorId, ct);
        return Ok(new { closed });
    }
}
