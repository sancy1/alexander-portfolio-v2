// File: BlogService.Tests/SecurityTests.cs
// Purpose: S04 unit tests — AuthContext claim mapping, OwnerOnly authorization,
//          RedisRateLimiter in-memory fallback.

using System.Security.Claims;
using BlogService.API.Security;
using BlogService.Application.Interfaces;
using BlogService.Infrastructure.Security;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace BlogService.Tests;

public sealed class AuthContextAccessorTests
{
    private static AuthContextAccessor AccessorFor(ClaimsPrincipal? principal)
    {
        var http = new DefaultHttpContext();
        if (principal is not null) http.User = principal;
        return new AuthContextAccessor(new HttpContextAccessor { HttpContext = http });
    }

    private static ClaimsPrincipal Principal(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "Test"));

    [Fact]
    public void Anonymous_When_No_User()
    {
        AccessorFor(null).Current.IsAuthenticated.Should().BeFalse();
    }

    [Fact]
    public void Maps_User_Claims()
    {
        var userId = Guid.NewGuid();
        var p = Principal(
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("type", "user"),
            new Claim(ClaimTypes.Email, "a@b.c"),
            new Claim(ClaimTypes.Name, "Alice"));

        var ctx = AccessorFor(p).Current;
        ctx.IsAuthenticated.Should().BeTrue();
        ctx.UserId.Should().Be(userId);
        ctx.UserType.Should().Be("user");
        ctx.IsAdmin.Should().BeFalse();
        ctx.Email.Should().Be("a@b.c");
    }

    [Fact]
    public void Admin_When_Type_Claim_Is_Admin()
    {
        var p = Principal(
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim("type", "admin"));

        AccessorFor(p).Current.IsAdmin.Should().BeTrue();
    }

    [Fact]
    public void Anonymous_When_NameIdentifier_Not_Guid()
    {
        var p = Principal(
            new Claim(ClaimTypes.NameIdentifier, "not-a-guid"),
            new Claim("type", "user"));

        AccessorFor(p).Current.IsAuthenticated.Should().BeFalse();
    }
}

public sealed class OwnerOnlyHandlerTests
{
    private static (OwnerOnlyHandler handler, Mock<IAuthContext> auth, Mock<ISecurityEventLogger> log)
        Create(AuthContext authCtx, string? routeUserId = null)
    {
        var auth = new Mock<IAuthContext>();
        auth.Setup(a => a.Current).Returns(authCtx);
        var log = new Mock<ISecurityEventLogger>();

        var http = new DefaultHttpContext();
        if (routeUserId is not null)
        {
            http.SetEndpoint(new Endpoint(
                _ => Task.CompletedTask,
                new EndpointMetadataCollection(),
                "test"));
            http.Request.RouteValues["userId"] = routeUserId;
        }

        var handler = new OwnerOnlyHandler(auth.Object, log.Object);
        return (handler, auth, log);
    }

    [Fact]
    public async Task Admin_Always_Succeeds()
    {
        var adminId = Guid.NewGuid();
        var (handler, _, _) = Create(new AuthContext(adminId, "admin", null, null, true, true));
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, adminId.ToString()) }, "Test"));

        var ctx = new AuthorizationHandlerContext(new[] { new OwnerOnlyRequirement() }, user, new DefaultHttpContext());
        await handler.HandleAsync(ctx);
        ctx.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task Owner_Succeeds_When_Route_Matches()
    {
        var userId = Guid.NewGuid();
        var (handler, _, _) = Create(
            new AuthContext(userId, "user", null, null, true, false), userId.ToString());
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) }, "Test"));

        var http = new DefaultHttpContext();
        http.Request.RouteValues["userId"] = userId.ToString();
        var ctx = new AuthorizationHandlerContext(new[] { new OwnerOnlyRequirement() }, user, http);

        await handler.HandleAsync(ctx);
        ctx.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task Non_Owner_Denied_And_Logged()
    {
        var userId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var (handler, _, log) = Create(
            new AuthContext(userId, "user", null, null, true, false), otherId.ToString());
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) }, "Test"));

        var http = new DefaultHttpContext();
        http.Request.RouteValues["userId"] = otherId.ToString();
        var ctx = new AuthorizationHandlerContext(new[] { new OwnerOnlyRequirement() }, user, http);

        await handler.HandleAsync(ctx);
        ctx.HasSucceeded.Should().BeFalse();
        log.Verify(l => l.LogAccessDenied(userId, It.IsAny<string?>(), "not_owner", It.IsAny<string?>()), Times.Once);
    }

    [Fact]
    public async Task Missing_Owner_Id_Denied()
    {
        var userId = Guid.NewGuid();
        var (handler, _, _) = Create(
            new AuthContext(userId, "user", null, null, true, false));
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) }, "Test"));

        var http = new DefaultHttpContext();
        var ctx = new AuthorizationHandlerContext(new[] { new OwnerOnlyRequirement() }, user, http);
        await handler.HandleAsync(ctx);
        ctx.HasSucceeded.Should().BeFalse();
    }
}

public sealed class RedisRateLimiterFallbackTests
{
    [Fact]
    public async Task Memory_Fallback_Allows_Up_To_Limit()
    {
        // No IConnectionMultiplexer -> in-memory path.
        var limiter = new RedisRateLimiter(null, NullLogger<RedisRateLimiter>.Instance);
        var scope = "test-" + Guid.NewGuid().ToString("N");

        for (var i = 0; i < 3; i++)
        {
            (await limiter.TryAcquireAsync(scope, "k", 3, TimeSpan.FromMinutes(1))).Should().BeTrue();
        }
        (await limiter.TryAcquireAsync(scope, "k", 3, TimeSpan.FromMinutes(1))).Should().BeFalse();
    }
}
