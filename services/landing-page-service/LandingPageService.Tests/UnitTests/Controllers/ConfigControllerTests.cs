// filepath: LandingPageService.Tests/UnitTests/Controllers/ConfigControllerTests.cs
// layer:    Tests / UnitTests / Controllers
// purpose:  Unit tests for ConfigController

using FluentAssertions;
using LandingPageService.API.Controllers;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Controllers;

/// <summary>Unit tests for ConfigController.</summary>
public sealed class ConfigControllerTests
{
    [Fact]
    public void ConfigController_ImplementsControllerBase()
    {
        // Assert
        typeof(ConfigController).Should().BeAssignableTo<Microsoft.AspNetCore.Mvc.ControllerBase>();
    }
}
