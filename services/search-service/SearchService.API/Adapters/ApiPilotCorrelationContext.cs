using ApiPilot.Core.Metadata;
using SearchService.Application.Interfaces;

namespace SearchService.API.Adapters;

/// <summary>
/// Adapter that exposes the ApiPilot inbound correlation accessor as the
/// transport-neutral ICorrelationContext the Application and Infrastructure layers use.
/// </summary>
public sealed class ApiPilotCorrelationContext : ICorrelationContext
{
    private readonly ICorrelationIdAccessor _accessor;

    /// <summary>Creates the adapter.</summary>
    /// <param name="accessor">The ApiPilot correlation accessor.</param>
    public ApiPilotCorrelationContext(ICorrelationIdAccessor accessor)
    {
        _accessor = accessor;
    }

    /// <inheritdoc />
    public string? CurrentId => _accessor.RequestId;
}
