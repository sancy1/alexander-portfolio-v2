// filepath: LandingPageService.Tests/UnitTests/Controllers/AnalyticsControllerTests.cs
// layer:    Tests / UnitTests / Controllers
// purpose:  Unit tests for AnalyticsController

using FluentAssertions;
using LandingPageService.API.Controllers;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Controllers;

/// <summary>Unit tests for AnalyticsController.</summary>
public sealed class AnalyticsControllerTests
{
    [Fact]
    public void AnalyticsController_ImplementsControllerBase()
    {
        // Assert
        typeof(AnalyticsController).Should().BeAssignableTo<Microsoft.AspNetCore.Mvc.ControllerBase>();
    }
}
