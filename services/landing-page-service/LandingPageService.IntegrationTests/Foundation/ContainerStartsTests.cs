// filepath: LandingPageService.IntegrationTests/Foundation/ContainerStartsTests.cs
// purpose:  0T.2 - verifies the Testcontainers PostgreSQL container starts

using FluentAssertions;
using DotNet.Testcontainers.Containers;

namespace LandingPageService.IntegrationTests.Foundation;

/// <summary>0T.2 - the throwaway PostgreSQL container starts.</summary>
public sealed class ContainerStartsTests : IntegrationTestBase
{
    [Fact]
    public void Container_is_running()
    {
        Postgres.State.Should().Be(TestcontainersStates.Running);
        Postgres.GetConnectionString().Should().NotBeNullOrWhiteSpace();
    }
}
