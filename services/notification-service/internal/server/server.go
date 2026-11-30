// File: internal/server/server.go
// Purpose: HTTP server bootstrapping with CORS middleware wired in
// Layer: Server

package server

import (
	"context"
	"fmt"
	"net/http"
	"time"

	"github.com/gin-gonic/gin"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/api/handlers"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/api/middleware"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/api/routes"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/cache"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/database"
)

// Server encapsulates the HTTP presentation layer execution components
type Server struct {
	Engine *gin.Engine
	Server *http.Server
	Cfg    *config.Config
}

// securityHeaders adds baseline security response headers (API-only service).
func securityHeaders() gin.HandlerFunc {
	return func(c *gin.Context) {
		h := c.Writer.Header()
		h.Set("X-Content-Type-Options", "nosniff")
		h.Set("X-Frame-Options", "DENY")
		h.Set("Referrer-Policy", "no-referrer")
		h.Set("Permissions-Policy", "camera=(), microphone=(), geolocation=()")
		h.Set("Content-Security-Policy", "default-src 'none'; frame-ancestors 'none'")
		c.Next()
	}
}

// NewServer creates a fully initialized server with all routes registered
func NewServer(
	cfg *config.Config,
	dbConn *database.DatabaseConnection,
	redisClient *cache.RedisClient,
) (*Server, error) {
	// Set Gin mode based on application configuration environment
	if cfg.App.Env == "production" {
		gin.SetMode(gin.ReleaseMode)
	}

	engine := gin.New()
	engine.Use(gin.Recovery())
	engine.Use(securityHeaders())

	// ✅ CORS must be registered BEFORE any route-specific middleware
	corsMW := middleware.NewCORSMiddleware()
	engine.Use(corsMW.Handler())

	// Initialize WebSocket Manager infrastructure
	wsManager := handlers.NewWebSocketManager(&cfg.JWT)

	// Register cross-cutting metrics, health paths, and application endpoints
	routes.SetupRoutes(
		engine,
		cfg,
		dbConn,
		redisClient,
		wsManager,
	)

	return &Server{
		Engine: engine,
		Cfg:    cfg,
		Server: &http.Server{
			Addr:         fmt.Sprintf(":%s", cfg.Server.Port),
			Handler:      engine,
			ReadTimeout:  30 * time.Second,
			WriteTimeout: 30 * time.Second,
			IdleTimeout:  120 * time.Second,
		},
	}, nil
}

// Start boots up the underlying HTTP kernel engine on its designated port listener
func (s *Server) Start() error {
	if err := s.Server.ListenAndServe(); err != nil && err != http.ErrServerClosed {
		return err
	}
	return nil
}

// Shutdown gracefully stops connection handlers across open connection pools
func (s *Server) Shutdown(ctx context.Context) error {
	return s.Server.Shutdown(ctx)
}