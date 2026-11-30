// File: BlogService.Infrastructure/Persistence/Configurations/NewsletterConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for newsletter subscriptions (S21).

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class NewsletterSubscriptionConfiguration : IEntityTypeConfiguration<NewsletterSubscription>
{
    public void Configure(EntityTypeBuilder<NewsletterSubscription> builder)
    {
        builder.ToTable("newsletter_subscriptions", "blog");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.Email).HasColumnName("email").HasColumnType("varchar(320)").IsRequired();
        builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("uuid");
        builder.Property(e => e.Confirmed).HasColumnName("confirmed").HasColumnType("boolean")
            .IsRequired().HasDefaultValue(false);
        builder.Property(e => e.ConfirmToken).HasColumnName("confirm_token").HasColumnType("varchar(100)");
        builder.Property(e => e.UnsubscribeToken).HasColumnName("unsubscribe_token").HasColumnType("varchar(100)");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.Property(e => e.UnsubscribedAt).HasColumnName("unsubscribed_at").HasColumnType("timestamptz");

        builder.HasIndex(e => e.Email)
            .IsUnique()
            .HasDatabaseName("ux_newsletter_email")
            .HasFilter("unsubscribed_at IS NULL");
        builder.HasIndex(e => e.ConfirmToken).HasDatabaseName("ix_newsletter_token");
        builder.HasIndex(e => e.UnsubscribeToken).HasDatabaseName("ix_newsletter_unsub_token");
    }
}
