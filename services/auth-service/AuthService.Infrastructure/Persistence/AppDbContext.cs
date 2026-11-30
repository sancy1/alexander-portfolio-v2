
// // File: AuthService.Infrastructure/Persistence/AppDbContext.cs
// // Purpose: Entity Framework Core database context for auth service
// // Layer: Infrastructure

// using Microsoft.EntityFrameworkCore;
// using AuthService.Domain.Entities;
// using AuthService.Domain.Enums;

// namespace AuthService.Infrastructure.Persistence;

// public class AppDbContext : DbContext
// {
//     public AppDbContext(DbContextOptions<AppDbContext> options)
//         : base(options)
//     {
//     }

//     public DbSet<Admin> Admins { get; set; }
//     public DbSet<SocialUser> SocialUsers { get; set; }
//     public DbSet<OutboxMessage> OutboxMessages { get; set; }

//     protected override void OnModelCreating(ModelBuilder modelBuilder)
//     {
//         base.OnModelCreating(modelBuilder);

//         // Admin Configuration
//         modelBuilder.Entity<Admin>(entity =>
//         {
//             entity.HasKey(e => e.Id);
//             entity.HasIndex(e => e.Username).IsUnique();
//             entity.HasIndex(e => e.Email).IsUnique();
            
//             entity.Property(e => e.Username)
//                 .IsRequired()
//                 .HasMaxLength(100);
            
//             entity.Property(e => e.Email)
//                 .IsRequired()
//                 .HasMaxLength(255);
            
//             entity.Property(e => e.PasswordHash)
//                 .IsRequired()
//                 .HasMaxLength(255);
            
//             entity.Property(e => e.Role)
//                 .IsRequired()
//                 .HasConversion<int>();
            
//             entity.Property(e => e.Status)
//                 .IsRequired()
//                 .HasConversion<int>();
            
//             entity.Property(e => e.CreatedAt).IsRequired();
//             entity.Property(e => e.PasswordResetToken).HasMaxLength(255);
//         });

//         // SocialUser Configuration
//         modelBuilder.Entity<SocialUser>(entity =>
//         {
//             entity.HasKey(e => e.Id);
//             entity.HasIndex(e => e.ProviderId).IsUnique();
//             entity.HasIndex(e => e.Email).IsUnique();
            
//             entity.Property(e => e.ProviderId)
//                 .IsRequired()
//                 .HasMaxLength(255);
            
//             entity.Property(e => e.Email)
//                 .IsRequired()
//                 .HasMaxLength(255);
            
//             entity.Property(e => e.Provider)
//                 .IsRequired()
//                 .HasConversion<int>();
            
//             entity.Property(e => e.DisplayName)
//                 .IsRequired()
//                 .HasMaxLength(200);
            
//             entity.Property(e => e.AvatarUrl).HasMaxLength(500);
            
//             entity.Property(e => e.Status)
//                 .IsRequired()
//                 .HasConversion<int>();
            
//             entity.Property(e => e.CreatedAt).IsRequired();
//         });

//         // OutboxMessage Configuration (SEPARATE - not inside Admin)
//         modelBuilder.Entity<OutboxMessage>(entity =>
//         {
//             entity.ToTable("OutboxMessages");
//             entity.HasKey(e => e.Id);
//             entity.Property(e => e.EventType).HasMaxLength(100);
//             entity.Property(e => e.RoutingKey).HasMaxLength(100);
//             entity.Property(e => e.Broker).HasMaxLength(50);
//             entity.Property(e => e.IsProcessed).HasComputedColumnSql("(\"ProcessedAt\" IS NOT NULL)");
//         });
//     }
// }


































// File: AuthService.Infrastructure/Persistence/AppDbContext.cs
// Purpose: Entity Framework Core database context for auth service
// Layer: Infrastructure

using Microsoft.EntityFrameworkCore;
using AuthService.Domain.Entities;
using AuthService.Domain.Enums;

namespace AuthService.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Admin> Admins { get; set; }
    public DbSet<SocialUser> SocialUsers { get; set; }
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    public DbSet<OutboxMessageConsumer> OutboxMessageConsumers { get; set; }
    public DbSet<EventRoute> EventRoutes { get; set; }
    public DbSet<UserSession> UserSessions { get; set; }
    public DbSet<UserUiPrefs> UserUiPrefs { get; set; }
    public DbSet<UserSecuritySettings> UserSecuritySettings { get; set; }
    public DbSet<UserIntegration> UserIntegrations { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Admin Configuration
        modelBuilder.Entity<Admin>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Username).IsUnique();
            entity.HasIndex(e => e.Email).IsUnique();
            
            entity.Property(e => e.Username)
                .IsRequired()
                .HasMaxLength(100);
            
            entity.Property(e => e.Email)
                .IsRequired()
                .HasMaxLength(255);
            
            entity.Property(e => e.PasswordHash)
                .IsRequired()
                .HasMaxLength(255);
            
            entity.Property(e => e.Role)
                .IsRequired()
                .HasConversion<int>();
            
            entity.Property(e => e.Status)
                .IsRequired()
                .HasConversion<int>();
            
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.PasswordResetToken).HasMaxLength(255);
        });

        // SocialUser Configuration
        modelBuilder.Entity<SocialUser>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ProviderId).IsUnique();
            entity.HasIndex(e => e.Email).IsUnique();
            
            entity.Property(e => e.ProviderId)
                .IsRequired()
                .HasMaxLength(255);
            
            entity.Property(e => e.Email)
                .IsRequired()
                .HasMaxLength(255);
            
            entity.Property(e => e.Provider)
                .IsRequired()
                .HasConversion<int>();
            
            entity.Property(e => e.DisplayName)
                .IsRequired()
                .HasMaxLength(200);
            
            entity.Property(e => e.AvatarUrl).HasMaxLength(500);

            entity.Property(e => e.Username).HasMaxLength(50);
            entity.HasIndex(e => e.Username).IsUnique();
            entity.Property(e => e.ContactEmail).HasMaxLength(255);
            entity.Property(e => e.IsAvailable).HasDefaultValue(false);
            entity.Property(e => e.PublicProfile).HasDefaultValue(true);
            entity.Property(e => e.ShowActivity).HasDefaultValue(true);

            entity.Property(e => e.Status)
                .IsRequired()
                .HasConversion<int>();

            entity.Property(e => e.CreatedAt).IsRequired();
        });

        // OutboxMessage Configuration
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("OutboxMessages");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EventType).HasMaxLength(100);
            entity.Property(e => e.RoutingKey).HasMaxLength(100);
            entity.Property(e => e.Broker).HasMaxLength(50);
            entity.Property(e => e.IsProcessed).HasComputedColumnSql("(\"ProcessedAt\" IS NOT NULL)");
        });
        // OutboxMessageConsumer Configuration (S00 - per-consumer ack tracking)
        modelBuilder.Entity<OutboxMessageConsumer>(entity =>
        {
            entity.ToTable("OutboxMessageConsumers", "public");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ConsumerId).HasMaxLength(100).IsRequired();

            entity.HasIndex(e => new { e.OutboxMessageId, e.ConsumerId })
                .IsUnique()
                .HasDatabaseName("UQ_OutboxConsumers_Message_Consumer");
            entity.HasIndex(e => e.ConsumerId)
                .HasDatabaseName("IX_OutboxConsumers_ConsumerId");

            entity.HasOne(e => e.OutboxMessage)
                .WithMany()
                .HasForeignKey(e => e.OutboxMessageId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // 
        // EventRoute Configuration
        modelBuilder.Entity<EventRoute>(entity =>
        {
            entity.ToTable("EventRoutes");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.EventType)
                .IsRequired()
                .HasMaxLength(100);
            
            entity.Property(e => e.TargetService)
                .IsRequired()
                .HasMaxLength(100);
            
            entity.Property(e => e.TargetEndpoint)
                .IsRequired()
                .HasMaxLength(500);
            
            entity.Property(e => e.HttpMethod)
                .HasMaxLength(10)
                .HasDefaultValue("POST");
            
            entity.Property(e => e.Headers)
                .HasColumnType("jsonb")
                .HasDefaultValue("{}");
            
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true);
            
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");
            
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");
            
            entity.HasIndex(e => new { e.EventType, e.IsActive })
                .HasDatabaseName("IX_EventRoutes_EventType_IsActive");
            
            entity.HasIndex(e => e.TargetService)
                .HasDatabaseName("IX_EventRoutes_TargetService");
            
            entity.HasIndex(e => new { e.EventType, e.TargetService })
                .IsUnique()
                .HasDatabaseName("UQ_EventRoutes_EventType_TargetService");
        });

        // UserSession Configuration (Settings > Security > Active sessions)
        modelBuilder.Entity<UserSession>(entity =>
        {
            entity.ToTable("UserSessions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Jti).HasMaxLength(100);
            entity.Property(e => e.DeviceLabel).HasMaxLength(200);
            entity.Property(e => e.UserAgent).HasMaxLength(500);
            entity.Property(e => e.IpAddress).HasMaxLength(50);
            entity.HasIndex(e => new { e.UserId, e.RevokedAt })
                .HasDatabaseName("IX_UserSessions_UserId_RevokedAt");
        });

        // UserUiPrefs Configuration (Settings > Appearance; JSONB blob, no per-key columns)
        modelBuilder.Entity<UserUiPrefs>(entity =>
        {
            entity.ToTable("UserUiPrefs");
            entity.HasKey(e => e.UserId);
        });

        // UserSecuritySettings Configuration (Settings > Security > 2FA)
        modelBuilder.Entity<UserSecuritySettings>(entity =>
        {
            entity.ToTable("UserSecuritySettings");
            entity.HasKey(e => e.UserId);
            entity.Property(e => e.TotpSecretEncrypted).HasMaxLength(500);
        });

        // UserIntegration Configuration (Settings > Integrations)
        modelBuilder.Entity<UserIntegration>(entity =>
        {
            entity.ToTable("UserIntegrations");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Provider).HasMaxLength(50);
            entity.Property(e => e.ProviderUserId).HasMaxLength(200);
            entity.Property(e => e.Username).HasMaxLength(200);
            entity.Property(e => e.AvatarUrl).HasMaxLength(500);
            entity.Property(e => e.AccessTokenEncrypted).HasMaxLength(2000);
            entity.Property(e => e.RefreshTokenEncrypted).HasMaxLength(2000);
            entity.Property(e => e.Scopes).HasMaxLength(500);
            entity.Property(e => e.Status).HasMaxLength(20);
            entity.HasIndex(e => new { e.UserId, e.Provider })
                .IsUnique()
                .HasDatabaseName("UQ_UserIntegrations_User_Provider");
        });
    }
}