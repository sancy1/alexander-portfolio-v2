// filepath: BlogService.Tests/EventEnvelopeTests.cs
// Purpose: Pin the outbox wire contract — the notification-service Go ingestor
//          depends on these exact camelCase field names and the sourceService value.

using System.Text.Json;
using BlogService.Application.Common;
using FluentAssertions;

namespace BlogService.Tests;

public sealed class EventEnvelopeTests
{
    [Fact]
    public void Envelope_Serializes_With_CamelCase_Wire_Names()
    {
        var envelope = new EventEnvelope
        {
            EventType = "blog.post.published",
            UserId = Guid.NewGuid().ToString(),
            UserType = "social-user",
            Priority = "high",
            Payload = new { postId = Guid.NewGuid() }
        };

        var json = JsonSerializer.Serialize(envelope);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        root.GetProperty("eventId").GetString().Should().NotBeNullOrEmpty();
        root.GetProperty("eventType").GetString().Should().Be("blog.post.published");
        root.GetProperty("sourceService").GetString().Should().Be("blog-service");
        root.GetProperty("version").GetString().Should().Be("1.0");
        root.GetProperty("userId").GetString().Should().NotBeNullOrEmpty();
        root.GetProperty("userType").GetString().Should().Be("social-user");
        root.GetProperty("priority").GetString().Should().Be("high");
        root.GetProperty("payload").GetProperty("postId").GetString().Should().NotBeNullOrEmpty();
        root.TryGetProperty("correlationId", out _).Should().BeTrue();
        root.TryGetProperty("causationId", out _).Should().BeTrue();
        root.TryGetProperty("timestamp", out _).Should().BeTrue();
    }

    [Fact]
    public void Envelope_EventId_Is_Guid_Parseable()
    {
        var envelope = new EventEnvelope { EventType = "blog.test.event" };
        Guid.TryParse(envelope.EventId, out var parsed).Should().BeTrue();
        parsed.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void Envelope_SourceService_Is_BlogService()
    {
        var envelope = new EventEnvelope();
        envelope.SourceService.Should().Be("blog-service");
    }
}
