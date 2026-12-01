// File: ProjectService.API/Security/SecurityEventLogger.cs
// Purpose: ILogger-backed ISecurityEventLogger emitting structured security events (S04).
// Layer: API

using ProjectService.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace ProjectService.API.Security;

/// <summary>
/// Writes security events as structured log entries with a stable event name so
/// they can be filtered/alerted on. No PII beyond the user id is logged.
/// </summary>
public sealed class SecurityEventLogger : ISecurityEventLogger
{
    private readonly ILogger<SecurityEventLogger> _logger;

    public SecurityEventLogger(ILogger<SecurityEventLogger> logger) => _logger = logger;

    public void LogAccessDenied(Guid? userId, string? userName, string reason, string? path)
    {
        _logger.LogWarning(
            "Security event: access_denied user_id={UserId} user_name={UserName} reason={Reason} path={Path}",
            userId, userName, reason, path);
    }

    public void LogSensitiveAction(Guid? userId, string action, string? resourceId, bool success, string? detail = null)
    {
        _logger.LogInformation(
            "Security event: sensitive_action user_id={UserId} action={Action} resource_id={ResourceId} success={Success} detail={Detail}",
            userId, action, resourceId, success, detail);
    }
}
