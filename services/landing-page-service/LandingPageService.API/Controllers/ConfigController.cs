// filepath: LandingPageService.API/Controllers/ConfigController.cs
// layer:    API / Controllers
// purpose:  Landing page configuration endpoints with real database persistence

using System.Text.Json;
using LandingPageService.API.DTOs;
using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LandingPageService.API.Controllers;

/// <summary>
/// Landing page configuration endpoints.
/// GET is public, PUT requires Admin JWT.
/// </summary>
[ApiController]
[Route("api/v1/config")]
[Produces("application/json")]
public sealed class ConfigController : ControllerBase
{
    private readonly IConfigRepository _configRepository;
    private readonly ILogger<ConfigController> _logger;

    /// <summary>Creates the config controller.</summary>
    /// <param name="configRepository">The config repository.</param>
    /// <param name="logger">The logger.</param>
    public ConfigController(IConfigRepository configRepository, ILogger<ConfigController> logger)
    {
        _configRepository = configRepository;
        _logger = logger;
    }

    /// <summary>
    /// GET /api/v1/config - returns all site configurations.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var configs = await _configRepository.GetActiveAsync(ct);
        var result = configs.Select(c => new SiteConfigDto
        {
            Id = c.Id,
            ConfigKey = c.ConfigKey,
            ConfigValue = JsonSerializer.Deserialize<object>(c.ConfigValue) ?? new(),
            Description = c.Description,
            IsActive = c.IsActive,
            CreatedAt = c.CreatedAt,
            UpdatedAt = c.UpdatedAt
        });

        return Ok(result);
    }

    /// <summary>
    /// GET /api/v1/config/{key} - returns a specific configuration by key.
    /// </summary>
    [HttpGet("{key}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByKey(string key, CancellationToken ct)
    {
        var config = await _configRepository.GetByKeyAsync(key, ct);
        if (config == null)
        {
            return NotFound(new { error = "Configuration not found" });
        }

        return Ok(new SiteConfigDto
        {
            Id = config.Id,
            ConfigKey = config.ConfigKey,
            ConfigValue = JsonSerializer.Deserialize<object>(config.ConfigValue) ?? new(),
            Description = config.Description,
            IsActive = config.IsActive,
            CreatedAt = config.CreatedAt,
            UpdatedAt = config.UpdatedAt
        });
    }

    /// <summary>
    /// GET /api/v1/config/theme - returns theme configuration.
    /// </summary>
    [HttpGet("theme")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTheme(CancellationToken ct)
    {
        var config = await _configRepository.GetByKeyAsync("theme", ct);
        if (config == null)
        {
            // Return default theme if not configured
            return Ok(new ThemeConfigDto());
        }

        var theme = JsonSerializer.Deserialize<ThemeConfigDto>(config.ConfigValue);
        return Ok(theme ?? new ThemeConfigDto());
    }

    /// <summary>
    /// GET /api/v1/config/seo - returns SEO configuration.
    /// </summary>
    [HttpGet("seo")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSeo(CancellationToken ct)
    {
        var config = await _configRepository.GetByKeyAsync("seo", ct);
        if (config == null)
        {
            // Return default SEO if not configured
            return Ok(new SeoConfigDto());
        }

        var seo = JsonSerializer.Deserialize<SeoConfigDto>(config.ConfigValue);
        return Ok(seo ?? new SeoConfigDto());
    }

    /// <summary>
    /// GET /api/v1/config/social - returns social links configuration.
    /// </summary>
    [HttpGet("social")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSocial(CancellationToken ct)
    {
        var config = await _configRepository.GetByKeyAsync("social", ct);
        if (config == null)
        {
            // Return default social if not configured
            return Ok(new SocialConfigDto());
        }

        var social = JsonSerializer.Deserialize<SocialConfigDto>(config.ConfigValue);
        return Ok(social ?? new SocialConfigDto());
    }

    /// <summary>
    /// PUT /api/v1/config/{key} - updates a specific configuration (Admin only).
    /// </summary>
    [HttpPut("{key}")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Update(string key, [FromBody] object configValue, CancellationToken ct)
    {
        if (configValue == null)
        {
            return BadRequest(new { error = "Config value cannot be null" });
        }

        var existing = await _configRepository.GetByKeyAsync(key, ct);
        var configJson = JsonSerializer.Serialize(configValue);

        if (existing == null)
        {
            var newConfig = new SiteConfig
            {
                ConfigKey = key,
                ConfigValue = configJson,
                IsActive = true,
                UpdatedBy = GetUserId()
            };
            await _configRepository.CreateAsync(newConfig, ct);
            _logger.LogInformation("Config {ConfigKey} created by admin {UserId}", key, User.Identity?.Name);
        }
        else
        {
            existing.ConfigValue = configJson;
            existing.UpdatedBy = GetUserId();
            await _configRepository.UpdateAsync(existing, ct);
            _logger.LogInformation("Config {ConfigKey} updated by admin {UserId}", key, User.Identity?.Name);
        }

        return Ok(new { message = $"Config {key} updated successfully", timestamp = DateTime.UtcNow });
    }

    /// <summary>
    /// PUT /api/v1/config - updates multiple configurations (Admin only).
    /// </summary>
    [HttpPut]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateAll([FromBody] Dictionary<string, object> configs, CancellationToken ct)
    {
        if (configs == null || configs.Count == 0)
        {
            return BadRequest(new { error = "Configs cannot be null or empty" });
        }

        foreach (var kvp in configs)
        {
            var existing = await _configRepository.GetByKeyAsync(kvp.Key, ct);
            var configJson = JsonSerializer.Serialize(kvp.Value);

            if (existing == null)
            {
                var newConfig = new SiteConfig
                {
                    ConfigKey = kvp.Key,
                    ConfigValue = configJson,
                    IsActive = true,
                    UpdatedBy = GetUserId()
                };
                await _configRepository.CreateAsync(newConfig, ct);
            }
            else
            {
                existing.ConfigValue = configJson;
                existing.UpdatedBy = GetUserId();
                await _configRepository.UpdateAsync(existing, ct);
            }
        }

        _logger.LogInformation("Multiple configs updated by admin {UserId}", User.Identity?.Name);
        return Ok(new { message = "Configs updated successfully", timestamp = DateTime.UtcNow });
    }

    private Guid? GetUserId()
    {
        var userIdClaim = User.FindFirst("sub")?.Value ?? User.FindFirst("userId")?.Value;
        if (Guid.TryParse(userIdClaim, out var userId))
        {
            return userId;
        }
        return null;
    }
}
