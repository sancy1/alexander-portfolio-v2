// filepath: LandingPageService.Tests/UnitTests/Persistence/AppDbContextTests.cs
// layer:    Tests / UnitTests / Persistence
// purpose:  Unit tests for AppDbContext

using FluentAssertions;
using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Persistence;

/// <summary>Unit tests for AppDbContext.</summary>
public sealed class AppDbContextTests
{
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly AppDbContext _context;

    public AppDbContextTests()
    {
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        
        _context = new AppDbContext(_options);
    }

    [Fact]
    public void AppDbContext_CanBeCreated()
    {
        // Assert
        _context.Should().NotBeNull();
    }

    [Fact]
    public void AppDbContext_HasOutboxMessagesDbSet()
    {
        // Assert
        _context.OutboxMessages.Should().NotBeNull();
    }

    [Fact]
    public void AppDbContext_HasOutboxMessageConsumersDbSet()
    {
        // Assert
        _context.OutboxMessageConsumers.Should().NotBeNull();
    }

    [Fact]
    public void AppDbContext_HasInboxMessagesDbSet()
    {
        // Assert
        _context.InboxMessages.Should().NotBeNull();
    }

    [Fact]
    public async Task AppDbContext_CanAddOutboxMessage()
    {
        // Arrange
        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = Guid.NewGuid(),
            EventType = "test.event",
            RoutingKey = "test.event",
            Broker = "api",
            SourceService = "landing-page-service",
            Payload = "{}",
            CreatedAt = DateTime.UtcNow
        };

        // Act
        _context.OutboxMessages.Add(message);
        await _context.SaveChangesAsync();

        // Assert
        var saved = await _context.OutboxMessages.FindAsync(message.Id);
        saved.Should().NotBeNull();
        saved!.EventType.Should().Be("test.event");
    }

    [Fact]
    public async Task AppDbContext_CanAddInboxMessage()
    {
        // Arrange
        var message = new InboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = Guid.NewGuid(),
            EventType = "test.event",
            SourceService = "test-service",
            Payload = "{}",
            ReceivedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };

        // Act
        _context.InboxMessages.Add(message);
        await _context.SaveChangesAsync();

        // Assert
        var saved = await _context.InboxMessages.FindAsync(message.Id);
        saved.Should().NotBeNull();
        saved!.EventType.Should().Be("test.event");
    }

    [Fact]
    public async Task AppDbContext_CanAddOutboxMessageConsumer()
    {
        // Arrange
        var outboxMessage = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = Guid.NewGuid(),
            EventType = "test.event",
            RoutingKey = "test.event",
            Broker = "api",
            SourceService = "landing-page-service",
            Payload = "{}",
            CreatedAt = DateTime.UtcNow
        };

        var consumer = new OutboxMessageConsumer
        {
            Id = Guid.NewGuid(),
            OutboxMessageId = outboxMessage.Id,
            ConsumerId = "test-consumer",
            ProcessedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };

        // Act
        _context.OutboxMessages.Add(outboxMessage);
        _context.OutboxMessageConsumers.Add(consumer);
        await _context.SaveChangesAsync();

        // Assert
        var saved = await _context.OutboxMessageConsumers.FindAsync(consumer.Id);
        saved.Should().NotBeNull();
        saved!.ConsumerId.Should().Be("test-consumer");
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
