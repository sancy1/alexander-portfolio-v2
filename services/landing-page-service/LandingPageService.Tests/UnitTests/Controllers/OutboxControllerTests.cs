// filepath: LandingPageService.Tests/UnitTests/Controllers/OutboxControllerTests.cs
// layer:    Tests / UnitTests / Controllers
// purpose:  Unit tests for OutboxController

using FluentAssertions;
using LandingPageService.API.Controllers;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Controllers;

/// <summary>Unit tests for OutboxController.</summary>
public sealed class OutboxControllerTests
{
    [Fact]
    public void OutboxController_ImplementsControllerBase()
    {
        // Assert
        typeof(OutboxController).Should().BeAssignableTo<Microsoft.AspNetCore.Mvc.ControllerBase>();
    }
}
