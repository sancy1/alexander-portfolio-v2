// File: internal/api/handlers/health_handler.go
package handlers

import (
	"context"
	"net/http"
	"time"

	"github.com/gin-gonic/gin"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/cache"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/database"
)

type HealthHandler struct {
	cfg         *config.Config
	dbConn      *database.DatabaseConnection
	redisClient *cache.RedisClient
}

func NewHealthHandler(cfg *config.Config, dbConn *database.DatabaseConnection, rc *cache.RedisClient) *HealthHandler {
	return &HealthHandler{
		cfg:         cfg,
		dbConn:      dbConn,
		redisClient: rc,
	}
}

// Health godoc
// @Summary Check service health
// @Description Returns the status of the database, redis, and service
// @Tags Health
// @Produce json
// @Success 200 {object} map[string]interface{}
// @Router /health [get]
func (h *HealthHandler) Health(c *gin.Context) {
	ctx, cancel := context.WithTimeout(c.Request.Context(), 5*time.Second)
	defer cancel()

	dbStatus := h.dbConn.GetDetailedHealth(ctx)

	// Use the custom Ping method we added to the RedisClient struct
	redisUp := false
	if h.redisClient != nil {
		err := h.redisClient.Ping(ctx)
		redisUp = err == nil
	}

	// Determine overall status
	httpStatus := http.StatusOK
	if !dbStatus.IsHealthy {
		httpStatus = http.StatusServiceUnavailable
	}

	c.JSON(httpStatus, gin.H{
		"status":    "healthy",
		"timestamp": time.Now().UTC().Format(time.RFC3339),
		"service":   "notification-service",
		"database": gin.H{
			"connected":    dbStatus.IsHealthy,
			"latency_ms":   dbStatus.Latency.Milliseconds(),
			"open_conns":   dbStatus.OpenConns,
			"idle_conns":   dbStatus.IdleConns,
			"in_use_conns": dbStatus.InUseConns,
		},
		"redis":       gin.H{"up": redisUp},
		"environment": h.cfg.App.Env,
		"provider":    h.cfg.Database.Provider,
	})
}

// Ready godoc
// @Summary Check service readiness
// @Tags Health
// @Success 200 {object} map[string]string
// @Failure 503 {object} map[string]string
// @Router /ready [get]
func (h *HealthHandler) Ready(c *gin.Context) {
	ctx, cancel := context.WithTimeout(c.Request.Context(), 3*time.Second)
	defer cancel()

	if !h.dbConn.IsHealthy(ctx) {
		c.JSON(http.StatusServiceUnavailable, gin.H{"status": "not ready", "reason": "database down"})
		return
	}

	c.JSON(http.StatusOK, gin.H{"status": "ready"})
}

// Ping godoc
// @Summary Check API reachability
// @Tags Health
// @Success 200 {object} map[string]string
// @Router /api/v1/ping [get]
func (h *HealthHandler) Ping(c *gin.Context) {
	c.JSON(http.StatusOK, gin.H{"message": "pong"})
}
