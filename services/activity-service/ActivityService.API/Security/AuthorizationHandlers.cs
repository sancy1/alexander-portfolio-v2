// File: ActivityService.API/Security/AuthorizationHandlers.cs
// Purpose: Authorization handlers — AdminOnly, UserOrAdmin.

using ActivityService.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace ActivityService.API.Security;

/// <summary>Requires the Admin role.</summary>
public sealed class AdminOnlyRequirement : IAuthorizationRequirement { }

public sealed class AdminOnlyHandler : AuthorizationHandler<AdminOnlyRequirement>
{
    private readonly IAuthContext _auth;
    private readonly ISecurityEventLogger _securityLog;

    public AdminOnlyHandler(IAuthContext auth, ISecurityEventLogger securityLog)
    {
        _auth = auth;
        _securityLog = securityLog;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AdminOnlyRequirement requirement)
    {
        var auth = _auth.Current;
        if (auth.IsAuthenticated && auth.IsAdmin)
        {
            context.Succeed(requirement);
        }
        else
        {
            _securityLog.LogAccessDenied(
                auth.UserId == Guid.Empty ? null : auth.UserId,
                context.User.Identity?.Name,
                "admin_required",
                context.Resource is HttpContext http ? http.Request.Path.Value : null);
        }
        return Task.CompletedTask;
    }
}

/// <summary>Requires any authenticated user (User or Admin).</summary>
public sealed class UserOrAdminRequirement : IAuthorizationRequirement { }

public sealed class UserOrAdminHandler : AuthorizationHandler<UserOrAdminRequirement>
{
    private readonly IAuthContext _auth;
    private readonly ISecurityEventLogger _securityLog;

    public UserOrAdminHandler(IAuthContext auth, ISecurityEventLogger securityLog)
    {
        _auth = auth;
        _securityLog = securityLog;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        UserOrAdminRequirement requirement)
    {
        var auth = _auth.Current;
        if (auth.IsAuthenticated)
        {
            context.Succeed(requirement);
        }
        else
        {
            _securityLog.LogAccessDenied(null, null, "authentication_required", null);
        }
        return Task.CompletedTask;
    }
}
