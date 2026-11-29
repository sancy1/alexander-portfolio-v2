// File: BlogService.Infrastructure/Persistence/Configurations/ApiKeyConfiguration.cs
// layer:    Infrastructure / Persistence
// purpose:  EF Core mapping for API key entities (S28).

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> b)
    {
        b.ToTable("api_keys");
        b.HasKey(k => k.Id);
        b.Property(k => k.Id).HasColumnName("id");
        b.Property(k => k.UserId).HasColumnName("user_id").IsRequired();
        b.Property(k => k.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        b.Property(k => k.Environment).HasColumnName("environment").HasMaxLength(8).IsRequired();
        b.Property(k => k.PublicKeyId).HasColumnName("public_key_id").HasMaxLength(32).IsRequired();
        b.Property(k => k.KeyPrefix).HasColumnName("key_prefix").HasMaxLength(32).IsRequired();
        b.Property(k => k.KeyHash).HasColumnName("key_hash").HasMaxLength(128).IsRequired();
        b.Property(k => k.Status).HasColumnName("status").HasMaxLength(16).IsRequired();
        b.Property(k => k.RateLimitTier).HasColumnName("rate_limit_tier").HasMaxLength(16).IsRequired();
        b.Property(k => k.ExpiresAt).HasColumnName("expires_at");
        b.Property(k => k.LastUsedAt).HasColumnName("last_used_at");
        b.Property(k => k.SuspendedAt).HasColumnName("suspended_at");
        b.Property(k => k.SuspensionReason).HasColumnName("suspension_reason").HasMaxLength(500);
        b.Property(k => k.RevokedAt).HasColumnName("revoked_at");
        b.Property(k => k.RevocationReason).HasColumnName("revocation_reason").HasMaxLength(500);
        b.Property(k => k.RotatedFromId).HasColumnName("rotated_from_id");
        b.Property(k => k.CreatedAt).HasColumnName("created_at").IsRequired();
        b.Property(k => k.UpdatedAt).HasColumnName("updated_at").IsRequired();

        b.HasIndex(k => k.PublicKeyId).IsUnique();
        b.HasIndex(k => k.UserId);
        b.HasIndex(k => k.Status);
        b.HasMany(k => k.Scopes).WithOne(s => s.ApiKey!)
            .HasForeignKey(s => s.ApiKeyId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(k => k.IpRules).WithOne(r => r.ApiKey!)
            .HasForeignKey(r => r.ApiKeyId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ApiKeyScopeConfiguration : IEntityTypeConfiguration<ApiKeyScope>
{
    public void Configure(EntityTypeBuilder<ApiKeyScope> b)
    {
        b.ToTable("api_key_scopes");
        b.HasKey(s => new { s.ApiKeyId, s.Scope });
        b.Property(s => s.ApiKeyId).HasColumnName("api_key_id");
        b.Property(s => s.Scope).HasColumnName("scope").HasMaxLength(64).IsRequired();
        b.Property(s => s.CreatedAt).HasColumnName("created_at").IsRequired();
    }
}

public sealed class ApiKeyUsageDailyConfiguration : IEntityTypeConfiguration<ApiKeyUsageDaily>
{
    public void Configure(EntityTypeBuilder<ApiKeyUsageDaily> b)
    {
        b.ToTable("api_key_usage_daily");
        b.HasKey(u => new { u.ApiKeyId, u.Date });
        b.Property(u => u.ApiKeyId).HasColumnName("api_key_id");
        b.Property(u => u.Date).HasColumnName("date");
        b.Property(u => u.RequestCount).HasColumnName("request_count").IsRequired();
        b.Property(u => u.UpdatedAt).HasColumnName("updated_at").IsRequired();
    }
}

public sealed class ApiKeyAuditLogConfiguration : IEntityTypeConfiguration<ApiKeyAuditLog>
{
    public void Configure(EntityTypeBuilder<ApiKeyAuditLog> b)
    {
        b.ToTable("api_key_audit_logs");
        b.HasKey(l => l.Id);
        b.Property(l => l.Id).HasColumnName("id");
        b.Property(l => l.ApiKeyId).HasColumnName("api_key_id").IsRequired();
        b.Property(l => l.ActorUserId).HasColumnName("actor_user_id");
        b.Property(l => l.Action).HasColumnName("action").HasMaxLength(32).IsRequired();
        b.Property(l => l.IpAddress).HasColumnName("ip_address").HasMaxLength(64);
        b.Property(l => l.UserAgent).HasColumnName("user_agent").HasMaxLength(512);
        b.Property(l => l.Metadata).HasColumnName("metadata").HasColumnType("jsonb");
        b.Property(l => l.CreatedAt).HasColumnName("created_at").IsRequired();
        b.HasIndex(l => new { l.ApiKeyId, l.CreatedAt });
        b.HasIndex(l => l.Action);
    }
}

public sealed class ApiKeyIpRuleConfiguration : IEntityTypeConfiguration<ApiKeyIpRule>
{
    public void Configure(EntityTypeBuilder<ApiKeyIpRule> b)
    {
        b.ToTable("api_key_ip_rules");
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).HasColumnName("id");
        b.Property(r => r.ApiKeyId).HasColumnName("api_key_id").IsRequired();
        b.Property(r => r.Cidr).HasColumnName("cidr").HasMaxLength(64).IsRequired();
        b.Property(r => r.CreatedAt).HasColumnName("created_at").IsRequired();
        b.HasIndex(r => r.ApiKeyId);
    }
}

public sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> b)
    {
        b.ToTable("idempotency_records");
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).HasColumnName("id");
        b.Property(r => r.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128).IsRequired();
        b.Property(r => r.UserId).HasColumnName("user_id").IsRequired();
        b.Property(r => r.Route).HasColumnName("route").HasMaxLength(256).IsRequired();
        b.Property(r => r.ResponseStatus).HasColumnName("response_status").IsRequired();
        b.Property(r => r.ResponseBody).HasColumnName("response_body").HasColumnType("jsonb").IsRequired();
        b.Property(r => r.CreatedAt).HasColumnName("created_at").IsRequired();
        b.Property(r => r.ExpiresAt).HasColumnName("expires_at").IsRequired();
        b.HasIndex(r => new { r.UserId, r.IdempotencyKey, r.Route }).IsUnique()
            .HasFilter("expires_at > now()");
        b.HasIndex(r => r.ExpiresAt);
    }
}
