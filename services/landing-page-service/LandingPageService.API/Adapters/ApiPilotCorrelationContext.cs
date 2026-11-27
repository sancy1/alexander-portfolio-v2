// filepath: LandingPageService.API/Adapters/ApiPilotCorrelationContext.cs
// layer:    API / Adapters
// purpose:  Adapts ApiPilot inbound correlation accessor to the Application ICorrelationContext

using ApiPilot.Core.Metadata;
using LandingPageService.Application.Interfaces;

namespace LandingPageService.API.Adapters;

/// <summary>
/// Adapter that exposes the ApiPilot inbound correlation accessor as the
/// transport-neutral ICorrelationContext the Application and Infrastructure layers use.
/// </summary>
/// <remarks>
/// This is the single seam between the inbound boundary library and the domain.
/// Every other layer sees only ICorrelationContext. If the inbound library changes its
/// accessor shape, only this file changes.
/// </remarks>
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
