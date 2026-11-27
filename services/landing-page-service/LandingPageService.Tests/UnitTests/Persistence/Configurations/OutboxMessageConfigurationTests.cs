// filepath: LandingPageService.Tests/UnitTests/Persistence/Configurations/OutboxMessageConfigurationTests.cs
// layer:    Tests / UnitTests / Persistence / Configurations
// purpose:  Unit tests for OutboxMessageConfiguration

using FluentAssertions;
using LandingPageService.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Persistence.Configurations;

/// <summary>Unit tests for OutboxMessageConfiguration.</summary>
public sealed class OutboxMessageConfigurationTests
{
    private readonly OutboxMessageConfiguration _configuration;

    public OutboxMessageConfigurationTests()
    {
        _configuration = new OutboxMessageConfiguration();
    }

    [Fact]
    public void OutboxMessageConfiguration_CanBeCreated()
    {
        // Assert
        _configuration.Should().NotBeNull();
    }

    [Fact]
    public void OutboxMessageConfiguration_ImplementsIEntityTypeConfiguration()
    {
        // Assert
        _configuration.Should().BeAssignableTo<IEntityTypeConfiguration<LandingPageService.Domain.Entities.OutboxMessage>>();
    }

    [Fact]
    public void Configure_CanBeCalled()
    {
        // Arrange
        var modelBuilder = new ModelBuilder();
        var entityTypeBuilder = modelBuilder.Entity<LandingPageService.Domain.Entities.OutboxMessage>();

        // Act & Assert (should not throw)
        _configuration.Configure(entityTypeBuilder);
    }
}
