// File: ProjectService.Application/Interfaces/ISecurityEventLogger.cs
// Purpose: Structured security-event logging for denials and sensitive changes (S04).
//          Never logs PII beyond the user id.
// Layer: Application

namespace ProjectService.Application.Interfaces;

/// <summary>Emits structured security audit events.</summary>
public interface ISecurityEventLogger
{
    /// <summary>Access was denied by an authorization policy or handler.</summary>
    void LogAccessDenied(Guid? userId, string? userName, string reason, string? path);

    /// <summary>A sensitive state change occurred (publish, delete, credential change).</summary>
    void LogSensitiveAction(Guid? userId, string action, string? resourceId, bool success, string? detail = null);
}
