// File: BlogService.Tests/ApiKeyServiceTests.cs
// layer:    Tests
// purpose:  S28 — key format, HMAC verify, scope rules, lifecycle (EF InMemory).

using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BlogService.Tests;

public sealed class ApiKeyServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ApiKeyService _service;
    private readonly Guid _userId = Guid.NewGuid();

    public ApiKeyServiceTests()
    {
        Environment.SetEnvironmentVariable("API_KEY_PEPPER",
            "00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff");
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(options);
        var config = new ConfigurationBuilder().Build();
        _service = new ApiKeyService(_db, config);
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public void ParseKey_ValidFormat_ReturnsParts()
    {
        var parsed = ApiKeyService.ParseKey("bp_live_Ab3dEf5hIj7kLm9p_VGVzdFNlY3JldEtleTEyMzQ1Njc4OTAxMjM0NTY3ODkw");
        parsed.Should().NotBeNull();
        parsed!.Value.Env.Should().Be("live");
        parsed.Value.PublicKeyId.Should().Be("Ab3dEf5hIj7kLm9p");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-key")]
    [InlineData("bp_prod_abc123_secret")]
    [InlineData("bp_live_short_sec")]
    public void ParseKey_Malformed_ReturnsNull(string? raw)
    {
        ApiKeyService.ParseKey(raw!).Should().BeNull();
    }

    [Fact]
    public async Task Create_ThenAuthenticate_RoundTrips()
    {
        var (key, fullKey) = (await _service.CreateAsync(_userId, "script", "live",
            new[] { "posts:read", "posts:create" }, null))!.Value;

        fullKey.Should().StartWith("bp_live_");
        key.KeyHash.Should().NotBe(fullKey);
        key.KeyHash.Should().HaveLength(64); // hex HMAC-SHA256

        var auth = await _service.AuthenticateAsync(fullKey);
        auth.Should().NotBeNull();
        auth!.Id.Should().Be(key.Id);
        auth.Scopes.Select(s => s.Scope).Should().BeEquivalentTo("posts:read", "posts:create");
    }

    [Fact]
    public async Task Authenticate_WrongSecret_Rejected()
    {
        var (_, fullKey) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "posts:read" }, null))!.Value;
        var tampered = fullKey[..^4] + "AAAA";
        (await _service.AuthenticateAsync(tampered)).Should().BeNull();
    }

    [Fact]
    public async Task Authenticate_UnknownPublicId_Rejected()
    {
        (await _service.AuthenticateAsync("bp_live_ZZZZZZZZZZZZZZZZ_" + new string('a', 40))).Should().BeNull();
    }

    [Fact]
    public async Task Create_NoValidScopes_DefaultsToPostsRead()
    {
        var (key, _) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "admin:everything", "bogus" }, null))!.Value;
        key.Scopes.Select(s => s.Scope).Should().BeEquivalentTo("posts:read");
    }

    [Fact]
    public async Task Create_ExceedsMaxKeys_Rejected()
    {
        for (var i = 0; i < ApiKeyService.MaxKeysPerUser; i++)
        {
            (await _service.CreateAsync(_userId, $"k{i}", "live", new[] { "posts:read" }, null)).Should().NotBeNull();
        }
        (await _service.CreateAsync(_userId, "overflow", "live", new[] { "posts:read" }, null)).Should().BeNull();
    }

    [Fact]
    public async Task Revoke_KeyNoLongerAuthenticates()
    {
        var (key, fullKey) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "posts:read" }, null))!.Value;
        (await _service.RevokeAsync(key.Id, _userId, false, "done")).Should().BeTrue();
        (await _service.AuthenticateAsync(fullKey)).Should().BeNull();
    }

    [Fact]
    public async Task Revoke_OtherUsersKey_Rejected()
    {
        var (key, _) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "posts:read" }, null))!.Value;
        (await _service.RevokeAsync(key.Id, Guid.NewGuid(), false, null)).Should().BeFalse();
    }

    [Fact]
    public async Task Authenticate_ExpiredKey_Rejected()
    {
        var (key, fullKey) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "posts:read" }, 1))!.Value;
        key.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await _db.SaveChangesAsync();
        (await _service.AuthenticateAsync(fullKey)).Should().BeNull();
    }

    [Fact]
    public void HasScope_ReflectsGrants()
    {
        var key = new ApiKey
        {
            Scopes = new List<ApiKeyScope>
            {
                new() { Scope = "posts:read" }, new() { Scope = "media:upload" }
            }
        };
        ApiKeyService.HasScope(key, "posts:read").Should().BeTrue();
        ApiKeyService.HasScope(key, "posts:delete").Should().BeFalse();
        ApiKeyService.HasScope(key, "admin:all").Should().BeFalse();
    }
}
