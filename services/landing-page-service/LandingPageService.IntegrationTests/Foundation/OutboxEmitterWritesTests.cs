// filepath: LandingPageService.IntegrationTests/Foundation/OutboxEmitterWritesTests.cs
// purpose:  0T.5 - verifies OutboxEmitter stages one row inside a resilient transaction

using FluentAssertions;
using LandingPageService.Application.Interfaces.Messaging;
using LandingPageService.Infrastructure.Persistence;
using LandingPageService.Infrastructure.Resilience;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LandingPageService.IntegrationTests.Foundation;

/// <summary>0T.5 - the outbox emitter commits exactly one row inside the caller transaction.</summary>
public sealed class OutboxEmitterWritesTests : IntegrationTestBase
{
    [Fact]
    public async Task EmitAsync_stages_and_commits_one_row()
    {
        var userId = Guid.NewGuid();

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var emitter = scope.ServiceProvider.GetRequiredService<IOutboxEmitter>();

            await db.Database.ExecuteInResilientTransactionAsync(async () =>
            {
                await emitter.EmitAsync(
                    userId: userId,
                    userType: "admin",
                    eventType: "landing.intro.created",
                    routingKey: "landing.intro.created",
                    payload: new { testId = "0T5" },
                    priority: "normal",
                    ct: CancellationToken.None);

                await db.SaveChangesAsync();
            });
        }

        using (var freshScope = Factory.Services.CreateScope())
        {
            var freshDb = freshScope.ServiceProvider.GetRequiredService<AppDbContext>();

            var row = await freshDb.OutboxMessages
                .AsNoTracking()
                .SingleAsync(m => m.EventType == "landing.intro.created");

            row.Broker.Should().Be("api");
            row.SourceService.Should().Be("landing-page-service");
            row.IsProcessed.Should().BeFalse();
            row.DeliveryGuarantee.Should().Be("at_least_once");
            row.MaxRetries.Should().Be(5);
            row.Payload.Should().NotBeNullOrWhiteSpace();
            row.Payload.Should().Contain("0T5");
        }
    }
}
