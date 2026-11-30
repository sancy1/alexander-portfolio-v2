// File: ActivityService.Tests/EventClassifierTests.cs
// Purpose: Unit tests for the event → activity classification table.

using System.Text.Json;
using ActivityService.Infrastructure.Events;
using FluentAssertions;
using Xunit;

namespace ActivityService.Tests;

public class EventClassifierTests
{
    private static JsonElement Payload(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [Fact]
    public void Post_published_maps_to_writing()
    {
        var c = EventClassifier.Classify(
            "blog.post.published", "blog-service",
            Payload("""{"postId":"p1","title":"Hello World","category":"Tech"}"""));

        c.Category.Should().Be("writing");
        c.Subtype.Should().Be("post_published");
        c.Title.Should().Be("Published \"Hello World\"");
        c.Meta.Should().Be("Tech");
        c.TargetType.Should().Be("post");
        c.TargetId.Should().Be("p1");
    }

    [Fact]
    public void Comment_created_is_recipient_side()
    {
        var c = EventClassifier.Classify(
            "blog.comment.created", "blog-service",
            Payload("""{"commentId":"c1","postId":"p1","postTitle":"My Post"}"""));

        c.Subtype.Should().Be("comment_received");
        c.Title.Should().Be("New comment on \"My Post\"");
    }

    [Fact]
    public void Comment_posted_is_actor_side()
    {
        var c = EventClassifier.Classify(
            "blog.comment.posted", "blog-service",
            Payload("""{"commentId":"c1","postId":"p1","postTitle":"My Post"}"""));

        c.Subtype.Should().Be("comment_posted");
        c.Title.Should().Be("Replied on \"My Post\"");
    }

    [Fact]
    public void Reaction_author_vs_actor_split()
    {
        var author = EventClassifier.Classify(
            "blog.post.reaction", "blog-service",
            Payload("""{"postId":"p1","type":"like"}"""));
        var actor = EventClassifier.Classify(
            "blog.post.reacted", "blog-service",
            Payload("""{"postId":"p1","postTitle":"T","type":"like"}"""));

        author.Subtype.Should().Be("reaction_received");
        actor.Subtype.Should().Be("reacted");
    }

    [Fact]
    public void Ai_generation_uses_flat_payload_fields()
    {
        var c = EventClassifier.Classify(
            "ai.generation.completed", "ai-studio",
            Payload("""{"jobId":"j1","userId":"u","provider":"openai","model":"gpt-4"}"""));

        c.Category.Should().Be("ai");
        c.Subtype.Should().Be("ai_generation");
        c.Meta.Should().Be("openai · gpt-4");
        c.TargetType.Should().Be("draft");
    }

    [Fact]
    public void Record_media_events_map()
    {
        var up = EventClassifier.Classify(
            "record.media.uploaded", "record-service",
            Payload("""{"assetId":"a1","fileName":"cv.pdf"}"""));
        up.Subtype.Should().Be("media_uploaded");
        up.Title.Should().Be("Uploaded \"cv.pdf\"");
    }

    [Fact]
    public void Unknown_event_falls_back_to_unmapped_never_dropped()
    {
        var c = EventClassifier.Classify("some.new.event", "future-service", null);

        c.Category.Should().Be("system");
        c.Subtype.Should().Be("unmapped");
        c.Title.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Missing_placeholders_are_stripped()
    {
        var c = EventClassifier.Classify(
            "record.entry.updated", "record-service",
            Payload("""{"entryId":"e1","section":"experience"}"""));

        c.Title.Should().Be("Updated an entry in experience");
        c.Title.Should().NotContain("{");
    }
}
