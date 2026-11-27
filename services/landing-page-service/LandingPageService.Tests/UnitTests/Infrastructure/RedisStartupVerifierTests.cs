// filepath: LandingPageService.Tests/UnitTests/Infrastructure/RedisStartupVerifierTests.cs
// layer:    Tests / UnitTests / Infrastructure
// purpose:  Unit tests for RedisStartupVerifier

using FluentAssertions;
using LandingPageService.Infrastructure.Caching;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Infrastructure;

/// <summary>Unit tests for RedisStartupVerifier.</summary>
public sealed class RedisStartupVerifierTests
{
    [Fact]
    public void RedisStartupVerifier_ImplementsInterface()
    {
        // Assert
        typeof(RedisStartupVerifier).Should().BeAssignableTo<IRedisStartupVerifier>();
    }
}
