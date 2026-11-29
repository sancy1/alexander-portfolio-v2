// File: BlogService.Domain/Entities/ScheduledPublication.cs
// layer:    Domain / Entities
// purpose:  Schedule queue entry for deferred publishing (S38).
//           posts.scheduled_at remains the user-facing schedule; this table is
//           the worker work-queue with retry/backoff + exactly-once guard.

namespace BlogService.Domain.Entities;

public sealed class ScheduledPublication
{
    public Guid Id { get; set; }
    public Guid PostId { get; set; }
    public Guid AuthorId { get; set; }
    public DateTime ScheduledAt { get; set; }

    /// <summary>scheduled | published | cancelled | failed</summary>
    public string Status { get; set; } = ScheduledPubStatus.Scheduled;

    public int Attempts { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTime? NextAttemptAt { get; set; }
    public string? LastError { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public static class ScheduledPubStatus
{
    public const string Scheduled = "scheduled";
    public const string Published = "published";
    public const string Cancelled = "cancelled";
    public const string Failed = "failed";
}
