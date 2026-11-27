// filepath: LandingPageService.Tests/UnitTests/Controllers/ContentControllerTests.cs
// layer:    Tests / UnitTests / Controllers
// purpose:  Unit tests for ContentController

using FluentAssertions;
using LandingPageService.API.Controllers;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Controllers;

/// <summary>Unit tests for ContentController.</summary>
public sealed class ContentControllerTests
{
    [Fact]
    public void ContentController_ImplementsControllerBase()
    {
        // Assert
        typeof(ContentController).Should().BeAssignableTo<Microsoft.AspNetCore.Mvc.ControllerBase>();
    }
}
