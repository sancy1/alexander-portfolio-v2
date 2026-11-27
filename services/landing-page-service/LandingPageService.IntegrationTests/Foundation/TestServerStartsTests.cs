// filepath: LandingPageService.IntegrationTests/Foundation/TestServerStartsTests.cs
// purpose:  0T.3 - verifies the WebApplicationFactory boots and the app responds

using System.Net;
using FluentAssertions;

namespace LandingPageService.IntegrationTests.Foundation;

/// <summary>0T.3 - the test server initializes and the health endpoint responds.</summary>
public sealed class TestServerStartsTests : IntegrationTestBase
{
    [Fact]
    public async Task Health_endpoint_returns_200()
    {
        var response = await Client.GetAsync("/api/v1/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
