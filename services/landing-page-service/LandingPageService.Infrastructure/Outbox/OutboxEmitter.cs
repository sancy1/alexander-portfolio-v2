// filepath: LandingPageService.Infrastructure/Outbox/OutboxEmitter.cs
// layer:    Infrastructure / Outbox
// purpose:  Stages exactly one outbox row per domain mutation, inside the caller's transaction

using System.Text;
using System.Text.Json;
using LandingPageService.Application.Common;
using LandingPageService.Application.Interfaces.Messaging;
using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using LandingPageService.Application.Interfaces;

namespace LandingPageService.Infrastructure.Outbox;

/// <summary>
/// The single place that writes to outbox_messages. Adds one row to the current change
/// tracker for every domain mutation. Does not commit; the caller's transaction commits.
/// </summary>
/// <remarks>
/// Usage rule: every call to EmitAsync must be wrapped in a transaction with the domain
/// change it accompanies. In this codebase:
///   await db.Database.ExecuteInResilientTransactionAsync(async () => {
///       ...domain changes...;
///       await emitter.EmitAsync(...);
///       await db.SaveChangesAsync();
///   });
/// The emitter sets broker = "api" and sourceService = "landing-page-service" to satisfy
/// the database CHECK constraints. The event id of the generated envelope is synchronized
/// to OutboxMessage.EventId. Correlation id is read from the ambient ICorrelationContext.
/// </remarks>
public sealed class OutboxEmitter : IOutboxEmitter
{
    private const string Broker = "api";
    private const string SourceService = "landing-page-service";
    private const string DeliveryGuarantee = "at_least_once";
    private const string EmptyJsonObject = "{}";
    private const int MaxRetries = 5;
    private const int InitialVersion = 1;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private readonly AppDbContext _dbContext;
    private readonly ICorrelationContext _correlationAccessor;
    private readonly ILogger<OutboxEmitter> _logger;

    /// <summary>Creates the emitter.</summary>
    /// <param name="dbContext">The scoped database context.</param>
    /// <param name="correlationAccessor">Ambient correlation accessor (ICorrelationContext).</param>
    /// <param name="logger">The logger.</param>
    public OutboxEmitter(
        AppDbContext dbContext,
        ICorrelationContext correlationAccessor,
        ILogger<OutboxEmitter> logger)
    {
        _dbContext = dbContext;
        _correlationAccessor = correlationAccessor;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task EmitAsync(
        Guid userId,
        string userType,
        string eventType,
        string routingKey,
        object payload,
        string priority = "normal",
        CancellationToken ct = default)
    {
        var correlationIdString = _correlationAccessor.CurrentId;
        Guid? correlationId = null;
        if (!string.IsNullOrWhiteSpace(correlationIdString))
        {
            if (Guid.TryParse(correlationIdString, out var parsed))
            {
                correlationId = parsed;
            }
            else
            {
                _logger.LogWarning(
                    "Ambient correlation id is not a GUID; outbox row will carry null correlationId. Value: {Value}",
                    correlationIdString);
            }
        }

        var envelope = new EventEnvelope
        {
            EventType = eventType,
            UserId = userId.ToString(),
            UserType = userType,
            Priority = priority,
            CorrelationId = correlationIdString,
            Payload = payload
        };

        if (!Guid.TryParse(envelope.EventId, out var eventIdGuid))
        {
            throw new InvalidOperationException(
                "EventEnvelope.EventId is not a valid GUID. This indicates a wire contract violation.");
        }

        var serialized = JsonSerializer.Serialize(envelope, SerializerOptions);
        var payloadSizeBytes = Encoding.UTF8.GetByteCount(serialized);
        var now = DateTime.UtcNow;

        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = eventIdGuid,
            EventType = eventType,
            RoutingKey = routingKey,
            Broker = Broker,
            SourceService = SourceService,
            CorrelationId = correlationId,
            CausationId = null,
            Payload = serialized,
            PayloadSizeBytes = payloadSizeBytes,
            IsProcessed = false,
            ProcessedAt = null,
            PublishedAt = null,
            RetryCount = 0,
            MaxRetries = MaxRetries,
            NextRetryAt = null,
            LastError = null,
            ErrorDetails = null,
            Headers = EmptyJsonObject,
            DeliveryGuarantee = DeliveryGuarantee,
            Version = InitialVersion,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _dbContext.OutboxMessages.AddAsync(message, ct);

        _logger.LogDebug(
            "Staged outbox row {EventId} ({EventType}) for user {UserId}",
            eventIdGuid, eventType, userId);
    }
}
