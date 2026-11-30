// File: ActivityService.Application/Interfaces/ICorrelationContext.cs
// Purpose: Transport-neutral access to the correlation id for the current request.

namespace ActivityService.Application.Interfaces;

public interface ICorrelationContext
{
    string? CurrentId { get; }
}
