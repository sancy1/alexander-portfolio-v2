// File: AuthService.Application/Interfaces/Persistence/IOutboxRepository.cs
// Purpose: Repository interface for outbox message operations
// Layer: Application

using AuthService.Domain.Entities;

namespace AuthService.Application.Interfaces.Persistence;

public interface IOutboxRepository
{
    Task AddAsync(OutboxMessage message);
    Task<List<OutboxMessage>> GetUnprocessedMessagesAsync(int maxCount = 10);
    Task UpdateAsync(OutboxMessage message);
    Task<int> GetPendingCountAsync();
    Task CleanupProcessedMessagesAsync(int daysToKeep = 7);
    Task MarkMessagesAsProcessedAsync(List<Guid> messageIds);

    /// <summary>
    /// Returns messages not yet acknowledged by the given consumer, oldest first.
    /// Independent of the legacy global ProcessedAt flag — a consumer sees every
    /// message until IT acks, even if another consumer already did.
    /// </summary>
    Task<List<OutboxMessage>> GetUnprocessedForConsumerAsync(string consumerId, int maxCount = 10);

    /// <summary>
    /// Records an acknowledgement for the given consumer only. Does not touch
    /// OutboxMessages.ProcessedAt — other consumers are unaffected.
    /// </summary>
    Task MarkForConsumerAsync(List<Guid> messageIds, string consumerId);
}