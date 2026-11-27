// filepath: LandingPageService.Tests/UnitTests/Interfaces/IInboxProcessorTests.cs
// layer:    Tests / UnitTests / Interfaces
// purpose:  Unit tests for IInboxProcessor interface

using FluentAssertions;
using LandingPageService.Application.Interfaces.Messaging;
using LandingPageService.Domain.Entities;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Interfaces;

/// <summary>Unit tests for IInboxProcessor interface behavior.</summary>
public sealed class IInboxProcessorTests
{
    private sealed class TestInboxProcessor : IInboxProcessor
    {
        private readonly List<InboxMessage> _messages = new();
        private readonly HashSet<Guid> _processedEvents = new();

        public Task<bool> InsertIfNotExistsAsync(InboxMessage message, CancellationToken ct = default)
        {
            if (_messages.Any(m => m.EventId == message.EventId))
            {
                return Task.FromResult(false);
            }

            _messages.Add(message);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<InboxMessage>> GetUnprocessedAsync(int limit, CancellationToken ct = default)
        {
            var unprocessed = _messages
                .Where(m => !m.Processed)
                .OrderBy(m => m.ReceivedAt)
                .Take(limit)
                .ToList();

            return Task.FromResult<IReadOnlyList<InboxMessage>>(unprocessed);
        }

        public Task MarkAsProcessedAsync(Guid eventId, string? error = null, CancellationToken ct = default)
        {
            var message = _messages.FirstOrDefault(m => m.EventId == eventId);
            if (message != null)
            {
                if (error == null)
                {
                    message.Processed = true;
                    message.ProcessedAt = DateTime.UtcNow;
                }
                else
                {
                    message.RetryCount++;
                    message.Error = error;
                }
            }

            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task IInboxProcessor_InsertIfNotExistsAsync_ReturnsTrue_ForNewEvent()
    {
        // Arrange
        var processor = new TestInboxProcessor();
        var message = new InboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "test.event",
            SourceService = "test-service"
        };

        // Act
        var result = await processor.InsertIfNotExistsAsync(message);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public async Task IInboxProcessor_InsertIfNotExistsAsync_ReturnsFalse_ForDuplicateEvent()
    {
        // Arrange
        var processor = new TestInboxProcessor();
        var eventId = Guid.NewGuid();
        
        var message1 = new InboxMessage
        {
            EventId = eventId,
            EventType = "test.event",
            SourceService = "test-service"
        };
        
        var message2 = new InboxMessage
        {
            EventId = eventId,
            EventType = "test.event",
            SourceService = "test-service"
        };

        // Act
        await processor.InsertIfNotExistsAsync(message1);
        var result = await processor.InsertIfNotExistsAsync(message2);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task IInboxProcessor_GetUnprocessedAsync_ReturnsUnprocessedMessages()
    {
        // Arrange
        var processor = new TestInboxProcessor();
        
        var message1 = new InboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "test.event",
            SourceService = "test-service",
            Processed = false,
            ReceivedAt = DateTime.UtcNow.AddMinutes(-5)
        };
        
        var message2 = new InboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "test.event",
            SourceService = "test-service",
            Processed = true,
            ReceivedAt = DateTime.UtcNow.AddMinutes(-3)
        };
        
        var message3 = new InboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "test.event",
            SourceService = "test-service",
            Processed = false,
            ReceivedAt = DateTime.UtcNow.AddMinutes(-1)
        };

        await processor.InsertIfNotExistsAsync(message1);
        await processor.InsertIfNotExistsAsync(message2);
        await processor.InsertIfNotExistsAsync(message3);

        // Act
        var unprocessed = await processor.GetUnprocessedAsync(10);

        // Assert
        unprocessed.Should().HaveCount(2);
        unprocessed.Should().Contain(m => m.EventId == message1.EventId);
        unprocessed.Should().Contain(m => m.EventId == message3.EventId);
        unprocessed.Should().NotContain(m => m.EventId == message2.EventId);
    }

    [Fact]
    public async Task IInboxProcessor_MarkAsProcessedAsync_MarksMessageAsProcessed()
    {
        // Arrange
        var processor = new TestInboxProcessor();
        var eventId = Guid.NewGuid();
        var message = new InboxMessage
        {
            EventId = eventId,
            EventType = "test.event",
            SourceService = "test-service",
            Processed = false
        };

        await processor.InsertIfNotExistsAsync(message);

        // Act
        await processor.MarkAsProcessedAsync(eventId);

        // Assert
        var unprocessed = await processor.GetUnprocessedAsync(10);
        unprocessed.Should().BeEmpty();
    }

    [Fact]
    public async Task IInboxProcessor_MarkAsProcessedAsync_WithError_IncrementsRetryCount()
    {
        // Arrange
        var processor = new TestInboxProcessor();
        var eventId = Guid.NewGuid();
        var message = new InboxMessage
        {
            EventId = eventId,
            EventType = "test.event",
            SourceService = "test-service",
            Processed = false,
            RetryCount = 0
        };

        await processor.InsertIfNotExistsAsync(message);

        // Act
        await processor.MarkAsProcessedAsync(eventId, "Processing failed");

        // Assert
        var unprocessed = await processor.GetUnprocessedAsync(10);
        unprocessed.Should().HaveCount(1);
        unprocessed[0].RetryCount.Should().Be(1);
        unprocessed[0].Error.Should().Be("Processing failed");
    }
}
