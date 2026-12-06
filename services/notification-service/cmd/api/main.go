// @title Notification Service API
// @version 1.0
// @description Core notification handling engine for Alexander Portfolio.
// @BasePath /
// @securityDefinitions.apikey BearerAuth
// @in header
// @name Authorization
// @description Enter `Bearer <JWT>`.

package main

import (
	"context"
	"fmt"
	"os"
	"os/signal"
	"syscall"
	"time"

	"github.com/joho/godotenv"
	"go.uber.org/zap"

	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/api/handlers"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/services"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/workers"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/cache"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/database"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/email"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/repositories"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/server"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
)

func main() {
	_ = godotenv.Load()

	// Load configuration first
	cfg, err := config.Load("")
	if err != nil {
		// Use fmt for early errors before logger is initialized
		fmt.Printf("Failed to load configuration: %v\n", err)
		os.Exit(1)
	}

	// Initialize logger with correct environment
	if err := logger.Init(cfg.App.Env); err != nil {
		fmt.Printf("Failed to initialize logger: %v\n", err)
		os.Exit(1)
	}
	defer logger.Sync()

	logger.Info("Starting Resilient Notification Service Runtime Engine...",
		zap.String("env", cfg.App.Env),
		zap.String("version", cfg.App.Version))

	// 1. Initialize Relational Database Persistence Infrastructure Layer
	db, err := database.NewPostgresDB(cfg)
	if err != nil {
		logger.Fatal("Failed to initialize PostgreSQL connection pool infrastructure", zap.Error(err))
	}
	defer db.Close()

	// 2. Initialize Core Relational Domain Layer Repositories
	notificationRepo := repositories.NewNotificationRepository(db.Conn.DB)
	routingRepo := repositories.NewRoutingRepository(db.Conn.DB)
	preferenceRepo := repositories.NewPreferenceRepository(db.Conn.DB)
	outboxRepo := repositories.NewOutboxRepository(db.Conn.DB)
	deliveryRepo := repositories.NewDeliveryRepository(db.Conn.DB)
	analyticsRepo := repositories.NewAnalyticsRepository(db.Conn.DB)
	inboxRepo := repositories.NewInboxRepository(db.Conn.DB)
	eventRepo := repositories.NewEventRepository(db.Conn.DB) // Central event store

	// 3. Initialize Core Application Layer Dependency Instances
	templateRenderer := services.NewTemplateRenderer()

	// 4. Initialize Redis Caching Architecture Layer (Silent Fallback Mode)
	var redisClient *cache.RedisClient
	if cfg.Redis.Host != "" {
		redisClient, _ = cache.NewRedisClient(&cfg.Redis, nil)
		if redisClient != nil {
			logger.Info("Redis infrastructure client subsystem initialized successfully", zap.String("addr", cfg.Redis.Addr()))
		}
	}

	// 5. Build and Wire Decoupled Core Orchestrator EventProcessor Engine
	eventProcessor := services.NewEventProcessor(
		notificationRepo,
		routingRepo,
		preferenceRepo,
		outboxRepo,
		redisClient,
		templateRenderer,
	)
	eventProcessor.SetDeliveryTracker(deliveryRepo)

	// 6. Evaluate and Bind Complex Layered RateLimiter Interceptors
	if redisClient != nil && redisClient.GetClient() != nil {
		rateLimiter := services.NewRateLimiter(redisClient)
		eventProcessor.SetRateLimiter(rateLimiter)
		logger.Info("Redis-backed sliding window rate-limiter layer attached successfully to EventProcessor")
	}

	// 7. Root Context Management setup for Long-running Background Demons
	ctx, cancelAllWorkers := context.WithCancel(context.Background())
	defer cancelAllWorkers()

	// 8. Core Presentation Tier Live Communication Layer (WebSocket Manager)
	wsManager := handlers.NewWebSocketManager(&cfg.JWT)

	// 9. Server Instance Orchestration Setup passing unified infrastructure references
	// This single initialization handles routing registration internally via server.NewServer
	srv, err := server.NewServer(cfg, db.Conn, redisClient)
	if err != nil {
		logger.Fatal("Failed to assemble underlying clean architecture web presentation layer engine", zap.Error(err))
	}

	// ============================================================================
	// 10. Initialize and Spawn Async Resilient Background Daemon Workers
	// ============================================================================

	// 10.1 Generic Outbox Ingestor Service (Polls all configured services for pending events)
	// This replaces individual service-specific ingestors with a scalable generic solution
	// Prefer the per-service key (bound to "notification-service" identity on
	// the producers); fall back to the legacy shared key during migration.
	apiKey := os.Getenv("NOTIFICATION_SERVICE_API_KEY")
	if apiKey == "" {
		apiKey = cfg.AuthService.APIKey
	}
	if apiKey == "" {
		apiKey = os.Getenv("InterService__ApiKey")
	}

	// Configure services to poll - easily extensible by adding new service configs
	serviceConfigs := []workers.ServiceConfig{
		{
			Name:       "auth-service",
			URL:        getEnvOrDefault("AUTH_SERVICE_URL", cfg.AuthService.URL),
			APIKey:     apiKey,
			Enabled:    apiKey != "" && cfg.AuthService.URL != "",
			PathPrefix: "/api", // Auth-service uses /api/outbox, not /api/v1/outbox
		},
		{
			Name:       "landing-page-service",
			URL:        getEnvOrDefault("LANDING_SERVICE_URL", "http://localhost:5287"),
			APIKey:     apiKey,
			Enabled:    apiKey != "",
			PathPrefix: "/api/v1", // Landing-page-service uses /api/v1/outbox
		},
		{
			Name:       "blog-service",
			URL:        getEnvOrDefault("BLOG_SERVICE_URL", "http://localhost:5290"),
			APIKey:     apiKey,
			Enabled:    apiKey != "",
			PathPrefix: "/api/v1", // Blog-service uses /api/v1/outbox
		},
		{
			Name:       "ai-studio",
			URL:        getEnvOrDefault("AI_STUDIO_URL", "http://localhost:5291"),
			APIKey:     apiKey,
			Enabled:    apiKey != "",
			PathPrefix: "/api/v1", // AI Studio uses /api/v1/outbox
		},
		{
			Name:       "risk-service",
			URL:        getEnvOrDefault("RISK_SERVICE_URL", "http://localhost:5292"),
			APIKey:     apiKey,
			Enabled:    apiKey != "",
			PathPrefix: "/api/v1", // Risk service uses /api/v1/outbox
		},
		{
			Name:       "record-service",
			URL:        getEnvOrDefault("RECORD_SERVICE_URL", "http://localhost:5295"),
			APIKey:     apiKey,
			Enabled:    apiKey != "",
			PathPrefix: "/api/v1", // Record service uses /api/v1/outbox
		},
		{
			Name:       "project-service",
			URL:        getEnvOrDefault("PROJECT_SERVICE_URL", "http://localhost:5296"),
			APIKey:     apiKey,
			Enabled:    apiKey != "",
			PathPrefix: "/api/v1", // Project service uses /api/v1/outbox
		},
		{
			Name:       "professional-network-service",
			URL:        getEnvOrDefault("PROFESSIONAL_NETWORK_SERVICE_URL", "http://localhost:5297"),
			APIKey:     apiKey,
			Enabled:    apiKey != "",
			PathPrefix: "/api/v1", // Professional network service uses /api/v1/outbox
		},
	}

	// Newsletter email pipeline (blog.newsletter.* → SMTP/SES). Degrades to a
	// no-op sender when EMAIL_SMTP_HOST/EMAIL_FROM are unset — in-app
	// notifications are unaffected.
	emailSender := email.NewSender(email.Config{
		Host:     getEnvOrDefault("EMAIL_SMTP_HOST", ""),
		Port:     envIntOrDefault("EMAIL_SMTP_PORT", 587),
		Username: getEnvOrDefault("EMAIL_SMTP_USERNAME", ""),
		Password: getEnvOrDefault("EMAIL_SMTP_PASSWORD", ""),
		From:     getEnvOrDefault("EMAIL_FROM", ""),
		FromName: getEnvOrDefault("EMAIL_FROM_NAME", "Alexander"),
	})
	blogServiceURL := getEnvOrDefault("BLOG_SERVICE_URL", "http://localhost:5290")
	newsletterEmail := services.NewNewsletterEmailHandler(
		emailSender,
		blogServiceURL,
		apiKey,
		getEnvOrDefault("PUBLIC_BASE_URL", blogServiceURL),
	)
	if emailSender.Enabled() {
		logger.Info("Newsletter email sender enabled (SMTP/SES)",
			zap.String("host", getEnvOrDefault("EMAIL_SMTP_HOST", "")))
	} else {
		logger.Info("Newsletter email sender disabled — set EMAIL_SMTP_* + EMAIL_FROM to enable")
	}

	// Start generic ingestor for each enabled service
	for _, svc := range serviceConfigs {
		if svc.Enabled && inboxRepo != nil {
			ingestor := workers.NewGenericOutboxIngestorService(
				inboxRepo,
				eventRepo,
				eventProcessor,
				svc,
				10*time.Second, // Poll every 10 seconds
				20,            // Batch size
			)
			if svc.Name == "blog-service" {
				ingestor.SetNewsletterHandler(newsletterEmail)
			}
			go ingestor.Start(ctx)
			logger.Info("Generic outbox ingestor service started",
				zap.String("service", svc.Name),
				zap.String("url", svc.URL))
		} else {
			logger.Warn("Generic outbox ingestor service not started - missing configuration",
				zap.String("service", svc.Name),
				zap.String("url", svc.URL),
				zap.Bool("api_key_set", apiKey != ""))
		}
	}

	// 10.3 Delivery Retry Worker (Retries failed channel deliveries across provider systems)
	if deliveryRepo != nil && notificationRepo != nil {
		deliveryWorker := workers.NewDeliveryWorker(deliveryRepo, notificationRepo, 30*time.Second, 50)
		go deliveryWorker.Start(ctx)
		logger.Info("Delivery retry worker channel manager worker initialized safely")
	}

	// 10.3 Auto-Delete Worker (Cleans up expired notifications daily at midnight UTC)
	if notificationRepo != nil && redisClient != nil {
		cleanupWorker := workers.NewCleanupWorker(notificationRepo, redisClient)
		go cleanupWorker.Start(ctx)
		logger.Info("Auto-delete cleanup database tracking worker process active")
	}

	// 10.4 Digest Workers (Hourly and Daily notification aggregation broadcasts)
	if preferenceRepo != nil && notificationRepo != nil && wsManager != nil {
		hourlyDigestWorker := workers.NewDigestWorker(preferenceRepo, notificationRepo, wsManager, "hourly")
		go hourlyDigestWorker.Start(ctx)

		dailyDigestWorker := workers.NewDigestWorker(preferenceRepo, notificationRepo, wsManager, "daily")
		go dailyDigestWorker.Start(ctx)
		logger.Info("Notification collection digest processing engines fully spawned (hourly/daily)")
	}

	// 10.5 Analytics Aggregator (Compiles daily metric charts at 1 AM UTC)
	if analyticsRepo != nil {
		analyticsWorker := workers.NewAnalyticsWorker(analyticsRepo)
		go analyticsWorker.Start(ctx)
		logger.Info("Analytics metric summary aggregation cron layer activated")
	}

	// 11. Start Presentations Boundary Layer Web Engine Services
	go func() {
		logger.Info("HTTP service endpoint routing array starting up", zap.String("port", cfg.Server.Port))
		if err := srv.Start(); err != nil {
			logger.Fatal("Presentation tier web application service engine encountered unrecoverable termination crash", zap.Error(err))
		}
	}()

	// 12. Graceful Shutdown Signal Evaluation Sequence Block
	quit := make(chan os.Signal, 1)
	signal.Notify(quit, syscall.SIGINT, syscall.SIGTERM)
	<-quit

	logger.Info("OS signal termination catch caught. Initializing service graceful shutdown pipeline...")

	// Cancel background worker tracking loops immediately to prevent split brain database states
	cancelAllWorkers()

	shutdownCtx, shutdownCancel := context.WithTimeout(context.Background(), 20*time.Second)
	defer shutdownCancel()

	_ = srv.Shutdown(shutdownCtx)
	logger.Info("Notification runtime microservice terminated safely with zero data leakage.")
}

// getEnvOrDefault returns the environment variable value or a default if not set
func getEnvOrDefault(key, defaultValue string) string {
	if value := os.Getenv(key); value != "" {
		return value
	}
	return defaultValue
}

// envIntOrDefault returns the env var as int, or defaultValue when unset/invalid.
func envIntOrDefault(key string, defaultValue int) int {
	if v := os.Getenv(key); v != "" {
		var n int
		if _, err := fmt.Sscanf(v, "%d", &n); err == nil && n > 0 {
			return n
		}
	}
	return defaultValue
}

