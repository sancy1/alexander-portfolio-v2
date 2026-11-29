// File: BlogService.Tests/ApiKeyRateLimitServiceTests.cs
// layer:    Tests
// purpose:  S30 — tier limits, deny decision, escalation suspension.

using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace BlogService.Tests;

public sealed class ApiKeyRateLimitServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ApiKeyService _apiKeys;

    public ApiKeyRateLimitServiceTests()
    {
        Environment.SetEnvironmentVariable("API_KEY_PEPPER",
            "00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff");
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        _db = new AppDbContext(options);
        _apiKeys = new ApiKeyService(_db, new ConfigurationBuilder().Build());
    }

    public void Dispose() => _db.Dispose();

    private sealed class FakeLimiter : IRateLimiter
    {
        private readonly Func<string, bool> _allow;
        public FakeLimiter(Func<string, bool> allow) => _allow = allow;
        public Task<bool> TryAcquireAsync(string scope, string key, int max, TimeSpan window, CancellationToken ct = default)
            => Task.FromResult(_allow(scope));
    }

    private ApiKeyRateLimitService Svc(IRateLimiter limiter)
        => new(limiter, _apiKeys, null!, new ConfigurationBuilder().Build(),
               NullLogger<ApiKeyRateLimitService>.Instance);

    private static ApiKey Key(string tier = "free") => new()
    {
        Id = Guid.NewGuid(), UserId = Guid.NewGuid(), Name = "k",
        RateLimitTier = tier, Status = "active",
        Scopes = new List<ApiKeyScope>(), IpRules = new List<ApiKeyIpRule>(),
    };

    [Fact]
    public void ForTier_MapsSpecValues()
    {
        ApiKeyRateLimitService.ForTier("free").PerMinute.Should().Be(60);
        ApiKeyRateLimitService.ForTier("standard").PerMinute.Should().Be(300);
        ApiKeyRateLimitService.ForTier("trusted").PerDay.Should().Be(100_000);
        ApiKeyRateLimitService.ForTier("bogus").PerMinute.Should().Be(60); // falls back to free
        ApiKeyRateLimitService.ForTier(null).PerMinute.Should().Be(60);
    }

    [Fact]
    public async Task CheckAsync_Allows_WhenUnderLimits()
    {
        var svc = Svc(new FakeLimiter(_ => true));
        var d = await svc.CheckAsync(Key(), "1.2.3.4", "GET", "/api/v1/external/posts");
        d.Allowed.Should().BeTrue();
    }

    [Fact]
    public async Task CheckAsync_Denies_WhenKeyMinuteExceeded()
    {
        var svc = Svc(new FakeLimiter(scope => scope != "key-min"));
        var d = await svc.CheckAsync(Key(), "1.2.3.4", "GET", "/api/v1/external/posts");
        d.Allowed.Should().BeFalse();
        d.LimitName.Should().Be("key_per_minute");
        d.RetryAfterSeconds.Should().Be(60);
    }

    [Fact]
    public async Task CheckAsync_Denies_WhenUserQuotaExceeded_AcrossKeys()
    {
        var svc = Svc(new FakeLimiter(scope => scope != "user-min"));
        var d = await svc.CheckAsync(Key(), "1.2.3.4", "GET", "/api/v1/external/posts");
        d.Allowed.Should().BeFalse();
        d.LimitName.Should().Be("user_per_minute");
    }

    [Fact]
    public async Task CheckAsync_Denies_WhenIpExceeded()
    {
        var svc = Svc(new FakeLimiter(scope => scope != "ip-min"));
        var d = await svc.CheckAsync(Key(), "1.2.3.4", "GET", "/api/v1/external/posts");
        d.LimitName.Should().Be("ip_per_minute");
    }

    [Fact]
    public async Task CheckAsync_ExpensiveOp_UsesStricterLimit()
    {
        var svc = Svc(new FakeLimiter(scope => scope != "expensive"));
        var d = await svc.CheckAsync(Key(), "1.2.3.4", "POST", "/api/v1/external/media");
        d.LimitName.Should().Be("expensive_op");
    }

    [Fact]
    public async Task Escalation_10HitsIn5Min_SuspendsKey15Min()
    {
        // Deny key-min + esc-5m (escalation window exhausted), allow esc-1h.
        var svc = Svc(new FakeLimiter(scope => scope is not ("key-min" or "esc-5m")));
        var key = Key();
        _db.ApiKeys.Add(key);
        await _db.SaveChangesAsync();

        await svc.CheckAsync(key, "1.2.3.4", "GET", "/api/v1/external/posts");

        var stored = await _db.ApiKeys.FirstAsync(k => k.Id == key.Id);
        stored.Status.Should().Be("suspended");
        stored.SuspensionReason.Should().Contain("rate_limit_escalation");
    }

    [Fact]
    public async Task Escalation_SingleHit_DoesNotSuspend()
    {
        var svc = Svc(new FakeLimiter(scope => scope != "key-min")); // esc windows allowed
        var key = Key();
        _db.ApiKeys.Add(key);
        await _db.SaveChangesAsync();

        await svc.CheckAsync(key, "1.2.3.4", "GET", "/api/v1/external/posts");

        var stored = await _db.ApiKeys.FirstAsync(k => k.Id == key.Id);
        stored.Status.Should().Be("active");
    }
}
