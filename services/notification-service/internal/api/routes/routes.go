// File: internal/api/routes/routes.go
// Purpose: HTTP routing table definition
// Layer: API Routes

package routes

import (
	"net/http"
	"os"

	"github.com/gin-gonic/gin"
	_ "github.com/sancy1/alexander-portfolio-v2/services/notification-service/docs"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/api/handlers"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/api/middleware"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/services"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/cache"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/database"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/repositories"
	swaggerFiles "github.com/swaggo/files"
	ginSwagger "github.com/swaggo/gin-swagger"
)

func SetupRoutes(
	engine *gin.Engine,
	cfg *config.Config,
	dbConn *database.DatabaseConnection,
	redisClient *cache.RedisClient,
	wsManager *handlers.WebSocketManager,
) {
	// CORS is registered in server.NewServer() before SetupRoutes executes
	engine.Use(middleware.Correlation())
	engine.Use(middleware.Logging())
	engine.Use(middleware.ErrorHandler())
	engine.Use(middleware.MetricsMiddleware())

	swaggerAuth := func(c *gin.Context) {
		// Always require authentication for Swagger UI
		user, pass, ok := c.Request.BasicAuth()
		if !ok || user != cfg.Swagger.AdminUser || pass != cfg.Swagger.AdminPassword {
			c.Header("WWW-Authenticate", "Basic realm=Restricted")
			c.AbortWithStatus(http.StatusUnauthorized)
			return
		}
		c.Next()
	}

	// Only register Swagger in development mode or if explicitly enabled
	if cfg.App.Env == "development" || os.Getenv("ENABLE_SWAGGER") == "true" {
		engine.GET("/swagger/*any", swaggerAuth, ginSwagger.WrapHandler(swaggerFiles.Handler))
	}

	healthHandler := handlers.NewHealthHandler(cfg, dbConn, redisClient)
	engine.GET("/health", healthHandler.Health)
	engine.GET("/ready", healthHandler.Ready)

	metricsHandler := handlers.NewMetricsHandler()
	engine.GET("/metrics", middleware.APIKeyAuth(), metricsHandler.Handle)

	engine.GET("/ws", wsManager.HandleWebSocket)
	engine.GET("/ws/metrics", middleware.APIKeyAuth(), func(c *gin.Context) {
		metricsHandler.WebSocketMetrics(c, wsManager.GetConnectionCount())
	})

	notificationRepo := repositories.NewNotificationRepository(dbConn.DB)
	routingRepo := repositories.NewRoutingRepository(dbConn.DB)
	preferenceRepo := repositories.NewPreferenceRepository(dbConn.DB)
	deviceRepo := repositories.NewDeviceRepository(dbConn.DB)
	analyticsRepo := repositories.NewAnalyticsRepository(dbConn.DB)
	eventRepo := repositories.NewEventRepository(dbConn.DB)

	var notificationCache handlers.NotificationCacheInterface = &cache.NoOpRedisInbox{}
	if redisClient != nil && redisClient.GetClient() != nil {
		notificationCache = cache.NewNotificationCache(redisClient.GetClient())
	}

	notificationHandler := handlers.NewNotificationHandler(notificationRepo, notificationCache, wsManager)
	preferenceHandler := handlers.NewPreferenceHandler(preferenceRepo)
	deviceHandler := handlers.NewDeviceHandler(deviceRepo)
	adminHandler := handlers.NewAdminHandler(analyticsRepo, notificationRepo)
	outboxHandler := handlers.NewOutboxHandler(repositories.NewOutboxRepository(dbConn.DB))

	eventProcessor := services.NewEventProcessor(
		notificationRepo,
		routingRepo,
		preferenceRepo,
		repositories.NewOutboxRepository(dbConn.DB),
		redisClient,
		services.NewTemplateRenderer(),
	)
	eventProcessor.SetDeliveryTracker(repositories.NewDeliveryRepository(dbConn.DB))
	eventIngestHandler := handlers.NewEventIngestHandler(eventProcessor)
	eventQueryHandler := handlers.NewEventQueryHandler(eventRepo)

	v1 := engine.Group("/api/v1")
	v1.GET("/ping", func(c *gin.Context) {
		healthHandler.Ping(c)
	})

	// Outbox endpoints for consumer-aware fan-out (protected by API key middleware)
	// These MUST be before JWT auth as they use API key, not JWT
	outbox := v1.Group("/outbox")
	outbox.Use(middleware.APIKeyAuth())
	{
		outbox.GET("/pending", outboxHandler.GetPending)
		outbox.POST("/ack", outboxHandler.Acknowledge)
		outbox.GET("/status", outboxHandler.GetConsumerStatus)
	}

	// Event ingest endpoint (for inter-service communication)
	// Use API key auth for inter-service event ingestion
	v1.POST("/events/ingest", middleware.APIKeyAuth(), eventIngestHandler.Ingest)

	// ✅ Mount hybrid auth middleware across protected endpoints
	authMiddleware := middleware.NewAuthMiddleware(&cfg.JWT)
	v1.Use(authMiddleware.Authenticate())
	{
		// Event query endpoints for central event store (protected by JWT auth)
		events := v1.Group("/events")
		{
			events.GET("", eventQueryHandler.GetEvents)
			events.GET("/:eventId", eventQueryHandler.GetEventByID)
		}

		notifications := v1.Group("/notifications")
		{
			notifications.GET("", notificationHandler.GetNotifications)
			notifications.GET("/unread-count", notificationHandler.GetUnreadCount)
			notifications.GET("/:id", notificationHandler.GetNotification)
			notifications.PATCH("/:id/read", notificationHandler.MarkAsRead)
			notifications.PATCH("/:id/unread", notificationHandler.MarkAsUnread)
			notifications.PATCH("/:id/archive", notificationHandler.Archive)
			notifications.PATCH("/:id/restore", notificationHandler.RestoreFromArchive)
			notifications.DELETE("/:id", notificationHandler.Delete)
			notifications.POST("/:id/dismiss", notificationHandler.Dismiss)
			notifications.POST("/:id/flag", notificationHandler.Flag)
			notifications.POST("/:id/pin", notificationHandler.Pin)
			notifications.POST("/bulk-read", notificationHandler.BulkMarkAsRead)
			notifications.DELETE("/bulk-delete", notificationHandler.BulkSoftDelete)
		}

		preferences := v1.Group("/preferences")
		{
			preferences.GET("", preferenceHandler.GetPreferences)
			preferences.PUT("", preferenceHandler.UpdatePreferences)
			preferences.PATCH("/mute/service", preferenceHandler.MuteService)
			preferences.PATCH("/unmute/service", preferenceHandler.UnmuteService)
			preferences.PATCH("/mute/type", preferenceHandler.MuteNotificationType)
			preferences.PATCH("/quiet-hours", preferenceHandler.UpdateQuietHours)
			preferences.PATCH("/digest", preferenceHandler.UpdateDigest)
		}

		devices := v1.Group("/devices")
		{
			devices.POST("/register", deviceHandler.RegisterDevice)
			devices.GET("", deviceHandler.GetUserDevices)
			devices.DELETE("/:device_id", deviceHandler.UnregisterDevice)
			devices.PATCH("/:device_id/last-active", deviceHandler.UpdateLastActive)
		}

		admin := v1.Group("/admin")
		admin.Use(func(c *gin.Context) {
			userType := c.GetString("userType")
			if userType != "admin" && userType != "system" {
				c.JSON(http.StatusForbidden, gin.H{
					"error":   "forbidden",
					"message": "Admin access required",
				})
				c.Abort()
				return
			}
			c.Next()
		})
		{
			admin.GET("/analytics/daily", adminHandler.GetDailyAnalytics)
			admin.GET("/analytics/user/:user_id", adminHandler.GetUserAnalytics)
			admin.GET("/analytics/notification-types", adminHandler.GetNotificationTypeBreakdown)
		}
	}
}