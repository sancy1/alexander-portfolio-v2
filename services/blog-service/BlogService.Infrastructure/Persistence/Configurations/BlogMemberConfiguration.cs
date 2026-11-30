// filepath: BlogService.Infrastructure/Persistence/Configurations/BlogMemberConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for BlogMember to blog.blog_members
// spec:     BLOG_SCHEMA_MERGED.md section 4.1

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the BlogMember entity to the blog.blog_members table per the merged schema
/// spec: unique username + normalized_username, role/status vocabularies, author flag,
/// auth-provider tracking, and the (status, is_author) + created_at indexes.
/// </summary>
/// <remarks>
/// Discovered automatically by AppDbContext.OnModelCreating through
/// ApplyConfigurationsFromAssembly. Do not register manually.
/// </remarks>
public sealed class BlogMemberConfiguration : IEntityTypeConfiguration<BlogMember>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<BlogMember> builder)
    {
        builder.ToTable("blog_members", "blog", t =>
        {
            t.HasCheckConstraint("chk_blog_members_role",
                "role IN ('reader','author','admin')");
            t.HasCheckConstraint("chk_blog_members_status",
                "status IN ('active','suspended','deleted')");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid");

        builder.Property(e => e.Username).HasColumnName("username").HasColumnType("varchar(80)").IsRequired();
        builder.HasIndex(e => e.Username).IsUnique().HasDatabaseName("ux_blog_members_username");

        builder.Property(e => e.NormalizedUsername).HasColumnName("normalized_username").HasColumnType("varchar(80)").IsRequired();
        builder.HasIndex(e => e.NormalizedUsername).IsUnique().HasDatabaseName("ux_blog_members_normalized_username");

        builder.Property(e => e.Email).HasColumnName("email").HasColumnType("varchar(320)");
        builder.Property(e => e.AvatarUrl).HasColumnName("avatar_url").HasColumnType("text");
        builder.Property(e => e.DisplayName).HasColumnName("display_name").HasColumnType("varchar(120)");
        builder.Property(e => e.Bio).HasColumnName("bio").HasColumnType("text");
        builder.Property(e => e.Website).HasColumnName("website").HasColumnType("varchar(500)");

        builder.Property(e => e.Role).HasColumnName("role").HasColumnType("varchar(20)").IsRequired()
            .HasDefaultValue("reader");
        builder.Property(e => e.Status).HasColumnName("status").HasColumnType("varchar(20)").IsRequired()
            .HasDefaultValue("active");
        builder.Property(e => e.IsAuthor).HasColumnName("is_author").HasColumnType("boolean").IsRequired()
            .HasDefaultValue(false);
        builder.Property(e => e.IsModerator).HasColumnName("is_moderator").HasColumnType("boolean").IsRequired()
            .HasDefaultValue(false);

        builder.Property(e => e.SyncedAt).HasColumnName("synced_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(e => e.AuthProvider).HasColumnName("auth_provider").HasColumnType("varchar(20)");

        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");

        // Spec indexes: author directory + newest members
        builder.HasIndex(e => new { e.Status, e.IsAuthor })
            .HasDatabaseName("idx_blog_members_status_author");
        builder.HasIndex(e => e.CreatedAt)
            .IsDescending()
            .HasDatabaseName("idx_blog_members_created");
    }
}
