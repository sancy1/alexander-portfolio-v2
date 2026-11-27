// filepath: LandingPageService.Tests/UnitTests/Infrastructure/DatabaseStartupVerifierTests.cs
// layer:    Tests / UnitTests / Infrastructure
// purpose:  Unit tests for DatabaseStartupVerifier

using FluentAssertions;
using LandingPageService.Infrastructure.Persistence;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Infrastructure;

/// <summary>Unit tests for DatabaseStartupVerifier.</summary>
public sealed class DatabaseStartupVerifierTests
{
    [Fact]
    public void DatabaseStartupVerifier_ImplementsInterface()
    {
        // Assert
        typeof(DatabaseStartupVerifier).Should().BeAssignableTo<IDatabaseStartupVerifier>();
    }
}
