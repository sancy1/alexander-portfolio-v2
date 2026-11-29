// File: BlogService.Tests/IdempotencyServiceTests.cs
// layer:    Tests
// purpose:  S29 — idempotent replay + 24h expiry (EF InMemory).

using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BlogService.Tests;

public sealed class IdempotencyServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly IdempotencyService _service;
    private readonly Guid _userId = Guid.NewGuid();

    public IdempotencyServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(options);
        _service = new IdempotencyService(_db);
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Store_ThenReplay_ReturnsStoredResponse()
    {
        await _service.StoreAsync(_userId, "key-1", "POST /api/v1/external/posts", 201, new { id = "abc" });
        var replay = await _service.TryReplayAsync(_userId, "key-1", "POST /api/v1/external/posts");
        replay.Should().NotBeNull();
        replay!.Value.Status.Should().Be(201);
        replay.Value.Body.Should().Contain("abc");
    }

    [Fact]
    public async Task Replay_DifferentUserOrRoute_Misses()
    {
        await _service.StoreAsync(_userId, "key-1", "POST /api/v1/external/posts", 201, new { });
        (await _service.TryReplayAsync(Guid.NewGuid(), "key-1", "POST /api/v1/external/posts")).Should().BeNull();
        (await _service.TryReplayAsync(_userId, "key-1", "POST /api/v1/external/comments")).Should().BeNull();
        (await _service.TryReplayAsync(_userId, "key-2", "POST /api/v1/external/posts")).Should().BeNull();
    }

    [Fact]
    public async Task Replay_ExpiredRecord_Misses()
    {
        await _service.StoreAsync(_userId, "key-1", "POST /x", 200, new { });
        var record = await _db.IdempotencyRecords.FirstAsync();
        record.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await _db.SaveChangesAsync();
        (await _service.TryReplayAsync(_userId, "key-1", "POST /x")).Should().BeNull();
    }

    [Fact]
    public async Task Store_SameKeyTwice_Upserts()
    {
        await _service.StoreAsync(_userId, "key-1", "POST /x", 200, new { v = 1 });
        await _service.StoreAsync(_userId, "key-1", "POST /x", 201, new { v = 2 });
        (await _db.IdempotencyRecords.CountAsync()).Should().Be(1);
        var replay = await _service.TryReplayAsync(_userId, "key-1", "POST /x");
        replay!.Value.Status.Should().Be(201);
    }
}
