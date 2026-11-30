// File: BlogService.Domain/Entities/Newsletter.cs
// layer:    Domain / Entities
// purpose:  Newsletter subscriptions (S21).

namespace BlogService.Domain.Entities;

/// <summary>Email newsletter subscription. Double opt-in via confirm token.</summary>
public sealed class NewsletterSubscription
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public Guid? UserId { get; set; }          // linked when subscribed by a member
    public bool Confirmed { get; set; }
    public string? ConfirmToken { get; set; }  // single-use-ish; cleared on confirm
    public string? UnsubscribeToken { get; set; } // long-lived token for unsubscribe links (CAN-SPAM/GDPR)
    public DateTime CreatedAt { get; set; }
    public DateTime? UnsubscribedAt { get; set; }
}
