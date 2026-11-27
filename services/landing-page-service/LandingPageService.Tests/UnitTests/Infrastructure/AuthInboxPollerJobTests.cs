// filepath: LandingPageService.Tests/UnitTests/Infrastructure/AuthInboxPollerJobTests.cs
// layer:    Tests / UnitTests / Infrastructure
// purpose:  Unit tests for AuthInboxPollerJob background service

using FluentAssertions;
using LandingPageService.Infrastructure.BackgroundServices;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Infrastructure;

/// <summary>Unit tests for AuthInboxPollerJob background service.</summary>
public sealed class AuthInboxPollerJobTests
{
    [Fact]
    public void AuthInboxPollerJob_IsBackgroundService()
    {
        // Assert
        typeof(AuthInboxPollerJob).Should().BeAssignableTo<BackgroundService>();
    }
}
