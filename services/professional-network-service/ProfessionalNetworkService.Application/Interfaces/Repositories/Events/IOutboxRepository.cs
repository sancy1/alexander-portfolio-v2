using ProfessionalNetworkService.Domain.Entities.Events;

namespace ProfessionalNetworkService.Application.Interfaces.Repositories.Events;

public interface IOutboxRepository
{
    Task<OutboxMessage> CreateAsync(OutboxMessage message);
    Task<IEnumerable<OutboxMessage>> GetPendingAsync(int limit);
    Task<OutboxMessage?> GetByEventIdAsync(Guid eventId);
    Task<bool> MarkAsSentAsync(Guid id);
    Task<bool> MarkAsFailedAsync(Guid id, string error);
    Task<bool> MarkAsPermanentFailureAsync(Guid id, string error);
}
