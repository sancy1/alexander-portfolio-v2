namespace SearchService.Application.Interfaces;

/// <summary>
/// Provides access to the current correlation ID for distributed tracing.
/// </summary>
public interface ICorrelationContext
{
    /// <summary>
    /// Gets the current correlation ID, or null if not available.
    /// </summary>
    string? CurrentId { get; }
}
