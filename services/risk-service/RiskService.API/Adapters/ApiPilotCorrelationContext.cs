// filepath: RiskService.API/Adapters/ApiPilotCorrelationContext.cs
// layer:    API / Adapters
// purpose:  Adapts ApiPilot inbound correlation accessor to the Application ICorrelationContext

using ApiPilot.Core.Metadata;
using RiskService.Application.Interfaces;

namespace RiskService.API.Adapters;

/// <summary>
/// Adapter that exposes the ApiPilot inbound correlation accessor as the
/// transport-neutral ICorrelationContext the Application and Infrastructure layers use.
/// </summary>
public sealed class ApiPilotCorrelationContext : ICorrelationContext
{
    private readonly ICorrelationIdAccessor _accessor;

    public ApiPilotCorrelationContext(ICorrelationIdAccessor accessor)
    {
        _accessor = accessor;
    }

    public string? CurrentId => _accessor.RequestId;
}
