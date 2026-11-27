// filepath: LandingPageService.Application/Interfaces/ICorrelationContext.cs
// layer:    Application / Interfaces
// purpose:  Transport-neutral access to the correlation id for the current request

namespace LandingPageService.Application.Interfaces;

/// <summary>
/// The correlation id for the current asynchronous flow, exposed as a transport-neutral
/// string. Application and Infrastructure code depend on this interface; the concrete
/// implementation at the API boundary adapts the inbound HTTP correlation accessor.
/// </summary>
/// <remarks>
/// The value is the raw correlation id as carried on the request. It is a string, not a
/// Guid, because the inbound header may carry an opaque value. Callers that require a
/// Guid (for example the outbox writer) parse defensively and record a warning when the
/// value cannot be parsed. Null means no correlation id was established for the flow.
/// </remarks>
public interface ICorrelationContext
{
    /// <summary>
    /// The correlation id for the current flow, or null when none has been established.
    /// </summary>
    string? CurrentId { get; }
}
