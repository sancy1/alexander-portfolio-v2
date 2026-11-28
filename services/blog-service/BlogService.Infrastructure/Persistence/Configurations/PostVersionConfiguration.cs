// File: BlogService.Infrastructure/Persistence/Configurations/PostVersionConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for PostVersion → blog.post_versions (4.3)
//           Append-only enforced by DB trigger added in the migration.

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class PostVersionConfiguration : IEntityTypeConfiguration<PostVersion>
{
    public void Configure(EntityTypeBuilder<PostVersion> builder)
    {
        builder.ToTable("post_versions", "blog", t =>
        {
            t.HasCheckConstraint("chk_post_versions_actor", "actor IN ('user','ai','system')");
            t.HasCheckConstraint("chk_post_versions_number", "version_number >= 1");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.PostId).HasColumnName("post_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.VersionNumber).HasColumnName("version_number").HasColumnType("integer").IsRequired();
        builder.Property(e => e.Title).HasColumnName("title").HasColumnType("varchar(300)").IsRequired();
        builder.Property(e => e.BodyHtml).HasColumnName("body_html").HasColumnType("text").IsRequired();
        builder.Property(e => e.BodyMarkdown).HasColumnName("body_markdown").HasColumnType("text");
        builder.Property(e => e.Excerpt).HasColumnName("excerpt").HasColumnType("text");
        builder.Property(e => e.Actor).HasColumnName("actor").HasColumnType("varchar(10)").IsRequired()
            .HasDefaultValue("user");
        builder.Property(e => e.ChangeSummary).HasColumnName("change_summary").HasColumnType("varchar(500)");
        builder.Property(e => e.JobId).HasColumnName("job_id").HasColumnType("uuid");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(e => e.Post)
            .WithMany()
            .HasForeignKey(e => e.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => new { e.PostId, e.VersionNumber })
            .IsUnique()
            .HasDatabaseName("ux_post_versions_post_number");
        builder.HasIndex(e => new { e.PostId, e.CreatedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_post_versions_post_created");
    }
}
