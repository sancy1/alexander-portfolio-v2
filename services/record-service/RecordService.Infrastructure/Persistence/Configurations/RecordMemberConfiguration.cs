// File: RecordService.Infrastructure/Persistence/Configurations/RecordMemberConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for RecordMember to record.record_members

using RecordService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace RecordService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the RecordMember entity to the record.record_members table:
/// unique username + normalized_username, role/status vocabularies,
/// community-record profile fields (jsonb social_links), and lookup indexes.
/// </summary>
public sealed class RecordMemberConfiguration : IEntityTypeConfiguration<RecordMember>
{
    public void Configure(EntityTypeBuilder<RecordMember> builder)
    {
        builder.ToTable("record_members", t =>
        {
            t.HasCheckConstraint("chk_record_members_role",
                "role IN ('reader','author','admin')");
            t.HasCheckConstraint("chk_record_members_status",
                "status IN ('active','suspended','deleted')");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid");

        builder.Property(e => e.Username).HasColumnName("username").HasColumnType("varchar(80)").IsRequired();
        builder.HasIndex(e => e.Username).IsUnique().HasDatabaseName("ux_record_members_username");

        builder.Property(e => e.NormalizedUsername).HasColumnName("normalized_username").HasColumnType("varchar(80)").IsRequired();
        builder.HasIndex(e => e.NormalizedUsername).IsUnique().HasDatabaseName("ux_record_members_normalized_username");

        builder.Property(e => e.Email).HasColumnName("email").HasColumnType("varchar(320)");
        builder.Property(e => e.ContactEmail).HasColumnName("contact_email").HasColumnType("varchar(320)");
        builder.Property(e => e.AvatarUrl).HasColumnName("avatar_url").HasColumnType("text");
        builder.Property(e => e.DisplayName).HasColumnName("display_name").HasColumnType("varchar(120)");
        builder.Property(e => e.FullName).HasColumnName("full_name").HasColumnType("varchar(200)");
        builder.Property(e => e.JobTitle).HasColumnName("job_title").HasColumnType("varchar(200)");
        builder.Property(e => e.Headline).HasColumnName("headline").HasColumnType("varchar(300)");
        builder.Property(e => e.Tagline).HasColumnName("tagline").HasColumnType("varchar(300)");
        builder.Property(e => e.Bio).HasColumnName("bio").HasColumnType("text");
        builder.Property(e => e.Phone).HasColumnName("phone").HasColumnType("varchar(50)");
        builder.Property(e => e.Location).HasColumnName("location").HasColumnType("varchar(200)");
        builder.Property(e => e.Website).HasColumnName("website").HasColumnType("varchar(500)");
        builder.Property(e => e.SocialLinks).HasColumnName("social_links").HasColumnType("jsonb");
        builder.Property(e => e.IsAvailable).HasColumnName("is_available").HasColumnType("boolean").IsRequired()
            .HasDefaultValue(false);

        builder.Property(e => e.Role).HasColumnName("role").HasColumnType("varchar(20)").IsRequired()
            .HasDefaultValue("reader");
        builder.Property(e => e.Status).HasColumnName("status").HasColumnType("varchar(20)").IsRequired()
            .HasDefaultValue("active");

        builder.Property(e => e.SyncedAt).HasColumnName("synced_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(e => e.AuthProvider).HasColumnName("auth_provider").HasColumnType("varchar(20)");
        builder.Property(e => e.ContentVersion).HasColumnName("content_version").HasColumnType("integer").IsRequired()
            .HasDefaultValue(1);

        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");

        builder.HasIndex(e => e.CreatedAt)
            .IsDescending()
            .HasDatabaseName("idx_record_members_created");
    }
}
