// filepath: BlogService.Infrastructure/Persistence/AppDbContext.cs
// Purpose: DbContext for blog-service. Schema-isolated to "blog" — no cross-schema
//          foreign keys; auth references are logical UUIDs only (platform decision D1).

using System.Reflection;
using Microsoft.EntityFrameworkCore;
using BlogService.Domain.Entities;

namespace BlogService.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Outbox entities (M01 — contract mirror of blog.outbox_*)
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<OutboxMessageConsumer> OutboxMessageConsumers => Set<OutboxMessageConsumer>();

    // Inbox + member projection (M02 — auth event consumption)
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<BlogMember> BlogMembers => Set<BlogMember>();

    // Core content (S07 — posts + taxonomy)
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<PostTag> PostTags => Set<PostTag>();
    public DbSet<PostVersion> PostVersions => Set<PostVersion>();

    // Engagement (S22 — reactions, bookmarks, follows, shares)
    public DbSet<PostReaction> PostReactions => Set<PostReaction>();
    public DbSet<CommentReaction> CommentReactions => Set<CommentReaction>();
    public DbSet<Share> Shares => Set<Share>();
    public DbSet<Bookmark> Bookmarks => Set<Bookmark>();
    public DbSet<Follow> Follows => Set<Follow>();

    // Comments (S23)
    public DbSet<Comment> Comments => Set<Comment>();

    // Collections + reading history (S25)
    public DbSet<Collection> Collections => Set<Collection>();
    public DbSet<CollectionItem> CollectionItems => Set<CollectionItem>();
    public DbSet<ReadingHistory> ReadingHistory => Set<ReadingHistory>();

    // Newsletter (S21)
    public DbSet<NewsletterSubscription> NewsletterSubscriptions => Set<NewsletterSubscription>();

    // Reports + moderation (S24)
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ModerationAction> ModerationActions => Set<ModerationAction>();
    public DbSet<BlockedUser> BlockedUsers => Set<BlockedUser>();

    // Achievements (S26)
    public DbSet<Achievement> Achievements => Set<Achievement>();
    public DbSet<UserAchievement> UserAchievements => Set<UserAchievement>();

    // User settings (S26)
    public DbSet<UserSettings> UserSettings => Set<UserSettings>();

    // Developer API keys (S28/S29)
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<ApiKeyScope> ApiKeyScopes => Set<ApiKeyScope>();
    public DbSet<ApiKeyUsageDaily> ApiKeyUsageDaily => Set<ApiKeyUsageDaily>();
    public DbSet<ApiKeyAuditLog> ApiKeyAuditLogs => Set<ApiKeyAuditLog>();
    public DbSet<ApiKeyIpRule> ApiKeyIpRules => Set<ApiKeyIpRule>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    // Media (S29 — ImageKit-hosted assets)
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<PostMedia> PostMedia => Set<PostMedia>();
    public DbSet<ScheduledPublication> ScheduledPublications => Set<ScheduledPublication>();
    public DbSet<AnalyticsEvent> AnalyticsEvents => Set<AnalyticsEvent>();
    public DbSet<PostStatsDaily> PostStatsDaily => Set<PostStatsDaily>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Automatically applies all IEntityTypeConfiguration<T> classes in this assembly.
        modelBuilder.HasDefaultSchema("blog");
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
