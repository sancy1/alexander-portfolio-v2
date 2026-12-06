using System.Text.Json;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Events;
using ProfessionalNetworkService.Domain.Entities.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.Events;

public class EventPublisher
{
    private readonly IOutboxRepository _outboxRepository;

    public EventPublisher(IOutboxRepository outboxRepository)
    {
        _outboxRepository = outboxRepository;
    }

    public async Task PublishAsync<T>(string eventType, T data, Guid? eventId = null, string? correlationId = null, string? causationId = null)
    {
        var payload = JsonSerializer.Serialize(new
        {
            eventType,
            timestamp = DateTime.UtcNow,
            data,
            sourceService = "professional-network-service"
        });

        var message = new OutboxMessage
        {
            EventType = eventType,
            EventId = eventId ?? Guid.NewGuid(),
            CorrelationId = correlationId,
            CausationId = causationId,
            RoutingKey = eventType,
            Payload = payload,
            PayloadSizeBytes = payload.Length
        };

        await _outboxRepository.CreateAsync(message);
    }

    public async Task PublishCareerMatrixEventAsync(string entityType, string action, object data, Guid entityId)
    {
        var eventType = $"career-matrix.{entityType}.{action}";
        await PublishAsync(eventType, new
        {
            entityType,
            action,
            entityId,
            data
        }, entityId);
    }

    public async Task PublishRecommendationEventAsync(string entityType, string action, object data, Guid entityId)
    {
        var eventType = $"recommendations.{entityType}.{action}";
        await PublishAsync(eventType, new
        {
            entityType,
            action,
            entityId,
            data
        }, entityId);
    }
}
