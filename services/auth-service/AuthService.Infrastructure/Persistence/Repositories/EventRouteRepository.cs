// // File: AuthService.Infrastructure/Persistence/Repositories/EventRouteRepository.cs
// // Purpose: Repository implementation for event routing
// // Layer: Infrastructure

// using Microsoft.EntityFrameworkCore;
// using Microsoft.Extensions.Caching.Memory;
// using Microsoft.Extensions.Logging;
// using AuthService.Application.Interfaces.Persistence;
// using AuthService.Domain.Entities;
// using System;
// using System.Collections.Generic;
// using System.Linq;
// using System.Threading;
// using System.Threading.Tasks;

// namespace AuthService.Infrastructure.Persistence.Repositories;

// public class EventRouteRepository : IEventRouteRepository
// {
//     private readonly AppDbContext _context;
//     private readonly IMemoryCache _cache;
//     private readonly ILogger<EventRouteRepository> _logger;
    
//     private const string CACHE_KEY = "EventRoutes_Cache";
//     private readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(5);

//     public EventRouteRepository(
//         AppDbContext context,
//         IMemoryCache cache,
//         ILogger<EventRouteRepository> logger)
//     {
//         _context = context;
//         _cache = cache;
//         _logger = logger;
//     }

//     public async Task<IReadOnlyList<EventRoute>> GetRoutesForEventAsync(
//         string eventType, 
//         bool onlyActive = true, 
//         CancellationToken cancellationToken = default)
//     {
//         try
//         {
//             // Try cache first
//             if (_cache.TryGetValue(CACHE_KEY, out Dictionary<string, List<EventRoute>>? routeCache) && routeCache != null)
//             {
//                 if (routeCache.TryGetValue(eventType, out var cachedRoutes))
//                 {
//                     _logger.LogDebug("Cache hit for event type: {EventType}", eventType);
//                     var filteredCached = onlyActive 
//                         ? cachedRoutes.Where(r => r.IsActive).OrderBy(r => r.Priority).ToList()
//                         : cachedRoutes.OrderBy(r => r.Priority).ToList();

//                     return filteredCached.AsReadOnly();
//                 }
//             }

//             // Cache miss - query database for all routes for this event type
//             var allRoutesForEvent = await _context.EventRoutes
//                 .AsNoTracking()
//                 .Where(r => r.EventType == eventType)
//                 .OrderBy(r => r.Priority)
//                 .ToListAsync(cancellationToken);

//             // Thread-safe dictionary update (create a copy or initialize)
//             var updatedCache = routeCache != null 
//                 ? new Dictionary<string, List<EventRoute>>(routeCache)
//                 : new Dictionary<string, List<EventRoute>>();

//             updatedCache[eventType] = allRoutesForEvent;
//             _cache.Set(CACHE_KEY, updatedCache, _cacheDuration);

//             _logger.LogDebug("Cache miss for event type: {EventType}, found {Count} routes", 
//                 eventType, allRoutesForEvent.Count);

//             var result = onlyActive 
//                 ? allRoutesForEvent.Where(r => r.IsActive).ToList() 
//                 : allRoutesForEvent;

//             return result.AsReadOnly();
//         }
//         catch (Exception ex)
//         {
//             _logger.LogError(ex, "Error getting routes for event type: {EventType}", eventType);
//             throw;
//         }
//     }

//     public async Task<EventRoute?> GetRouteAsync(
//         string eventType, 
//         string targetService, 
//         CancellationToken cancellationToken = default)
//     {
//         var routes = await GetRoutesForEventAsync(eventType, onlyActive: false, cancellationToken);
//         return routes.FirstOrDefault(r => 
//             r.TargetService.Equals(targetService, StringComparison.OrdinalIgnoreCase));
//     }

//     public async Task<IReadOnlyList<EventRoute>> GetAllRoutesAsync(
//         bool onlyActive = true, 
//         CancellationToken cancellationToken = default)
//     {
//         var query = _context.EventRoutes.AsNoTracking();
        
//         if (onlyActive)
//         {
//             query = query.Where(r => r.IsActive);
//         }

//         var routes = await query
//             .OrderBy(r => r.Priority)
//             .ThenBy(r => r.EventType)
//             .ToListAsync(cancellationToken);

//         return routes.AsReadOnly();
//     }

//     public async Task<IReadOnlyList<string>> GetTargetServicesForEventAsync(
//         string eventType, 
//         CancellationToken cancellationToken = default)
//     {
//         var routes = await GetRoutesForEventAsync(eventType, onlyActive: true, cancellationToken);
//         return routes.Select(r => r.TargetService).Distinct().ToList().AsReadOnly();
//     }

//     public async Task AddAsync(EventRoute route, CancellationToken cancellationToken = default)
//     {
//         route.CreatedAt = DateTime.UtcNow;
//         route.UpdatedAt = DateTime.UtcNow;
        
//         await _context.EventRoutes.AddAsync(route, cancellationToken);
//         await _context.SaveChangesAsync(cancellationToken);
//         await RefreshCacheAsync(cancellationToken);
        
//         _logger.LogInformation("Added route: {EventType} → {TargetService}", 
//             route.EventType, route.TargetService);
//     }

//     public async Task UpdateAsync(EventRoute route, CancellationToken cancellationToken = default)
//     {
//         route.UpdatedAt = DateTime.UtcNow;
//         _context.EventRoutes.Update(route);
//         await _context.SaveChangesAsync(cancellationToken);
//         await RefreshCacheAsync(cancellationToken);
        
//         _logger.LogInformation("Updated route: {EventType} → {TargetService}", 
//             route.EventType, route.TargetService);
//     }

//     public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
//     {
//         var route = await _context.EventRoutes.FindAsync(new object[] { id }, cancellationToken);
//         if (route != null)
//         {
//             // Soft delete by deactivating
//             route.IsActive = false;
//             route.UpdatedAt = DateTime.UtcNow;
//             await _context.SaveChangesAsync(cancellationToken);
//             await RefreshCacheAsync(cancellationToken);
            
//             _logger.LogInformation("Deactivated route: {EventType} → {TargetService}", 
//                 route.EventType, route.TargetService);
//         }
//     }

//     public async Task<bool> ExistsAsync(
//         string eventType, 
//         string targetService, 
//         CancellationToken cancellationToken = default)
//     {
//         return await _context.EventRoutes
//             .AsNoTracking()
//             .AnyAsync(r => r.EventType == eventType && 
//                           r.TargetService == targetService, cancellationToken);
//     }

//     public async Task<int> GetRouteCountAsync(
//         string? eventType = null, 
//         CancellationToken cancellationToken = default)
//     {
//         var query = _context.EventRoutes.AsNoTracking();
        
//         if (!string.IsNullOrEmpty(eventType))
//         {
//             query = query.Where(r => r.EventType == eventType);
//         }

//         return await query.CountAsync(cancellationToken);
//     }

//     public async Task RefreshCacheAsync(CancellationToken cancellationToken = default)
//     {
//         _cache.Remove(CACHE_KEY);
        
//         // Pre-warm cache with all routes
//         var allRoutes = await _context.EventRoutes.AsNoTracking().ToListAsync(cancellationToken);
//         var routeCache = allRoutes
//             .GroupBy(r => r.EventType)
//             .ToDictionary(g => g.Key, g => g.ToList());
        
//         _cache.Set(CACHE_KEY, routeCache, _cacheDuration);
        
//         _logger.LogInformation("Event route cache refreshed with {Count} event types", 
//             routeCache.Count);
//     }
// }






























// // File: AuthService.Infrastructure/Persistence/Repositories/EventRouteRepository.cs
// // Purpose: Repository implementation for event routing
// // Layer: Infrastructure

// using System;
// using System.Collections.Generic;
// using System.Linq;
// using System.Threading;
// using System.Threading.Tasks;
// using Microsoft.EntityFrameworkCore;
// using Microsoft.Extensions.Caching.Memory;
// using Microsoft.Extensions.Logging;
// using AuthService.Application.Interfaces.Persistence;
// using AuthService.Domain.Entities;

// namespace AuthService.Infrastructure.Persistence.Repositories;

// public class EventRouteRepository : IEventRouteRepository
// {
//     private readonly AppDbContext _context;
//     private readonly IMemoryCache _cache;
//     private readonly ILogger<EventRouteRepository> _logger;

//     private const string CACHE_KEY = "EventRoutes_Cache";
//     private readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(5);

//     public EventRouteRepository(
//         AppDbContext context,
//         IMemoryCache cache,
//         ILogger<EventRouteRepository> logger)
//     {
//         _context = context;
//         _cache = cache;
//         _logger = logger;
//     }

//     public async Task<IReadOnlyList<EventRoute>> GetRoutesForEventAsync(
//         string eventType, 
//         bool onlyActive = true, 
//         CancellationToken cancellationToken = default)
//     {
//         try
//         {
//             // Try cache first
//             if (_cache.TryGetValue(CACHE_KEY, out Dictionary<string, List<EventRoute>>? routeCache) && routeCache != null)
//             {
//                 if (routeCache.TryGetValue(eventType, out var cachedRoutes))
//                 {
//                     _logger.LogDebug("Cache hit for event type: {EventType}", eventType);
//                     var filtered = onlyActive
//                         ? cachedRoutes.Where(r => r.IsActive).OrderBy(r => r.Priority).ToList()
//                         : cachedRoutes.OrderBy(r => r.Priority).ToList();

//                     return filtered.AsReadOnly();
//                 }
//             }

//             // Cache miss - query database
//             var query = _context.EventRoutes
//                 .AsNoTracking()
//                 .Where(r => r.EventType == eventType);

//             if (onlyActive)
//             {
//                 query = query.Where(r => r.IsActive);
//             }

//             var routes = await query
//                 .OrderBy(r => r.Priority)
//                 .ToListAsync(cancellationToken);

//             // Fetch all for this event type to warm/update the cache dictionary safely
//             var allRoutesForEvent = await _context.EventRoutes
//                 .AsNoTracking()
//                 .Where(r => r.EventType == eventType)
//                 .ToListAsync(cancellationToken);

//             var updatedCache = routeCache != null
//                 ? new Dictionary<string, List<EventRoute>>(routeCache)
//                 : new Dictionary<string, List<EventRoute>>();

//             updatedCache[eventType] = allRoutesForEvent;
//             _cache.Set(CACHE_KEY, updatedCache, _cacheDuration);

//             return routes.AsReadOnly();
//         }
//         catch (Exception ex)
//         {
//             _logger.LogError(ex, "Error getting routes for event type: {EventType}", eventType);
//             throw;
//         }
//     }

//     public async Task<EventRoute?> GetRouteAsync(
//         string eventType, 
//         string targetService, 
//         CancellationToken cancellationToken = default)
//     {
//         return await _context.EventRoutes
//             .AsNoTracking()
//             .FirstOrDefaultAsync(r => 
//                 r.EventType == eventType && 
//                 r.TargetService == targetService, 
//                 cancellationToken);
//     }

//     public async Task<EventRoute?> GetRouteByIdAsync(
//         Guid id, 
//         CancellationToken cancellationToken = default)
//     {
//         return await _context.EventRoutes
//             .AsNoTracking()
//             .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
//     }

//     public async Task<IReadOnlyList<EventRoute>> GetAllRoutesAsync(
//         bool onlyActive = true, 
//         CancellationToken cancellationToken = default)
//     {
//         var query = _context.EventRoutes.AsNoTracking();

//         if (onlyActive)
//         {
//             query = query.Where(r => r.IsActive);
//         }

//         var routes = await query
//             .OrderBy(r => r.Priority)
//             .ThenBy(r => r.EventType)
//             .ToListAsync(cancellationToken);

//         return routes.AsReadOnly();
//     }

//     public async Task<IReadOnlyList<string>> GetTargetServicesForEventAsync(
//         string eventType, 
//         CancellationToken cancellationToken = default)
//     {
//         var routes = await GetRoutesForEventAsync(eventType, onlyActive: true, cancellationToken);
//         return routes.Select(r => r.TargetService).Distinct().ToList().AsReadOnly();
//     }

//     public async Task AddAsync(
//         EventRoute route, 
//         CancellationToken cancellationToken = default)
//     {
//         route.CreatedAt = DateTime.UtcNow;
//         route.UpdatedAt = DateTime.UtcNow;

//         await _context.EventRoutes.AddAsync(route, cancellationToken);
//         await _context.SaveChangesAsync(cancellationToken);
//         await RefreshCacheAsync(cancellationToken);

//         _logger.LogInformation("Added route: {EventType} → {TargetService}", 
//             route.EventType, route.TargetService);
//     }

//     public async Task UpdateAsync(
//         EventRoute route, 
//         CancellationToken cancellationToken = default)
//     {
//         route.UpdatedAt = DateTime.UtcNow;
//         _context.EventRoutes.Update(route);
//         await _context.SaveChangesAsync(cancellationToken);
//         await RefreshCacheAsync(cancellationToken);

//         _logger.LogInformation("Updated route: {EventType} → {TargetService}", 
//             route.EventType, route.TargetService);
//     }

//     public async Task DeleteAsync(
//         Guid id, 
//         CancellationToken cancellationToken = default)
//     {
//         var route = await _context.EventRoutes.FindAsync(new object[] { id }, cancellationToken);
//         if (route != null)
//         {
//             // Soft delete by deactivating
//             route.IsActive = false;
//             route.UpdatedAt = DateTime.UtcNow;
//             await _context.SaveChangesAsync(cancellationToken);
//             await RefreshCacheAsync(cancellationToken);

//             _logger.LogInformation("Deactivated route: {EventType} → {TargetService}", 
//                 route.EventType, route.TargetService);
//         }
//     }

//     public async Task<bool> ExistsAsync(
//         string eventType, 
//         string targetService, 
//         CancellationToken cancellationToken = default)
//     {
//         return await _context.EventRoutes
//             .AsNoTracking()
//             .AnyAsync(r => 
//                 r.EventType == eventType && 
//                 r.TargetService == targetService, 
//                 cancellationToken);
//     }

//     public async Task<int> GetRouteCountAsync(
//         string? eventType = null, 
//         CancellationToken cancellationToken = default)
//     {
//         var query = _context.EventRoutes.AsNoTracking();

//         if (!string.IsNullOrEmpty(eventType))
//         {
//             query = query.Where(r => r.EventType == eventType);
//         }

//         return await query.CountAsync(cancellationToken);
//     }

//     public async Task RefreshCacheAsync(CancellationToken cancellationToken = default)
//     {
//         _cache.Remove(CACHE_KEY);

//         // Pre-warm cache with all routes
//         var allRoutes = await _context.EventRoutes.AsNoTracking().ToListAsync(cancellationToken);
//         var routeCache = allRoutes
//             .GroupBy(r => r.EventType)
//             .ToDictionary(g => g.Key, g => g.ToList());

//         _cache.Set(CACHE_KEY, routeCache, _cacheDuration);

//         _logger.LogInformation("Event route cache refreshed with {Count} event types", 
//             routeCache.Count);
//     }
// }



















































// File: AuthService.Infrastructure/Persistence/Repositories/EventRouteRepository.cs
// Purpose: Repository implementation for event routes with memory caching
// Layer: Infrastructure

using AuthService.Application.Interfaces.Persistence;
using AuthService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AuthService.Infrastructure.Persistence.Repositories;

public class EventRouteRepository : IEventRouteRepository
{
    private readonly AppDbContext _context;
    private readonly IMemoryCache _cache;

    public EventRouteRepository(AppDbContext context, IMemoryCache cache)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
    }

    public async Task<EventRoute?> GetRouteByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Set<EventRoute>()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<EventRoute>> GetRoutesForEventAsync(string eventType, bool onlyActive = true, CancellationToken cancellationToken = default)
    {
        var query = _context.Set<EventRoute>().AsNoTracking().Where(r => r.EventType == eventType);
        if (onlyActive)
        {
            query = query.Where(r => r.IsActive);
        }
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<EventRoute?> GetRouteAsync(string eventType, string targetService, CancellationToken cancellationToken = default)
    {
        return await _context.Set<EventRoute>()
            .FirstOrDefaultAsync(r => r.EventType == eventType && r.TargetService == targetService, cancellationToken);
    }

    public async Task<IReadOnlyList<EventRoute>> GetAllRoutesAsync(bool onlyActive = true, CancellationToken cancellationToken = default)
    {
        var query = _context.Set<EventRoute>().AsNoTracking();
        if (onlyActive)
        {
            query = query.Where(r => r.IsActive);
        }
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetTargetServicesForEventAsync(string eventType, CancellationToken cancellationToken = default)
    {
        return await _context.Set<EventRoute>()
            .AsNoTracking()
            .Where(r => r.EventType == eventType && r.IsActive)
            .Select(r => r.TargetService)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(EventRoute route, CancellationToken cancellationToken = default)
    {
        await _context.Set<EventRoute>().AddAsync(route, cancellationToken);
    }

    public Task UpdateAsync(EventRoute route, CancellationToken cancellationToken = default)
    {
        _context.Set<EventRoute>().Update(route);
        return Task.CompletedTask;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await GetRouteByIdAsync(id, cancellationToken);
        if (entity != null)
        {
            _context.Set<EventRoute>().Remove(entity);
        }
    }

    public async Task<bool> ExistsAsync(string eventType, string targetService, CancellationToken cancellationToken = default)
    {
        return await _context.Set<EventRoute>()
            .AnyAsync(r => r.EventType == eventType && r.TargetService == targetService, cancellationToken);
    }

    public async Task<int> GetRouteCountAsync(string? eventType = null, CancellationToken cancellationToken = default)
    {
        var query = _context.Set<EventRoute>().AsQueryable();
        if (!string.IsNullOrEmpty(eventType))
        {
            query = query.Where(r => r.EventType == eventType);
        }
        return await query.CountAsync(cancellationToken);
    }

    public Task RefreshCacheAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}