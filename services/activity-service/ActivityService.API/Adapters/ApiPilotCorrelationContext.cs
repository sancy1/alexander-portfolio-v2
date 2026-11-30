// File: ActivityService.API/Adapters/ApiPilotCorrelationContext.cs
// Purpose: Adapts ApiPilot inbound correlation accessor to ICorrelationContext.

using ApiPilot.Core.Metadata;
using ActivityService.Application.Interfaces;

namespace ActivityService.API.Adapters;

public sealed class ApiPilotCorrelationContext : ICorrelationContext
{
    private readonly ICorrelationIdAccessor _accessor;

    public ApiPilotCorrelationContext(ICorrelationIdAccessor accessor)
    {
        _accessor = accessor;
    }

    public string? CurrentId => _accessor.RequestId;
}
