// filepath: LandingPageService.Domain/Entities/OutboxMessageConsumer.cs
// layer:    Domain / Entities
// purpose:  Tracks processing state for each consumer of outbox messages

using System;

namespace LandingPageService.Domain.Entities;

/// <summary>
/// Tracks the processing state of an outbox message for a specific consumer.
/// This enables the fan-out pattern where multiple consumers can independently
/// track their processing state for the same outbox message.
/// </summary>
public sealed class OutboxMessageConsumer
{
    /// <summary>Primary key.</summary>
    public Guid Id { get; set; }

    /// <summary>Foreign key to the outbox message.</summary>
    public Guid OutboxMessageId { get; set; }

    /// <summary>Identifier for the consuming service (e.g., notification-service).</summary>
    public string ConsumerId { get; set; } = string.Empty;

    /// <summary>Timestamp when this consumer processed the message.</summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>When the consumer tracking record was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Navigation property to the outbox message.</summary>
    public OutboxMessage? OutboxMessage { get; set; }
}
