// filepath: LandingPageService.Tests/UnitTests/Persistence/Configurations/InboxMessageConfigurationTests.cs
// layer:    Tests / UnitTests / Persistence / Configurations
// purpose:  Unit tests for InboxMessageConfiguration

using FluentAssertions;
using LandingPageService.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Persistence.Configurations;

/// <summary>Unit tests for InboxMessageConfiguration.</summary>
public sealed class InboxMessageConfigurationTests
{
    private readonly InboxMessageConfiguration _configuration;

    public InboxMessageConfigurationTests()
    {
        _configuration = new InboxMessageConfiguration();
    }

    [Fact]
    public void InboxMessageConfiguration_CanBeCreated()
    {
        // Assert
        _configuration.Should().NotBeNull();
    }

    [Fact]
    public void InboxMessageConfiguration_ImplementsIEntityTypeConfiguration()
    {
        // Assert
        _configuration.Should().BeAssignableTo<IEntityTypeConfiguration<LandingPageService.Domain.Entities.InboxMessage>>();
    }

    [Fact]
    public void Configure_CanBeCalled()
    {
        // Arrange
        var modelBuilder = new ModelBuilder();
        var entityTypeBuilder = modelBuilder.Entity<LandingPageService.Domain.Entities.InboxMessage>();

        // Act & Assert (should not throw)
        _configuration.Configure(entityTypeBuilder);
    }
}
