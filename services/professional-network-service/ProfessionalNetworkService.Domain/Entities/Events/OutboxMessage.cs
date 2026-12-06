namespace ProfessionalNetworkService.Domain.Entities.Events;

public class OutboxMessage
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = string.Empty;
    public Guid EventId { get; set; }
    public string? CorrelationId { get; set; }
    public string? CausationId { get; set; }
    public string? RoutingKey { get; set; }
    public string Broker { get; set; } = "api";
    public string Payload { get; set; } = string.Empty;
    public int? PayloadSizeBytes { get; set; }
    public string Status { get; set; } = "pending";
    public DateTime? ProcessedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
    public int RetryCount { get; set; }
    public int MaxRetries { get; set; } = 3;
    public DateTime? NextRetryAt { get; set; }
    public string? LastError { get; set; }
    public string? ErrorDetails { get; set; }
    public string? PartitionKey { get; set; }
    public string? Headers { get; set; }
    public string DeliveryGuarantee { get; set; } = "at_least_once";
    public bool IsRelay { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
