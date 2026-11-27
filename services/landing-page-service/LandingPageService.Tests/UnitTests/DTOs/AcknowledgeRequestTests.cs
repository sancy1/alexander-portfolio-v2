// filepath: LandingPageService.Tests/UnitTests/DTOs/AcknowledgeRequestTests.cs
// layer:    Tests / UnitTests / DTOs
// purpose:  Unit tests for AcknowledgeRequest DTO

using FluentAssertions;
using LandingPageService.API.DTOs;
using Xunit;

namespace LandingPageService.Tests.UnitTests.DTOs;

/// <summary>Unit tests for AcknowledgeRequest DTO.</summary>
public sealed class AcknowledgeRequestTests
{
    [Fact]
    public void AcknowledgeRequest_CanBeCreated_WithDefaultValues()
    {
        // Arrange & Act
        var request = new AcknowledgeRequest();

        // Assert
        request.Consumer.Should().BeEmpty();
        request.MessageIds.Should().NotBeNull();
        request.MessageIds.Should().BeEmpty();
    }

    [Fact]
    public void AcknowledgeRequest_CanBeCreated_WithCustomValues()
    {
        // Arrange
        var consumer = "test-consumer";
        var messageIds = new List<Guid> { Guid.NewGuid(), Guid.NewGuid() };

        // Act
        var request = new AcknowledgeRequest
        {
            Consumer = consumer,
            MessageIds = messageIds
        };

        // Assert
        request.Consumer.Should().Be(consumer);
        request.MessageIds.Should().BeEquivalentTo(messageIds);
    }

    [Fact]
    public void AcknowledgeRequest_MessageIds_CanBeEmpty()
    {
        // Arrange & Act
        var request = new AcknowledgeRequest
        {
            Consumer = "test-consumer",
            MessageIds = new List<Guid>()
        };

        // Assert
        request.MessageIds.Should().BeEmpty();
    }

    [Fact]
    public void AcknowledgeRequest_MessageIds_CanHaveMultipleItems()
    {
        // Arrange
        var messageIds = Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToList();

        // Act
        var request = new AcknowledgeRequest
        {
            Consumer = "test-consumer",
            MessageIds = messageIds
        };

        // Assert
        request.MessageIds.Should().HaveCount(10);
    }
}
