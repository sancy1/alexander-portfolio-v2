// File: BlogService.Tests/ContentSanitizerTests.cs
// Purpose: S08 tests — XSS vectors neutralised by HtmlContentSanitizer.

using BlogService.Infrastructure.Security;
using FluentAssertions;

namespace BlogService.Tests;

public sealed class ContentSanitizerTests
{
    private readonly HtmlContentSanitizer _s = new();

    [Theory]
    [InlineData("<script>alert(1)</script><p>hi</p>", "<script", "<p>hi</p>")]
    [InlineData("<img src=x onerror=alert(1)>", "onerror", "")]
    [InlineData("<a href=\"javascript:alert(1)\">x</a>", "javascript:", "<a")]
    [InlineData("<svg onload=alert(1)>", "onload", "")]
    [InlineData("<iframe src=\"https://evil.com\"></iframe>", "iframe", "")]
    [InlineData("<p onclick=\"alert(1)\">x</p>", "onclick", "<p>x</p>")]
    [InlineData("<div style=\"background:url(javascript:alert(1))\">x</div>", "style=", "<div>x</div>")]
    public void Xss_Vectors_Neutralised(string input, string forbidden, string expectedFragment)
    {
        var result = _s.SanitizeHtml(input);
        result.Should().NotContain(forbidden);
        if (!string.IsNullOrEmpty(expectedFragment))
        {
            result.Should().Contain(expectedFragment);
        }
    }

    [Fact]
    public void Allowed_Formatting_Survives()
    {
        var result = _s.SanitizeHtml("<h2>Title</h2><p><strong>bold</strong> and <em>italic</em></p><ul><li>one</li></ul>");
        result.Should().Contain("<h2>Title</h2>");
        result.Should().Contain("<strong>bold</strong>");
        result.Should().Contain("<em>italic</em>");
        result.Should().Contain("<li>one</li>");
    }

    [Fact]
    public void Https_Links_Survive_Javascript_Does_Not()
    {
        var result = _s.SanitizeHtml("<a href=\"https://example.com\">ok</a><a href=\"javascript:alert(1)\">bad</a>");
        result.Should().Contain("https://example.com");
        result.Should().NotContain("javascript:");
    }

    [Fact]
    public void ExtractText_Strips_Tags_And_Decodes()
    {
        var text = _s.ExtractText("<p>Hello <strong>world</strong> &amp; friends</p>");
        text.Should().Be("Hello world & friends");
    }

    [Fact]
    public void Null_And_Empty_Are_Safe()
    {
        _s.SanitizeHtml(null).Should().BeEmpty();
        _s.SanitizeHtml("").Should().BeEmpty();
        _s.ExtractText(null).Should().BeEmpty();
    }
}

public sealed class TocExtractionTests
{
    [Fact]
    public void Extracts_H2_And_H3_Only()
    {
        var html = "<h1>Title</h1><h2>Section A</h2><p>x</p><h3>Sub A1</h3><h4>Deep</h4><h2>Section B</h2>";
        var toc = BlogService.Infrastructure.Services.PostService.ExtractToc(html);
        toc.Should().HaveCount(3);
        toc[0].Level.Should().Be(2);
        toc[0].Text.Should().Be("Section A");
        toc[1].Level.Should().Be(3);
        toc[1].Text.Should().Be("Sub A1");
        toc[2].Text.Should().Be("Section B");
    }

    [Fact]
    public void Strips_Inline_Tags_And_Decodes_Entities()
    {
        var html = "<h2>Part <em>One</em> &amp; Two</h2>";
        var toc = BlogService.Infrastructure.Services.PostService.ExtractToc(html);
        toc.Should().ContainSingle();
        toc[0].Text.Should().Be("Part One & Two");
    }

    [Fact]
    public void Empty_Body_Yields_Empty_Toc()
    {
        BlogService.Infrastructure.Services.PostService.ExtractToc(null).Should().BeEmpty();
        BlogService.Infrastructure.Services.PostService.ExtractToc("<p>no headings</p>").Should().BeEmpty();
    }
}
