// File: ActivityService.Tests/LinkResolverTests.cs
// Purpose: Unit tests for deep-link resolution.

using System.Text.Json;
using ActivityService.Infrastructure.Events;
using FluentAssertions;
using Xunit;

namespace ActivityService.Tests;

public class LinkResolverTests
{
    private static JsonElement Payload(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [Fact]
    public void Post_prefers_slug_over_id()
    {
        var link = LinkResolver.Resolve("post", "p1", "Title", "blog-service",
            Payload("""{"slug":"my-post","postSlug":"my-post"}"""));
        link.Should().Be("/blog/my-post");
    }

    [Fact]
    public void Post_falls_back_to_id_without_slug()
    {
        var link = LinkResolver.Resolve("post", "p1", "Title", "blog-service", null);
        link.Should().Be("/blog/p1");
    }

    [Fact]
    public void Comment_links_to_post_slug()
    {
        var link = LinkResolver.Resolve("comment", "c1", null, "blog-service",
            Payload("""{"postSlug":"scaling-apis"}"""));
        link.Should().Be("/blog/scaling-apis");
    }

    [Fact]
    public void Entry_links_to_record_with_section_hint()
    {
        var link = LinkResolver.Resolve("entry", "e1", null, "record-service",
            Payload("""{"section":"experience"}"""));
        link.Should().Be("/record?section=experience");
    }

    [Fact]
    public void Entry_without_section_falls_back_to_record_root()
    {
        LinkResolver.Resolve("entry", "e1", null, "record-service", null)
            .Should().Be("/record");
    }

    [Fact]
    public void Draft_and_media_have_static_links()
    {
        LinkResolver.Resolve("draft", "d1", null, "ai-studio", null).Should().Be("/studio");
        LinkResolver.Resolve("media", "m1", null, "record-service", null).Should().Be("/record/media");
    }

    [Fact]
    public void Unknown_target_type_returns_null()
    {
        LinkResolver.Resolve("widget", "w1", null, "x", null).Should().BeNull();
        LinkResolver.Resolve(null, "w1", null, "x", null).Should().BeNull();
    }
}
