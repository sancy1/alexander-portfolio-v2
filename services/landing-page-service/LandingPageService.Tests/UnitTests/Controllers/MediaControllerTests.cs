// filepath: LandingPageService.Tests/UnitTests/Controllers/MediaControllerTests.cs
// layer:    Tests / UnitTests / Controllers
// purpose:  Unit tests for MediaController

using FluentAssertions;
using LandingPageService.API.Controllers;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Controllers;

/// <summary>Unit tests for MediaController.</summary>
public sealed class MediaControllerTests
{
    [Fact]
    public void MediaController_ImplementsControllerBase()
    {
        // Assert
        typeof(MediaController).Should().BeAssignableTo<Microsoft.AspNetCore.Mvc.ControllerBase>();
    }
}
