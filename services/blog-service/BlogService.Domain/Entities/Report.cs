// File: BlogService.Domain/Entities/Report.cs
// layer:    Domain / Entities
// purpose:  Content reports for moderation (S24).

namespace BlogService.Domain.Entities;

/// <summary>User report against a post or comment.</summary>
public sealed class Report
{
    public Guid Id { get; set; }
    public string TargetType { get; set; } = "post";   // post | comment
    public Guid TargetId { get; set; }
    public Guid ReporterId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = "open";        // open | resolved | dismissed
    public Guid? ResolvedBy { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
