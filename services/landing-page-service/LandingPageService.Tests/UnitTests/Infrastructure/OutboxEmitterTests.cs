// filepath: LandingPageService.Tests/UnitTests/Infrastructure/OutboxEmitterTests.cs
// layer:    Tests / UnitTests / Infrastructure
// purpose:  Unit tests for OutboxEmitter implementation

using FluentAssertions;
using LandingPageService.Infrastructure.Outbox;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Infrastructure;

/// <summary>Unit tests for OutboxEmitter implementation.</summary>
public sealed class OutboxEmitterTests
{
    [Fact]
    public void OutboxEmitter_ImplementsInterface()
    {
        // Assert
        typeof(OutboxEmitter).Should().BeAssignableTo<LandingPageService.Application.Interfaces.Messaging.IOutboxEmitter>();
    }
}
