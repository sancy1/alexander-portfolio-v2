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
    public async Task Rotate_Immediate_OldKeyRevokedNewKeyWorks()
    {
        var (oldKey, oldFull) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "posts:read", "posts:create" }, null))!.Value;

        var (newKey, newFull) = (await _service.RotateAsync(oldKey.Id, _userId, false, 0))!.Value;

        newKey.RotatedFromId.Should().Be(oldKey.Id);
        newKey.Scopes.Select(s => s.Scope).Should().BeEquivalentTo("posts:read", "posts:create");
        (await _service.AuthenticateAsync(oldFull)).Should().BeNull();   // revoked
        (await _service.AuthenticateAsync(newFull)).Should().NotBeNull(); // works
    }

    [Fact]
    public async Task Rotate_WithOverlap_OldKeyExpiresSoon()
    {
        var (oldKey, oldFull) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "posts:read" }, null))!.Value;

        await _service.RotateAsync(oldKey.Id, _userId, false, 24);

        var old = await _db.ApiKeys.FirstAsync(k => k.Id == oldKey.Id);
        old.Status.Should().Be("active");
        old.ExpiresAt.Should().BeCloseTo(DateTime.UtcNow.AddHours(24), TimeSpan.FromMinutes(1));
        (await _service.AuthenticateAsync(oldFull)).Should().NotBeNull(); // still valid during overlap
    }

    [Fact]
    public async Task Suspend_ThenResume_KeyRejectedWhileSuspended()
    {
        var (key, full) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "posts:read" }, null))!.Value;

        (await _service.SetSuspendedAsync(key.Id, _userId, false, true, "abuse")).Should().BeTrue();
        (await _service.AuthenticateAsync(full)).Should().BeNull();

        (await _service.SetSuspendedAsync(key.Id, _userId, false, false, null)).Should().BeTrue();
        (await _service.AuthenticateAsync(full)).Should().NotBeNull();
    }

    [Fact]
    public void IpRules_CidrMatching_Works()
    {
        var key = new ApiKey { IpRules = new List<ApiKeyIpRule>() };
        ApiKeyService.IpAllowed(key, System.Net.IPAddress.Parse("1.2.3.4")).Should().BeTrue(); // no rules = allow all

        key.IpRules.Add(new ApiKeyIpRule { Cidr = "10.0.0.0/8" });
        ApiKeyService.IpAllowed(key, System.Net.IPAddress.Parse("10.1.2.3")).Should().BeTrue();
        ApiKeyService.IpAllowed(key, System.Net.IPAddress.Parse("192.168.1.1")).Should().BeFalse();

        key.IpRules.Add(new ApiKeyIpRule { Cidr = "192.168.1.0/24" });
        ApiKeyService.IpAllowed(key, System.Net.IPAddress.Parse("192.168.1.1")).Should().BeTrue();
    }

    [Fact]
    public async Task AddIpRule_ValidatesCidr()
    {
        var (key, _) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "posts:read" }, null))!.Value;
        (await _service.AddIpRuleAsync(key.Id, _userId, false, "10.0.0.0/8")).Should().BeTrue();
        (await _service.AddIpRuleAsync(key.Id, _userId, false, "not-a-cidr")).Should().BeFalse();
        (await _service.AddIpRuleAsync(key.Id, _userId, false, "10.0.0.0/33")).Should().BeFalse();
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

    // ---- S31 security suite ----

    [Fact]
    public async Task BruteForce_100RandomKeys_AllReturnNull_NoEnumeration()
    {
        // Uniform null for every guess — no distinction between unknown key,
        // wrong secret, or malformed format (no enumeration oracle).
        for (var i = 0; i < 100; i++)
        {
            var guess = $"bp_live_{Guid.NewGuid():N}_{Guid.NewGuid():N}";
            (await _service.AuthenticateAsync(guess)).Should().BeNull();
        }
    }

    [Fact]
    public async Task ScopeEscalation_AdminScope_NotGrantable()
    {
        // "admin:all" / "*" are not in AllowedScopes — silently filtered at creation.
        var (key, _) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "posts:read", "admin:all", "*", "media:delete" }, null))!.Value;
        ApiKeyService.HasScope(key, "admin:all").Should().BeFalse();
        ApiKeyService.HasScope(key, "*").Should().BeFalse();
        ApiKeyService.HasScope(key, "media:delete").Should().BeTrue(); // valid scope kept
    }

    [Fact]
    public async Task LeakedKey_RevokedKey_RejectedImmediately()
    {
        var (key, raw) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "posts:read" }, null))!.Value;
        (await _service.AuthenticateAsync(raw)).Should().NotBeNull();
        await _service.RevokeAsync(key.Id, _userId, false, "leaked");
        (await _service.AuthenticateAsync(raw)).Should().BeNull();
    }

    [Fact]
    public async Task TimingCompare_WrongSecretAndUnknownId_BothNull()
    {
        // Both failure modes return null identically — constant-time compare
        // (CryptographicOperations.FixedTimeEquals) prevents timing oracle.
        var (key, raw) = (await _service.CreateAsync(_userId, "k", "live",
            new[] { "posts:read" }, null))!.Value;
        var parsed = ApiKeyService.ParseKey(raw)!.Value;
        var wrongSecret = $"bp_{parsed.Env}_{parsed.PublicKeyId}_{new string('x', 43)}";
        (await _service.AuthenticateAsync(wrongSecret)).Should().BeNull();
        (await _service.AuthenticateAsync($"bp_live_{Guid.NewGuid():N}_{parsed.Secret}")).Should().BeNull();
    }
}
