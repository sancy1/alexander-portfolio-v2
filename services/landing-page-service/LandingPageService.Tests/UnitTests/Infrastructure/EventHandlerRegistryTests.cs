// filepath: LandingPageService.Tests/UnitTests/Infrastructure/EventHandlerRegistryTests.cs
// layer:    Tests / UnitTests / Infrastructure
// purpose:  Unit tests for EventHandlerRegistry implementation

using FluentAssertions;
using LandingPageService.Infrastructure.Events;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Infrastructure;

/// <summary>Unit tests for EventHandlerRegistry implementation.</summary>
public sealed class EventHandlerRegistryTests
{
    [Fact]
    public void EventHandlerRegistry_ImplementsInterface()
    {
        // Assert
        typeof(EventHandlerRegistry).Should().BeAssignableTo<LandingPageService.Application.Interfaces.Events.IEventHandlerRegistry>();
    }
}
