// File: internal/api/handlers/metrics_handler.go
package handlers

import (
	"github.com/gin-gonic/gin"
	"github.com/prometheus/client_golang/prometheus/promhttp"
)

// MetricsHandler handles the /metrics endpoint for Prometheus scraping
type MetricsHandler struct{}

// NewMetricsHandler creates a new metrics handler
func NewMetricsHandler() *MetricsHandler {
	return &MetricsHandler{}
}

// Handle returns Prometheus metrics
// Handle godoc
// @Summary Expose Prometheus metrics
// @Tags Health
// @Produce text/plain
// @Success 200 {string} string
// @Router /metrics [get]
func (h *MetricsHandler) Handle(c *gin.Context) {
	promhttp.Handler().ServeHTTP(c.Writer, c.Request)
}

// WebSocketMetrics godoc
// @Summary Get active WebSocket connection count
// @Tags Health
// @Success 200 {object} map[string]int
// @Router /ws/metrics [get]
func (h *MetricsHandler) WebSocketMetrics(c *gin.Context, activeConnections int) {
	c.JSON(200, gin.H{"active_connections": activeConnections})
}
