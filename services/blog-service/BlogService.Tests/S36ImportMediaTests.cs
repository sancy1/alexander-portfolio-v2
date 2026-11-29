// File: BlogService.Tests/S36ImportMediaTests.cs
// layer:    Tests
// purpose:  S36 — magic-byte sniffing, SSRF IP guard, URL title/plain-text extraction.

using System.Net;
using System.Text;
using BlogService.Infrastructure.Services;
using FluentAssertions;

namespace BlogService.Tests;

public sealed class S36ImportMediaTests
{
    // ---- magic bytes ----

    private static MemoryStream Bytes(params byte[] b) => new(b);

    [Fact]
    public void Sniff_Png_Matches()
    {
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };
        MediaService.SniffMatches(Bytes(png), "image/png").Should().BeTrue();
        MediaService.SniffMatches(Bytes(png), "image/jpeg").Should().BeFalse();
    }

    [Fact]
    public void Sniff_Jpeg_Matches()
    {
        var jpg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8 };
        MediaService.SniffMatches(Bytes(jpg), "image/jpeg").Should().BeTrue();
        MediaService.SniffMatches(Bytes(jpg), "image/png").Should().BeFalse();
    }

    [Fact]
    public void Sniff_Webp_Matches()
    {
        // RIFF....WEBP
        var webp = new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 };
        MediaService.SniffMatches(Bytes(webp), "image/webp").Should().BeTrue();
    }

    [Fact]
    public void Sniff_ExeDisguisedAsPng_Rejected()
    {
        var exe = Encoding.ASCII.GetBytes("MZ\x90\x00fake-png-content-here");
        MediaService.SniffMatches(new MemoryStream(exe), "image/png").Should().BeFalse();
    }

    [Fact]
    public void Sniff_TooShort_Rejected()
    {
        MediaService.SniffMatches(Bytes(0x89, 0x50), "image/png").Should().BeFalse();
    }

    // ---- SSRF IP guard ----

    [Theory]
    [InlineData("10.0.0.1", false)]
    [InlineData("127.0.0.1", false)]
    [InlineData("192.168.1.1", false)]
    [InlineData("172.16.0.1", false)]
    [InlineData("172.31.255.1", false)]
    [InlineData("169.254.169.254", false)] // cloud metadata
    [InlineData("100.64.0.1", false)]       // CGNAT
    [InlineData("0.0.0.0", false)]
    [InlineData("8.8.8.8", true)]
    [InlineData("1.1.1.1", true)]
    [InlineData("172.15.0.1", true)]        // just outside 172.16/12
    [InlineData("172.32.0.1", true)]        // just outside 172.16/12
    public void IsPublicAddress_BlocksPrivateRanges(string ip, bool expected)
    {
        UrlImportService.IsPublicAddress(IPAddress.Parse(ip)).Should().Be(expected);
    }

    [Fact]
    public void IsPublicAddress_BlocksIpv6Loopback()
    {
        UrlImportService.IsPublicAddress(IPAddress.Parse("::1")).Should().BeFalse();
        UrlImportService.IsPublicAddress(IPAddress.Parse("fe80::1")).Should().BeFalse();
    }

    // ---- extraction helpers ----

    [Fact]
    public void ExtractTitle_FromTitleTag()
    {
        var html = "<html><head><title>My Great Post</title></head><body>x</body></html>";
        UrlImportService.ExtractTitle(html).Should().Be("My Great Post");
    }

    [Fact]
    public void ExtractTitle_FallsBackToH1()
    {
        var html = "<html><body><h1>Heading Title</h1></body></html>";
        UrlImportService.ExtractTitle(html).Should().Be("Heading Title");
    }

    [Fact]
    public void ExtractTitle_None_ReturnsNull()
    {
        UrlImportService.ExtractTitle("<p>no title</p>").Should().BeNull();
    }

    [Fact]
    public void ToPlainText_StripsScriptsAndTags()
    {
        var html = "<html><head><style>body{}</style><script>alert(1)</script></head>" +
                   "<body><h1>Hello</h1><p>World &amp; friends</p></body></html>";
        var text = UrlImportService.ToPlainText(html);
        text.Should().Contain("Hello").And.Contain("World & friends");
        text.Should().NotContain("alert").And.NotContain("<");
    }
}
