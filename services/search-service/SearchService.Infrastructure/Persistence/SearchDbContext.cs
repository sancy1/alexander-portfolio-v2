using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;
using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Persistence;

public class SearchDbContext : DbContext
{
    public SearchDbContext(DbContextOptions<SearchDbContext> options) : base(options)
    {
    }

    public DbSet<SearchDocument> SearchDocuments { get; set; }
    public DbSet<SearchEvent> SearchEvents { get; set; }
    public DbSet<SearchClickEvent> SearchClickEvents { get; set; }
    public DbSet<SearchIndexOutbox> SearchIndexOutbox { get; set; }
    public DbSet<RecentlyViewed> RecentlyViewed { get; set; }
    public DbSet<RecentSearch> RecentSearches { get; set; }
    public DbSet<SearchSynonym> SearchSynonyms { get; set; }
    public DbSet<SearchContentType> SearchContentTypes { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Enable pg_trgm extension for fuzzy matching
        modelBuilder.HasPostgresExtension("pg_trgm");

        // SearchDocument configuration
        modelBuilder.Entity<SearchDocument>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.EntityType, e.EntityId }).IsUnique();
            entity.HasIndex(e => e.Category);
            entity.HasIndex(e => e.Visibility);
            entity.HasIndex(e => e.PublishedAt);
            entity.HasIndex(e => e.SearchVector).HasMethod("gin");
            // Add trigram indexes for fuzzy matching
            entity.HasIndex(e => e.Title).HasMethod("gin").HasOperators("gin_trgm_ops");
            entity.HasIndex(e => e.Description).HasMethod("gin").HasOperators("gin_trgm_ops");
            entity.Property(e => e.Title).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Description).HasColumnType("text");
            entity.Property(e => e.ContentText).HasColumnType("text");
            entity.Property(e => e.Category).HasMaxLength(50).IsRequired();
            entity.Property(e => e.TypeLabel).HasMaxLength(50).IsRequired();
            entity.Property(e => e.UrlPath).HasMaxLength(500).IsRequired();
            entity.Property(e => e.IconKey).HasMaxLength(50);
            entity.Property(e => e.Visibility).HasMaxLength(20).IsRequired();
            entity.Property(e => e.PopularityScore).HasPrecision(5, 2);
            entity.Property(e => e.Keywords).HasColumnType("text[]");
            entity.Property(e => e.Tags).HasColumnType("text[]");
            entity.Property(e => e.SearchVector).HasColumnType("tsvector");
        });

        // SearchEvent configuration
        modelBuilder.Entity<SearchEvent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.NormalizedQuery);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => e.UserId);
            entity.Property(e => e.NormalizedQuery).HasMaxLength(500).IsRequired();
            entity.Property(e => e.CategoryFilter).HasMaxLength(50);
            entity.Property(e => e.SessionId).HasMaxLength(100);
        });

        // SearchClickEvent configuration
        modelBuilder.Entity<SearchClickEvent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.SearchEventId);
            entity.HasIndex(e => e.DocumentId);
            entity.HasOne(e => e.SearchEvent)
                .WithMany()
                .HasForeignKey(e => e.SearchEventId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Document)
                .WithMany()
                .HasForeignKey(e => e.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // SearchIndexOutbox configuration
        modelBuilder.Entity<SearchIndexOutbox>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => new { e.EntityType, e.EntityId });
            entity.Property(e => e.EntityType).HasMaxLength(50).IsRequired();
            entity.Property(e => e.Operation).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Status).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Payload).HasColumnType("jsonb");
            entity.Property(e => e.LastError).HasColumnType("text");
        });

        // RecentlyViewed configuration
        modelBuilder.Entity<RecentlyViewed>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.UserId, e.ViewedAt }).IsDescending(false, true);
            entity.HasIndex(e => new { e.SessionId, e.ViewedAt }).IsDescending(false, true);
            entity.HasIndex(e => e.DocumentId);
            entity.HasOne(e => e.Document)
                .WithMany()
                .HasForeignKey(e => e.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // RecentSearch configuration
        modelBuilder.Entity<RecentSearch>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.UserId, e.NormalizedQuery }).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.LastSearchedAt }).IsDescending(false, true);
            entity.Property(e => e.NormalizedQuery).HasMaxLength(500).IsRequired();
        });

        // SearchSynonym configuration
        modelBuilder.Entity<SearchSynonym>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Term);
            entity.HasIndex(e => e.IsActive);
            entity.Property(e => e.Term).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Synonyms).HasColumnType("text[]");
            entity.Property(e => e.Category).HasMaxLength(50);
        });

        // SearchContentType configuration
        modelBuilder.Entity<SearchContentType>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ServiceName);
            entity.HasIndex(e => e.IsActive);
            entity.HasIndex(e => e.Category);
            entity.HasIndex(e => new { e.ServiceName, e.EntityType }).IsUnique();
            entity.Property(e => e.ServiceName).HasMaxLength(100).IsRequired();
            entity.Property(e => e.EntityType).HasMaxLength(50).IsRequired();
            entity.Property(e => e.Category).HasMaxLength(50).IsRequired();
            entity.Property(e => e.TypeLabel).HasMaxLength(50).IsRequired();
            entity.Property(e => e.IconKey).HasMaxLength(50);
            entity.Property(e => e.UrlPattern).HasMaxLength(500);
        });
    }
}
