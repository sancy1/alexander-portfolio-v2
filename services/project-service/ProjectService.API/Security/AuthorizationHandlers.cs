// File: ProjectService.API/Security/AuthorizationHandlers.cs
// Purpose: Resource-based authorization handlers for S04 (OwnerOnly, AdminOnly, UserOrAdmin).
//          Ownership is always evaluated server-side against IAuthContext — never
//          against client-supplied author IDs.
// Layer: API

using ProjectService.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace ProjectService.API.Security;

/// <summary>Requires the caller to own the resource identified by an owner-id route value.</summary>
public sealed class OwnerOnlyRequirement : IAuthorizationRequirement
{
    /// <summary>Route value names checked in order for the owner's user id.</summary>
    public IReadOnlyList<string> OwnerRouteKeys { get; init; } =
        new[] { "userId", "authorId", "ownerId" };
}

/// <summary>
/// Grants when the caller is an admin, or when the resource owner id (from route
/// values) equals the authenticated user id. Denials are logged via
/// <see cref="ISecurityEventLogger"/>.
/// </summary>
public sealed class OwnerOnlyHandler : AuthorizationHandler<OwnerOnlyRequirement>
{
    private readonly IAuthContext _auth;
    private readonly ISecurityEventLogger _securityLog;

    public OwnerOnlyHandler(IAuthContext auth, ISecurityEventLogger securityLog)
    {
        _auth = auth;
        _securityLog = securityLog;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OwnerOnlyRequirement requirement)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated)
        {
            await DenyAsync(context, "unauthenticated");
            return;
        }

        if (auth.IsAdmin)
        {
            context.Succeed(requirement);
            return;
        }

        var http = context.Resource as HttpContext;
        var routeValues = http?.GetRouteData()?.Values;

        Guid? ownerId = null;
        if (routeValues is not null)
        {
            foreach (var key in requirement.OwnerRouteKeys)
            {
                if (routeValues.TryGetValue(key, out var raw)
                    && Guid.TryParse(raw?.ToString(), out var parsed))
                {
                    ownerId = parsed;
                    break;
                }
            }
        }

        if (ownerId is null)
        {
            // No owner identifier on the route — cannot prove ownership; deny.
            await DenyAsync(context, "owner_id_missing");
            return;
        }

        if (ownerId.Value == auth.UserId)
        {
            context.Succeed(requirement);
            return;
        }

        await DenyAsync(context, "not_owner");
    }

    private async Task DenyAsync(AuthorizationHandlerContext context, string reason)
    {
        var auth = _auth.Current;
        _securityLog.LogAccessDenied(
            auth.UserId == Guid.Empty ? null : auth.UserId,
            context.User.Identity?.Name,
            reason,
            context.Resource is HttpContext http ? http.Request.Path.Value : null);
        await Task.CompletedTask;
    }
}

/// <summary>Requires the Admin role (defence-in-depth on top of the Admin policy).</summary>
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
