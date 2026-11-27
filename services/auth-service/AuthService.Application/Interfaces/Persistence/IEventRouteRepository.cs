
// // File: AuthService.Application/Interfaces/Persistence/IEventRouteRepository.cs
// // Purpose: Repository interface for event routing configuration
// // Layer: Application

// using AuthService.Domain.Entities;
// using System;
// using System.Collections.Generic;
// using System.Threading;
// using System.Threading.Tasks;

// namespace AuthService.Application.Interfaces.Persistence;

// public interface IEventRouteRepository
// {
//     Task<IReadOnlyList<EventRoute>> GetRoutesForEventAsync(string eventType, bool onlyActive = true, CancellationToken cancellationToken = default);
//     Task<EventRoute?> GetRouteAsync(string eventType, string targetService, CancellationToken cancellationToken = default);
//     Task<IReadOnlyList<EventRoute>> GetAllRoutesAsync(bool onlyActive = true, CancellationToken cancellationToken = default);
//     Task<IReadOnlyList<string>> GetTargetServicesForEventAsync(string eventType, CancellationToken cancellationToken = default);
//     Task AddAsync(EventRoute route, CancellationToken cancellationToken = default);
//     Task UpdateAsync(EventRoute route, CancellationToken cancellationToken = default);
//     Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
//     Task<bool> ExistsAsync(string eventType, string targetService, CancellationToken cancellationToken = default);
//     Task<int> GetRouteCountAsync(string? eventType = null, CancellationToken cancellationToken = default);
//     Task RefreshCacheAsync(CancellationToken cancellationToken = default);
// }
































// File: AuthService.Application/Interfaces/Persistence/IEventRouteRepository.cs
// Purpose: Repository interface for event routing configuration
// Layer: Application

using AuthService.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AuthService.Application.Interfaces.Persistence;

public interface IEventRouteRepository
{
    Task<IReadOnlyList<EventRoute>> GetRoutesForEventAsync(string eventType, bool onlyActive = true, CancellationToken cancellationToken = default);
    Task<EventRoute?> GetRouteAsync(string eventType, string targetService, CancellationToken cancellationToken = default);
    Task<EventRoute?> GetRouteByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EventRoute>> GetAllRoutesAsync(bool onlyActive = true, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetTargetServicesForEventAsync(string eventType, CancellationToken cancellationToken = default);
    Task AddAsync(EventRoute route, CancellationToken cancellationToken = default);
    Task UpdateAsync(EventRoute route, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(string eventType, string targetService, CancellationToken cancellationToken = default);
    Task<int> GetRouteCountAsync(string? eventType = null, CancellationToken cancellationToken = default);
    Task RefreshCacheAsync(CancellationToken cancellationToken = default);
}

