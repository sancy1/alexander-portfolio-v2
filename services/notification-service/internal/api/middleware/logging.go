// File: internal/api/middleware/logging.go
package middleware

import (
	"time"

	"github.com/gin-gonic/gin"
	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// Logging returns a middleware that logs HTTP requests with correlation ID and user context
func Logging() gin.HandlerFunc {
	return func(c *gin.Context) {
		start := time.Now()
		path := c.Request.URL.Path
		method := c.Request.Method

		// Get or generate correlation ID safely
		correlationID := c.GetHeader("X-Correlation-ID")
		if correlationID == "" {
			correlationID = uuid.New().String()
		}
		c.Set("correlation_id", correlationID)

		// Generate unique request execution ID
		requestID := uuid.New().String()
		c.Set("request_id", requestID)

		// Set response trace identification headers
		c.Header("X-Correlation-ID", correlationID)
		c.Header("X-Request-ID", requestID)

		c.Next()

		latency := time.Since(start)
		statusCode := c.Writer.Status()

		// Retrieve user validation payload if present
		userID := ""
		if uid, exists := c.Get("userID"); exists {
			if parsedUUID, ok := uid.(uuid.UUID); ok {
				userID = parsedUUID.String()
			} else if strUID, ok := uid.(string); ok {
				userID = strUID
			}
		}

		// Filter out standard noisy telemetry check patterns
		if path != "/health" && path != "/ready" && path != "/metrics" {
			logger.Info("HTTP Request",
				zap.String("method", method),
				zap.String("path", path),
				zap.Int("status", statusCode),
				zap.Duration("latency", latency),
				zap.String("client_ip", c.ClientIP()),
				zap.String("correlation_id", correlationID),
				zap.String("request_id", requestID),
				zap.String("user_id", userID),
				zap.String("user_agent", c.Request.UserAgent()),
			)
		}
	}
}