// filepath: LandingPageService.IntegrationTests/Foundation/InboxDedupTests.cs
// purpose:  0T.6 - verifies InboxProcessor dedups on event_id via ON CONFLICT

using FluentAssertions;
using LandingPageService.Application.Interfaces.Messaging;
using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LandingPageService.IntegrationTests.Foundation;

/// <summary>0T.6 - the same event_id inserted twice yields one row.</summary>
public sealed class InboxDedupTests : IntegrationTestBase
{
    [Fact]
    public async Task InsertIfNotExists_dedups_on_event_id()
    {
        var eventId = Guid.NewGuid();

        bool firstInsert;
        bool secondInsert;

        using (var scope = Factory.Services.CreateScope())
        {
            var inbox = scope.ServiceProvider.GetRequiredService<IInboxProcessor>();

            var first = new InboxMessage
            {
                Id = Guid.NewGuid(),
                EventId = eventId,
                EventType = "admin.loggedin",
                RoutingKey = "admin.loggedin",
                SourceService = "auth-service",
                Payload = "{\"note\":\"0T6\"}",
                ReceivedAt = DateTime.UtcNow,
                Processed = false,
                RetryCount = 0,
                CreatedAt = DateTime.UtcNow
            };

            firstInsert = await inbox.InsertIfNotExistsAsync(first, CancellationToken.None);

            var duplicate = new InboxMessage
            {
                Id = Guid.NewGuid(),
                EventId = eventId,
                EventType = "admin.loggedin",
                RoutingKey = "admin.loggedin",
                SourceService = "auth-service",
                Payload = "{\"note\":\"0T6-duplicate\"}",
                ReceivedAt = DateTime.UtcNow,
                Processed = false,
                RetryCount = 0,
                CreatedAt = DateTime.UtcNow
            };

            secondInsert = await inbox.InsertIfNotExistsAsync(duplicate, CancellationToken.None);
        }

        firstInsert.Should().BeTrue();
        secondInsert.Should().BeFalse();

        using (var freshScope = Factory.Services.CreateScope())
        {
            var freshDb = freshScope.ServiceProvider.GetRequiredService<AppDbContext>();

            var count = await freshDb.InboxMessages
                .AsNoTracking()
                .CountAsync(m => m.EventId == eventId);

            count.Should().Be(1);
        }
    }
}
