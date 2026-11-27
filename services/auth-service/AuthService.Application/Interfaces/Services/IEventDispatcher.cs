// File: AuthService.Application/Interfaces/Services/IEventDispatcher.cs
// Purpose: Service interface for dispatching events to configured targets
// Layer: Application

using System.Threading;
using System.Threading.Tasks;

namespace AuthService.Application.Interfaces.Services;

public interface IEventDispatcher
{
    Task<bool> DispatchEventAsync(string eventType, string payload, CancellationToken cancellationToken = default);
    Task<int> GetRouteCountAsync(string? eventType = null, CancellationToken cancellationToken = default);
    Task RefreshRoutesAsync(CancellationToken cancellationToken = default);
}