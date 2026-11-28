// File: AuthService.API/Controllers/AdminEventRouteController.cs
// Purpose: Admin API for managing event routes
// Layer: API

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using AuthService.Application.Interfaces.Persistence;
using AuthService.Application.Interfaces.Services;
using AuthService.Domain.Entities;

namespace AuthService.API.Controllers;

[ApiController]
[Route("api/v1/admin/routes")]
[Authorize(Roles = "Admin,SuperAdmin")]
public class AdminEventRouteController : ControllerBase
{
    private readonly IEventRouteRepository _routeRepository;
    private readonly IEventDispatcher _eventDispatcher;
    private readonly ILogger<AdminEventRouteController> _logger;

    public AdminEventRouteController(
        IEventRouteRepository routeRepository,
        IEventDispatcher eventDispatcher,
        ILogger<AdminEventRouteController> logger)
    {
        _routeRepository = routeRepository;
        _eventDispatcher = eventDispatcher;
        _logger = logger;
    }

    /// <summary>
    /// Get all event routes (filter by event type optional)
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllRoutes([FromQuery] string? eventType = null, CancellationToken cancellationToken = default)
    {
        var routes = string.IsNullOrEmpty(eventType)
            ? await _routeRepository.GetAllRoutesAsync(onlyActive: false, cancellationToken)
            : await _routeRepository.GetRoutesForEventAsync(eventType, onlyActive: false, cancellationToken);

        return Ok(new
        {
            routes,
            count = routes.Count
        });
    }

    /// <summary>
    /// Get routes for a specific event type
    /// </summary>
    [HttpGet("{eventType}")]
    public async Task<IActionResult> GetRoutesForEvent(string eventType, CancellationToken cancellationToken = default)
    {
        var routes = await _routeRepository.GetRoutesForEventAsync(eventType, onlyActive: false, cancellationToken);
        var targetServices = await _routeRepository.GetTargetServicesForEventAsync(eventType, cancellationToken);

        return Ok(new
        {
            eventType,
            routes,
            targetServices
        });
    }

    /// <summary>
    /// Add a new route
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> AddRoute([FromBody] CreateRouteRequest request, CancellationToken cancellationToken = default)
    {
        if (!await IsAllowedEndpoint(request.TargetEndpoint))
        {
            return BadRequest(new { error = "TargetEndpoint must be a valid http/https URL and cannot point to internal or private addresses" });
        }

        if (await _routeRepository.ExistsAsync(request.EventType, request.TargetService, cancellationToken))
        {
            return Conflict(new
            {
                error = "Route already exists",
                eventType = request.EventType,
                targetService = request.TargetService
            });
        }

        var route = new EventRoute
        {
            EventType = request.EventType,
            TargetService = request.TargetService,
            TargetEndpoint = request.TargetEndpoint,
            HttpMethod = request.HttpMethod ?? "POST",
            Headers = System.Text.Json.JsonSerializer.Serialize(request.Headers ?? new Dictionary<string, string>()),
            RetryCount = request.RetryCount ?? 3,
            TimeoutSeconds = request.TimeoutSeconds ?? 30,
            IsActive = request.IsActive ?? true,
            Priority = request.Priority ?? 0,
            CreatedBy = User.Identity?.Name ?? "admin"
        };

        await _routeRepository.AddAsync(route, cancellationToken);
        await _eventDispatcher.RefreshRoutesAsync(cancellationToken);

        return CreatedAtAction(nameof(GetRoutesForEvent), new { eventType = route.EventType }, new
        {
            message = "Route created successfully",
            route
        });
    }

    /// <summary>
    /// Update an existing route
    /// </summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateRoute(Guid id, [FromBody] UpdateRouteRequest request, CancellationToken cancellationToken = default)
    {
        var route = await _routeRepository.GetRouteByIdAsync(id, cancellationToken);
        if (route == null)
        {
            return NotFound(new { error = "Route not found", id });
        }

        // Update only provided fields
        if (!string.IsNullOrEmpty(request.TargetEndpoint))
        {
            if (!await IsAllowedEndpoint(request.TargetEndpoint))
            {
                return BadRequest(new { error = "TargetEndpoint must be a valid http/https URL and cannot point to internal or private addresses" });
            }
            route.TargetEndpoint = request.TargetEndpoint;
        }

        if (!string.IsNullOrEmpty(request.HttpMethod))
            route.HttpMethod = request.HttpMethod;

        if (request.Headers != null)
            route.Headers = System.Text.Json.JsonSerializer.Serialize(request.Headers);

        if (request.RetryCount.HasValue)
            route.RetryCount = request.RetryCount.Value;

        if (request.TimeoutSeconds.HasValue)
            route.TimeoutSeconds = request.TimeoutSeconds.Value;

        if (request.IsActive.HasValue)
            route.IsActive = request.IsActive.Value;

        if (request.Priority.HasValue)
            route.Priority = request.Priority.Value;

        await _routeRepository.UpdateAsync(route, cancellationToken);
        await _eventDispatcher.RefreshRoutesAsync(cancellationToken);

        return Ok(new
        {
            message = "Route updated successfully",
            route
        });
    }

    /// <summary>
    /// Delete (deactivate) a route
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteRoute(Guid id, CancellationToken cancellationToken = default)
    {
        var route = await _routeRepository.GetRouteByIdAsync(id, cancellationToken);
        if (route == null)
        {
            return NotFound(new { error = "Route not found", id });
        }

        await _routeRepository.DeleteAsync(id, cancellationToken);
        await _eventDispatcher.RefreshRoutesAsync(cancellationToken);

        return Ok(new
        {
            message = "Route deactivated successfully",
            id
        });
    }

    /// <summary>
    /// Refresh route cache
    /// </summary>
    [HttpPost("refresh-cache")]
    public async Task<IActionResult> RefreshCache(CancellationToken cancellationToken = default)
    {
        await _eventDispatcher.RefreshRoutesAsync(cancellationToken);
        return Ok(new { message = "Route cache refreshed" });
    }

    /// <summary>
    /// Get route statistics
    /// </summary>
    [HttpGet("stats")]
    public async Task<IActionResult> GetStats(CancellationToken cancellationToken = default)
    {
        var allRoutes = await _routeRepository.GetAllRoutesAsync(onlyActive: false, cancellationToken);
        var activeRoutes = allRoutes.Where(r => r.IsActive).ToList();

        var eventTypes = allRoutes
            .GroupBy(r => r.EventType)
            .Select(g => new
            {
                eventType = g.Key,
                count = g.Count(),
                activeCount = g.Count(r => r.IsActive)
            })
            .ToList();

        var targetServices = allRoutes
            .GroupBy(r => r.TargetService)
            .Select(g => new
            {
                targetService = g.Key,
                count = g.Count(),
                activeCount = g.Count(r => r.IsActive)
            })
            .ToList();

        return Ok(new
        {
            totalRoutes = allRoutes.Count,
            activeRoutes = activeRoutes.Count,
            totalEventTypes = eventTypes.Count,
            totalTargetServices = targetServices.Count,
            eventTypeBreakdown = eventTypes,
            targetServiceBreakdown = targetServices
        });
    }

    /// <summary>
    /// Validates that a route target is a public http/https endpoint and does not
    /// resolve to localhost or private/internal IP ranges (SSRF protection).
    /// </summary>
    private static async Task<bool> IsAllowedEndpoint(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return false;
        }

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        var host = uri.Host;
        if (string.IsNullOrEmpty(host))
        {
            return false;
        }

        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Resolve DNS and reject if ANY resolved address is private/loopback —
        // blocks DNS-rebinding and public-hostnames-pointing-internal SSRF.
        System.Net.IPAddress[] addresses;
        try
        {
            addresses = await System.Net.Dns.GetHostAddressesAsync(host);
        }
        catch
        {
            return false; // unresolvable host cannot be a valid route target
        }

        if (addresses.Length == 0)
        {
            return false;
        }

        foreach (var ip in addresses)
        {
            if (IsPrivateOrReserved(ip))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsPrivateOrReserved(System.Net.IPAddress ip)
    {
        if (System.Net.IPAddress.IsLoopback(ip))
        {
            return true;
        }

        var bytes = ip.GetAddressBytes();
        // IPv4 private/reserved ranges
        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            if (bytes[0] == 10) return true;
            if (bytes[0] == 127) return true;
            if (bytes[0] == 0) return true;
            if (bytes[0] == 169 && bytes[1] == 254) return true; // link-local
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return true;
            if (bytes[0] == 192 && bytes[1] == 168) return true;
            if (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127) return true; // CGNAT
        }
        else if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast) return true;
            if (bytes[0] == 0xFC || bytes[0] == 0xFD) return true; // ULA fc00::/7
        }

        return false;
    }
}

// Request DTOs
public class CreateRouteRequest
{
    [Required]
    public string EventType { get; set; } = string.Empty;

    [Required]
    public string TargetService { get; set; } = string.Empty;

    [Required]
    public string TargetEndpoint { get; set; } = string.Empty;

    public string? HttpMethod { get; set; }
    public Dictionary<string, string>? Headers { get; set; }
    public int? RetryCount { get; set; }
    public int? TimeoutSeconds { get; set; }
    public bool? IsActive { get; set; }
    public int? Priority { get; set; }
}

public class UpdateRouteRequest
{
    public string? TargetEndpoint { get; set; }
    public string? HttpMethod { get; set; }
    public Dictionary<string, string>? Headers { get; set; }
    public int? RetryCount { get; set; }
    public int? TimeoutSeconds { get; set; }
    public bool? IsActive { get; set; }
    public int? Priority { get; set; }
}