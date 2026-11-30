// File: BlogService.Infrastructure/Persistence/Configurations/UserSettingsConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for user settings (S26).

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class UserSettingsConfiguration : IEntityTypeConfiguration<UserSettings>
{
    public void Configure(EntityTypeBuilder<UserSettings> builder)
    {
        builder.ToTable("user_settings", "blog", t =>
        {
            t.HasCheckConstraint("chk_settings_sort",
                "default_sort IN ('newest','popular','trending','oldest')");
        });
        builder.HasKey(e => e.UserId);
        builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("uuid");
        builder.Property(e => e.DefaultSort).HasColumnName("default_sort").HasColumnType("varchar(20)")
            .IsRequired().HasDefaultValue("newest");
        builder.Property(e => e.ShowReadingTime).HasColumnName("show_reading_time").HasColumnType("boolean")
            .IsRequired().HasDefaultValue(true);
        builder.Property(e => e.NewsletterOptIn).HasColumnName("newsletter_opt_in").HasColumnType("boolean")
            .IsRequired().HasDefaultValue(false);
        builder.Property(e => e.HideAnalytics).HasColumnName("hide_analytics").HasColumnType("boolean")
            .IsRequired().HasDefaultValue(false);
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");
    }
}
