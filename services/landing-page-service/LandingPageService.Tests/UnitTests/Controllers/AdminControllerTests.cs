// filepath: LandingPageService.Tests/UnitTests/Controllers/AdminControllerTests.cs
// layer:    Tests / UnitTests / Controllers
// purpose:  Unit tests for AdminController

using FluentAssertions;
using LandingPageService.API.Controllers;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Controllers;

/// <summary>Unit tests for AdminController.</summary>
public sealed class AdminControllerTests
{
    [Fact]
    public void AdminController_ImplementsControllerBase()
    {
        // Assert
        typeof(AdminController).Should().BeAssignableTo<Microsoft.AspNetCore.Mvc.ControllerBase>();
    }
}
