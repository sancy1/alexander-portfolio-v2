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

// callerIdentityKey is the gin context key holding the authenticated caller's
// service identity ("" for the legacy shared key).
const callerIdentityKey = "callerIdentity"

// CallerIdentity returns the service identity bound to the presented API key,
// or "" when the legacy shared INTER_SERVICE_API_KEY was used.
func CallerIdentity(c *gin.Context) string {
	if v, ok := c.Get(callerIdentityKey); ok {
		if s, ok := v.(string); ok {
			return s
		}
	}
	return ""
}

// perConsumerKeys maps env var → caller identity. A caller presenting one of
// these keys is cryptographically bound to that identity.
var perConsumerKeys = []struct {
	envVar   string
	identity string
}{
	{"INTER_SERVICE_API_KEY_LANDING", "landing-page-service"},
	{"INTER_SERVICE_API_KEY_AUTH", "auth-service"},
	{"INTER_SERVICE_API_KEY_BLOG", "blog-service"},
	{"INTER_SERVICE_API_KEY_AI_SEARCH", "ai-search-service"},
}

// APIKeyAuth validates the X-Api-Key header for inter-service communication.
// Supports per-consumer keys (bound identity) plus the legacy shared key.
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

		// Per-consumer keys first: bind identity from the key itself.
		for _, pk := range perConsumerKeys {
			expected := os.Getenv(pk.envVar)
			if expected == "" {
				continue
			}
			if subtle.ConstantTimeCompare([]byte(apiKey), []byte(expected)) == 1 {
				c.Set(callerIdentityKey, pk.identity)
				c.Next()
				return
			}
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

		c.Set(callerIdentityKey, "")
		c.Next()
	}
}
