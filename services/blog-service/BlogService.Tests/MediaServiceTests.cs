// File: BlogService.Tests/MediaServiceTests.cs
// layer:    Tests
// purpose:  S29 media — filename sanitize + content-type allowlist (no HTTP).

using BlogService.Infrastructure.Services;
using FluentAssertions;

namespace BlogService.Tests;

public sealed class MediaServiceTests
{
    [Theory]
    [InlineData("photo.jpg")]
    [InlineData("my image (1).png")]
    [InlineData("../../etc/passwd")]
    [InlineData("<script>.png")]
    public void SanitizeFileName_StripsUnsafeChars(string input)
    {
        var result = ImageKitService.SanitizeFileName(input);
        result.Should().NotBeNullOrWhiteSpace();
        result.Should().NotContain("/").And.NotContain("\\").And.NotContain("<").And.NotContain(">");
        result.All(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_').Should().BeTrue();
    }

    [Fact]
    public void SanitizeFileName_Empty_GeneratesFallback()
    {
        ImageKitService.SanitizeFileName("").Should().StartWith("upload-");
        ImageKitService.SanitizeFileName("///").Should().StartWith("upload-");
    }

    [Theory]
    [InlineData("image/jpeg", true)]
    [InlineData("image/png", true)]
    [InlineData("image/gif", true)]
    [InlineData("image/webp", true)]
    [InlineData("image/svg+xml", false)]   // XSS vector — excluded
    [InlineData("application/pdf", false)]
    [InlineData("text/html", false)]
    [InlineData(null, false)]
    public void IsAllowedContentType_OnlyRasterImages(string? type, bool expected)
    {
        ImageKitService.IsAllowedContentType(type).Should().Be(expected);
    }
}
