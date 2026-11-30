// File: ActivityService.Application/Interfaces/ISecurityEventLogger.cs
// Purpose: Structured security-event logging for denials and sensitive changes.

namespace ActivityService.Application.Interfaces;

/// <summary>Emits structured security audit events.</summary>
public interface ISecurityEventLogger
{
    void LogAccessDenied(Guid? userId, string? userName, string reason, string? path);
    void LogSensitiveAction(Guid? userId, string action, string? resourceId, bool success, string? detail = null);
}
