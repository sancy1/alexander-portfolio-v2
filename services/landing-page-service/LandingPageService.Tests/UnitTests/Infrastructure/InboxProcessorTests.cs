// filepath: LandingPageService.Tests/UnitTests/Infrastructure/InboxProcessorTests.cs
// layer:    Tests / UnitTests / Infrastructure
// purpose:  Unit tests for InboxProcessor implementation

using FluentAssertions;
using LandingPageService.Infrastructure.Inbox;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Infrastructure;

/// <summary>Unit tests for InboxProcessor implementation.</summary>
public sealed class InboxProcessorTests
{
    [Fact]
    public void InboxProcessor_ImplementsInterface()
    {
        // Assert
        typeof(InboxProcessor).Should().BeAssignableTo<LandingPageService.Application.Interfaces.Messaging.IInboxProcessor>();
    }
}
