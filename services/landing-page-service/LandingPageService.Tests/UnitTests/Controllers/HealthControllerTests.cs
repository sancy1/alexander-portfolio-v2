// filepath: LandingPageService.Tests/UnitTests/Controllers/HealthControllerTests.cs
// layer:    Tests / UnitTests / Controllers
// purpose:  Unit tests for HealthController

using FluentAssertions;
using LandingPageService.API.Controllers;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Controllers;

/// <summary>Unit tests for HealthController.</summary>
public sealed class HealthControllerTests
{
    [Fact]
    public void HealthController_ImplementsControllerBase()
    {
        // Assert
        typeof(HealthController).Should().BeAssignableTo<Microsoft.AspNetCore.Mvc.ControllerBase>();
    }
}
