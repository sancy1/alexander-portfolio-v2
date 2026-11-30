// File: BlogService.IntegrationTests/FeatureTests.cs
// layer:    IntegrationTests
// purpose:  S43 — service-level integration tests for the B-sprint features
//           (search, engagement, moderation, achievements, collections)
//           against real Postgres via Testcontainers.

using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Outbox;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Security;
using BlogService.Infrastructure.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.PostgreSql;

namespace BlogService.IntegrationTests;

public sealed class FeatureTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine").Build();
    private AppDbContext _db = null!;
    private PostService _posts = null!;
    private EngagementService _engagement = null!;
    private CommentService _comments = null!;
    private ModerationService _moderation = null!;
    private AchievementService _achievements = null!;
    private CollectionService _collections = null!;

    public async Task InitializeAsync()
    {
        await _pg.StartAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_pg.GetConnectionString())
            .Options;
        _db = new AppDbContext(options);
        await _db.Database.MigrateAsync();

        var outbox = new OutboxEmitter(_db, new StubCorrelation(), NullLogger<OutboxEmitter>.Instance);
        var sanitizer = new HtmlContentSanitizer();
        _posts = new PostService(_db, outbox, sanitizer, NullLogger<PostService>.Instance);
        _engagement = new EngagementService(_db, outbox);
        _comments = new CommentService(_db, sanitizer, outbox);
        _moderation = new ModerationService(_db, outbox);
        _achievements = new AchievementService(_db);
        _collections = new CollectionService(_db);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _pg.DisposeAsync();
    }

    private async Task<Post> PublishedPostAsync(Guid authorId, string title, string body)
    {
        var post = await _posts.CreateDraftAsync(authorId, title, null, $"<p>{body}</p>", null, null);
        var published = await _posts.TransitionAsync(post.Id, authorId, false, "published", null);
        published.Should().NotBeNull();
        return published!;
    }

    [Fact]
    public async Task Search_FindsPublishedPost_ByFullText()
    {
        var author = Guid.NewGuid();
        await PublishedPostAsync(author, "Kubernetes Deep Dive", "<p>container orchestration notes</p>");

        var result = await _posts.SearchPublishedAsync("kubernetes", 1, 10, null, null);
        result.Should().NotBeNull();
        result!.Value.Total.Should().Be(1);
        result.Value.Items[0].Title.Should().Be("Kubernetes Deep Dive");
    }

    [Fact]
    public async Task Search_DoesNotReturnDrafts()
    {
        var author = Guid.NewGuid();
        await _posts.CreateDraftAsync(author, "Secret Draft Kubernetes", null, "<p>x</p>", null, null);

        var result = await _posts.SearchPublishedAsync("kubernetes", 1, 10, null, null);
        result.Should().BeNull(); // no published match → null
    }

    [Fact]
    public async Task SuggestTitles_ReturnsSimilarTitles()
    {
        var author = Guid.NewGuid();
        await PublishedPostAsync(author, "Kubernetes Deep Dive", "<p>x</p>");

        var suggestions = await _posts.SuggestTitlesAsync("kubernets", 5);
        suggestions.Should().Contain("Kubernetes Deep Dive");
    }

    [Fact]
    public async Task Engagement_AllFiveReactionTypes_Work()
    {
        var author = Guid.NewGuid();
        var reader = Guid.NewGuid();
        var post = await PublishedPostAsync(author, "Reaction Test", "<p>body</p>");

        foreach (var type in new[] { "like", "dislike", "love", "helpful", "not_helpful" })
        {
            var result = await _engagement.ReactAsync(post.Id, reader, type);
            result.Should().NotBeNull();
        }
        // Final reaction wins — not_helpful is the last set.
        var final = await _engagement.ReactAsync(post.Id, reader, "love");
        final!.Value.Mine.Should().Be("love");
    }

    [Fact]
    public async Task Comment_Pin_Edit_And_Search_Work()
    {
        var author = Guid.NewGuid();
        var commenter = Guid.NewGuid();
        var post = await PublishedPostAsync(author, "Comment Test", "<p>body</p>");

        var comment = await _comments.AddAsync(post.Id, commenter, "<p>great post about kubernetes</p>", null);
        comment.Should().NotBeNull();

        (await _comments.PinAsync(comment!.Id, author, false, false, true)).Should().BeTrue();
        var pinned = await _comments.ListForPostAsync(post.Id);
        pinned[0].IsPinned.Should().BeTrue();

        (await _comments.EditAsync(comment.Id, commenter, "<p>edited kubernetes comment</p>")).Should().BeTrue();
        comment.EditedAt.Should().NotBeNull();

        var search = await _comments.SearchAsync("kubernetes", post.Id, 1, 10);
        search.Should().NotBeNull();
        search!.Value.Total.Should().Be(1);
    }

    [Fact]
    public async Task Moderation_Block_And_Unblock_Work()
    {
        var blocker = Guid.NewGuid();
        var blocked = Guid.NewGuid();

        // BlockedUsers requires both to be blog members.
        _db.BlogMembers.Add(new BlogMember { Id = blocker, Username = "blocker", NormalizedUsername = "blocker", Status = "active", CreatedAt = DateTime.UtcNow });
        _db.BlogMembers.Add(new BlogMember { Id = blocked, Username = "blocked", NormalizedUsername = "blocked", Status = "active", CreatedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();

        (await _moderation.BlockAsync(blocker, blocked)).Should().BeTrue();
        (await _moderation.BlockedIdsAsync(blocker)).Should().Contain(blocked);
        (await _moderation.UnblockAsync(blocker, blocked)).Should().BeTrue();
        (await _moderation.BlockedIdsAsync(blocker)).Should().NotContain(blocked);
    }

    [Fact]
    public async Task Achievements_Evaluate_And_List()
    {
        var author = Guid.NewGuid();
        await PublishedPostAsync(author, "First Post", "<p>hello</p>");
        await PublishedPostAsync(author, "Second Post", "<p>world</p>");

        var earned = await _achievements.EvaluateAsync(author);
        earned.Should().NotBeEmpty(); // posts>=1 / posts>=2 style achievements seeded

        var list = await _achievements.ListForUserAsync(author);
        list.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Collections_RecordRead_WithProgress()
    {
        var reader = Guid.NewGuid();
        var author = Guid.NewGuid();
        var post = await PublishedPostAsync(author, "Reading Test", "<p>long article</p>");

        await _collections.RecordReadAsync(reader, post.Id, 25);
        var history = await _db.ReadingHistory.FindAsync([reader, post.Id]);
        history.Should().NotBeNull();
        history!.Progress.Should().Be(25);
        history.ReadCount.Should().Be(1);

        (await _collections.UpdateProgressAsync(reader, post.Id, 80)).Should().BeTrue();
        (await _db.ReadingHistory.FindAsync([reader, post.Id]))!.Progress.Should().Be(80);
        (await _db.ReadingHistory.FindAsync([reader, post.Id]))!.ReadCount.Should().Be(1); // no bump
    }

    private sealed class StubCorrelation : ICorrelationContext
    {
        public string? CurrentId => null;
    }
}
