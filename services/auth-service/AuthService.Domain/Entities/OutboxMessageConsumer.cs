// File: AuthService.Domain/Entities/OutboxMessageConsumer.cs
// Purpose: Per-consumer ack tracking for outbox messages (S00 fan-out)
// Layer: Domain

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AuthService.Domain.Entities;

/// <summary>
/// Tracks the processing state of an outbox message for a specific consumer.
/// Enables fan-out: each consumer (notification-service, blog-service, ...)
/// acks independently without affecting others. The legacy global
/// OutboxMessages.ProcessedAt path remains for backward compatibility.
/// </summary>
[Table("OutboxMessageConsumers")]
public class OutboxMessageConsumer
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Foreign key to the outbox message.</summary>
    public Guid OutboxMessageId { get; set; }

    /// <summary>Identifier for the consuming service (e.g., notification-service, blog-service).</summary>
    [MaxLength(100)]
    public string ConsumerId { get; set; } = string.Empty;

    /// <summary>Timestamp when this consumer acknowledged the message.</summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>When the consumer tracking record was created.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Navigation property to the outbox message.</summary>
    public OutboxMessage? OutboxMessage { get; set; }
}
