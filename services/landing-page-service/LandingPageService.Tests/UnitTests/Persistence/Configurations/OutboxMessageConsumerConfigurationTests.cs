// filepath: LandingPageService.Tests/UnitTests/Persistence/Configurations/OutboxMessageConsumerConfigurationTests.cs
// layer:    Tests / UnitTests / Persistence / Configurations
// purpose:  Unit tests for OutboxMessageConsumerConfiguration

using FluentAssertions;
using LandingPageService.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Persistence.Configurations;

/// <summary>Unit tests for OutboxMessageConsumerConfiguration.</summary>
public sealed class OutboxMessageConsumerConfigurationTests
{
    private readonly OutboxMessageConsumerConfiguration _configuration;

    public OutboxMessageConsumerConfigurationTests()
    {
        _configuration = new OutboxMessageConsumerConfiguration();
    }

    [Fact]
    public void OutboxMessageConsumerConfiguration_CanBeCreated()
    {
        // Assert
        _configuration.Should().NotBeNull();
    }

    [Fact]
    public void OutboxMessageConsumerConfiguration_ImplementsIEntityTypeConfiguration()
    {
        // Assert
        _configuration.Should().BeAssignableTo<IEntityTypeConfiguration<LandingPageService.Domain.Entities.OutboxMessageConsumer>>();
    }

    [Fact]
    public void Configure_CanBeCalled()
    {
        // Arrange
        var modelBuilder = new ModelBuilder();
        var entityTypeBuilder = modelBuilder.Entity<LandingPageService.Domain.Entities.OutboxMessageConsumer>();

        // Act & Assert (should not throw)
        _configuration.Configure(entityTypeBuilder);
    }
}
