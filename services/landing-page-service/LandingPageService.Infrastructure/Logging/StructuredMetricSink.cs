// filepath: LandingPageService.Infrastructure/Logging/StructuredMetricSink.cs
// Purpose: Custom IMetricSink that forwards metrics to InMemoryMetricSink

using Portfolio.Resilience.Abstractions;
using Portfolio.Resilience.Sinks;

namespace LandingPageService.Infrastructure.Logging;

/// <summary>
/// Custom metric sink that forwards metrics to InMemoryMetricSink.
/// Implements IMetricSink to receive latency and outcome samples.
/// </summary>
public class StructuredMetricSink : IMetricSink
{
    private readonly InMemoryMetricSink _inner;

    public StructuredMetricSink(InMemoryMetricSink inner)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public void RecordCall(string policyName, TimeSpan duration, bool succeeded, int attempt)
    {
        _inner.RecordCall(policyName, duration, succeeded, attempt);
    }
}
