// File: ActivityService.Infrastructure/Logging/SensitiveDataScrubber.cs
// Purpose: Custom IEventScrubber for sensitive data redaction.

using Portfolio.Resilience.Abstractions;
using Portfolio.Resilience.Events;
using Portfolio.Resilience.Sinks;

namespace ActivityService.Infrastructure.Logging;

public class SensitiveDataScrubber : IEventScrubber
{
    private readonly DefaultPciScrubber _pciScrubber = new();

    public ResilienceEvent Scrub(ResilienceEvent evt)
    {
        if (evt == null) throw new ArgumentNullException(nameof(evt));
        return _pciScrubber.Scrub(evt);
    }
}
