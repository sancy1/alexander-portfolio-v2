// filepath: LandingPageService.Infrastructure/Logging/StructuredLogSink.cs
// Purpose: Custom ILogSink that writes resilience events to structured logging

using Microsoft.Extensions.Logging;
using Portfolio.Resilience.Abstractions;
using Portfolio.Resilience.Events;

namespace LandingPageService.Infrastructure.Logging;

/// <summary>
/// Custom log sink that writes resilience events to structured logging.
/// Implements ILogSink to receive resilience events and forward them to ILogger.
/// </summary>
public class StructuredLogSink : ILogSink
{
    private readonly ILogger<StructuredLogSink> _logger;

    public StructuredLogSink(ILogger<StructuredLogSink> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void Emit(ResilienceEvent evt)
    {
        if (evt == null) return;

        var logLevel = evt.EventType switch
        {
            ResilienceEventType.CallFailed => LogLevel.Error,
            ResilienceEventType.CircuitOpened => LogLevel.Warning,
            ResilienceEventType.CircuitClosed => LogLevel.Information,
            ResilienceEventType.CircuitHalfOpened => LogLevel.Information,
            ResilienceEventType.FallbackUsed => LogLevel.Warning,
            ResilienceEventType.TimeoutBreached => LogLevel.Warning,
            ResilienceEventType.RateLimited => LogLevel.Warning,
            ResilienceEventType.BulkheadRejected => LogLevel.Warning,
            ResilienceEventType.RetryAttempted => LogLevel.Information,
            ResilienceEventType.CallSucceeded => LogLevel.Debug,
            ResilienceEventType.CallStarted => LogLevel.Trace,
            ResilienceEventType.HedgeWon => LogLevel.Information,
            ResilienceEventType.HedgeLost => LogLevel.Debug,
            ResilienceEventType.HedgeCancelled => LogLevel.Debug,
            _ => LogLevel.Information
        };

        var message = $"Resilience event: {evt.EventType} for policy {evt.PolicyName}";
        
        _logger.Log(logLevel, new EventId(0, evt.EventType.ToString()), evt, null, (state, ex) => message);
    }
}
