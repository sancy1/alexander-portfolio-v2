// filepath: LandingPageService.Infrastructure/Logging/SensitiveDataScrubber.cs
// Purpose: Custom IEventScrubber for sensitive data redaction

using Portfolio.Resilience.Abstractions;
using Portfolio.Resilience.Events;
using Portfolio.Resilience.Sinks;

namespace LandingPageService.Infrastructure.Logging;

/// <summary>
/// Custom event scrubber that redacts sensitive data from resilience events.
/// Implements IEventScrubber to scrub sensitive patterns before events are logged.
/// </summary>
public class SensitiveDataScrubber : IEventScrubber
{
    private readonly DefaultPciScrubber _pciScrubber = new();

    public ResilienceEvent Scrub(ResilienceEvent evt)
    {
        if (evt == null) throw new ArgumentNullException(nameof(evt));

        // First apply PCI scrubbing (PAN, CVV, SSN)
        var scrubbed = _pciScrubber.Scrub(evt);

        // Additional custom scrubbing for application-specific sensitive data
        // Add more patterns here as needed
        
        return scrubbed;
    }
}
