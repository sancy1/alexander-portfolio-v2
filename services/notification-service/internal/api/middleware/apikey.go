// File: internal/api/middleware/apikey.go
package middleware

import (
	"crypto/subtle"
	"net/http"
	"os"

	"github.com/gin-gonic/gin"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// APIKeyAuth validates the X-Api-Key header for inter-service communication
func APIKeyAuth() gin.HandlerFunc {
	return func(c *gin.Context) {
		apiKey := c.GetHeader("X-Api-Key")
		if apiKey == "" {
			c.JSON(http.StatusUnauthorized, gin.H{
				"error":   "missing_api_key",
				"message": "X-Api-Key header is required",
			})
			c.Abort()
			return
		}

		// Get expected API key from environment
		expectedKey := os.Getenv("INTER_SERVICE_API_KEY")
		if expectedKey == "" {
			// FAIL CLOSED: Reject all requests if API key not configured
			// This prevents accidental exposure in production
			logger.Error("INTER_SERVICE_API_KEY not configured - rejecting request",
				zap.String("path", c.Request.URL.Path),
				zap.String("client_ip", c.ClientIP()))
			c.JSON(http.StatusServiceUnavailable, gin.H{
				"error":   "service_misconfigured",
				"message": "API key authentication not configured",
			})
			c.Abort()
			return
		}

		if subtle.ConstantTimeCompare([]byte(apiKey), []byte(expectedKey)) != 1 {
			c.JSON(http.StatusUnauthorized, gin.H{
				"error":   "invalid_api_key",
				"message": "Invalid API key",
			})
			c.Abort()
			return
		}

		c.Next()
	}
}
