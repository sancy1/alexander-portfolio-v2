// File: ActivityService.API/Controllers/HealthController.cs
// Purpose: Liveness and readiness endpoints for activity-service.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using ActivityService.Infrastructure.Persistence;

namespace ActivityService.API.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public sealed class HealthController : ControllerBase
{
    private readonly AppDbContext _dbContext;
    private readonly IDistributedCache _cache;
    private readonly IConfiguration _configuration;
    private readonly ILogger<HealthController> _logger;

    public HealthController(
        AppDbContext dbContext,
        IDistributedCache cache,
        IConfiguration configuration,
        ILogger<HealthController> logger)
    {
        _dbContext = dbContext;
        _cache = cache;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new
        {
            status = "healthy",
            service = _configuration["Service:Name"] ?? "ActivityService",
            version = _configuration["Service:Version"] ?? "1.0.0",
            timestamp = DateTime.UtcNow
        });
    }

    [HttpGet("ping")]
    public IActionResult Ping()
    {
        return Ok(new { message = "pong", timestamp = DateTime.UtcNow });
    }

    [HttpGet("dependencies")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Dependencies(CancellationToken ct)
    {
        var db = await CheckDatabaseAsync(ct);
        var redis = await CheckRedisAsync(ct);
        var overall = db.Ok && redis.Ok ? "healthy" : "degraded";

        return Ok(new
        {
            status = overall,
            database = db,
            redis = redis,
            timestamp = DateTime.UtcNow
        });
    }

    [HttpGet("db")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> CheckDatabase(CancellationToken ct)
    {
        var result = await CheckDatabaseAsync(ct);
        return result.Ok ? Ok(result) : StatusCode(503, result);
    }

    [HttpGet("redis")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> CheckRedis(CancellationToken ct)
    {
        var result = await CheckRedisAsync(ct);
        return result.Ok ? Ok(result) : StatusCode(503, result);
    }

    public sealed record HealthCheckResult(bool Ok, string Probe, string? Error = null, string? Provider = null);

    private async Task<HealthCheckResult> CheckDatabaseAsync(CancellationToken ct)
    {
        try
        {
            var canConnect = await _dbContext.Database.CanConnectAsync(ct);
            if (!canConnect)
            {
                return new HealthCheckResult(false, "CanConnectAsync", Error: "Database unreachable");
            }

            await _dbContext.Database.ExecuteSqlRawAsync("SELECT 1", ct);
            return new HealthCheckResult(true, "SELECT 1", Provider: _dbContext.Database.ProviderName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database health check failed");
            return new HealthCheckResult(false, "SELECT 1", Error: "Database check failed");
        }
    }

    private async Task<HealthCheckResult> CheckRedisAsync(CancellationToken ct)
    {
        try
        {
            var key = $"health:ping:{Guid.NewGuid():N}";
            await _cache.SetStringAsync(
                key, "pong",
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10) },
                ct);

            var value = await _cache.GetStringAsync(key, ct);
            await _cache.RemoveAsync(key, ct);

            return new HealthCheckResult(value == "pong", "SET/GET/REMOVE");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Redis health check failed");
            return new HealthCheckResult(false, "SET/GET/REMOVE", Error: "Redis check failed");
        }
    }
}
