
// auth-service/AuthService.Application/DTOs/Events/UserModifiedEvent.cs

// This class represents an event that is triggered when a user's information is modified.
// It contains details about the user and the nature of the modification, such as activation, deactivation, updates, blocking, or unblocking.
// The event is designed to be used in an event-driven architecture, allowing other parts of the system to react to changes in user state.
// The properties include the user's unique identifier, email, display name, avatar URL, status, activity state, block state, reason for blocking (if applicable), the timestamp of the modification, the identifier of the user who made the modification, and the specific action taken.

namespace AuthService.Application.DTOs.Events;

public class UserModifiedEvent
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool IsBlocked { get; set; }
    public string? BlockReason { get; set; }
    public DateTime ModifiedAt { get; set; }
    public string ModifiedBy { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty; // "activated", "deactivated", "updated", "blocked", "unblocked"
}