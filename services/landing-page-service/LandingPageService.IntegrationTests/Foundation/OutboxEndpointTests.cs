// filepath: LandingPageService.IntegrationTests/Foundation/OutboxEndpointTests.cs
// purpose:  0T.7 + 0T.8 - the outbox endpoints auth-gate and return the 5-field wire shape

using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using LandingPageService.Application.Interfaces.Messaging;
using LandingPageService.Infrastructure.Persistence;
using LandingPageService.Infrastructure.Resilience;
using Microsoft.Extensions.DependencyInjection;

namespace LandingPageService.IntegrationTests.Foundation;

/// <summary>0T.7 and 0T.8 - the pending wire shape and the API-key gate.</summary>
public sealed class OutboxEndpointTests : IntegrationTestBase
{
    private async Task SeedOneOutboxRowAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var emitter = scope.ServiceProvider.GetRequiredService<IOutboxEmitter>();

        await db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            await emitter.EmitAsync(
                userId: Guid.NewGuid(),
                userType: "admin",
                eventType: "landing.intro.created",
                routingKey: "landing.intro.created",
                payload: new { note = "0T7" },
                priority: "normal",
                ct: CancellationToken.None);

            await db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task Pending_returns_401_without_api_key()
    {
        var response = await Client.GetAsync("/api/v1/outbox/pending");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Pending_returns_200_with_api_key()
    {
        SetApiKeyHeader(Client);

        var response = await Client.GetAsync("/api/v1/outbox/pending?consumer=notification-service");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Pending_response_has_exactly_5_fields_per_message()
    {
        await SeedOneOutboxRowAsync();

        SetApiKeyHeader(Client);
        var response = await Client.GetAsync("/api/v1/outbox/pending?consumer=notification-service");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        root.TryGetProperty("messages", out var messages).Should().BeTrue();
        root.TryGetProperty("count", out var count).Should().BeTrue();
        count.GetInt32().Should().Be(1);

        messages.GetArrayLength().Should().Be(1);

        var message = messages[0];
        var propertyCount = 0;
        foreach (var prop in message.EnumerateObject()) { propertyCount++; }
        propertyCount.Should().Be(5);

        message.TryGetProperty("id", out _).Should().BeTrue();
        message.TryGetProperty("eventType", out _).Should().BeTrue();
        message.TryGetProperty("routingKey", out _).Should().BeTrue();
        message.TryGetProperty("payload", out _).Should().BeTrue();
        message.TryGetProperty("createdAt", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Ack_without_api_key_is_rejected()
    {
        var json = "{\"messageIds\":[]}";
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await Client.PostAsync("/api/v1/outbox/ack", content);

        // POST is a CSRF-protected method, but the test client sends no Origin header and
        // AllowMissingOrigin=true lets it through. The request is then rejected by the
        // X-Api-Key check in the controller (401) or, if CSRF protection is active in a
        // non-dev environment, by the origin/CSRF middleware (403). Either is a rejection;
        // the assertion records the pipeline actual behavior.
        response.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }
}
