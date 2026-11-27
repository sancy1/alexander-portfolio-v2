// File: internal/api/middleware/cors.go
// Purpose: CORS middleware with explicit origins + credential support
// Layer: API Middleware

package middleware

import (
	"net/http"
	"os"
	"strings"

	"github.com/gin-gonic/gin"
)

// CORSMiddleware manages CORS state with explicit allowlisting
type CORSMiddleware struct {
	allowedOrigins map[string]bool
}

// NewCORSMiddleware initializes allowed origins from environment variables
// or defaults to local dev servers if none are provided.
func NewCORSMiddleware() *CORSMiddleware {
	originsMap := make(map[string]bool)

	// Check environment configuration
	envOrigins := os.Getenv("ALLOWED_ORIGINS")
	if envOrigins != "" {
		for _, origin := range strings.Split(envOrigins, ",") {
			cleaned := strings.TrimSpace(strings.TrimRight(origin, "/"))
			if cleaned != "" {
				originsMap[cleaned] = true
			}
		}
	} else {
		// Default development origins
		originsMap["http://localhost:5173"] = true // Vite React dev
		originsMap["http://localhost:3000"] = true // CRA / Next.js dev
		originsMap["http://localhost:4200"] = true // Angular dev
	}

	return &CORSMiddleware{
		allowedOrigins: originsMap,
	}
}

// Handler returns the Gin middleware enforcing cross-origin permissions
func (m *CORSMiddleware) Handler() gin.HandlerFunc {
	return func(c *gin.Context) {
		origin := c.GetHeader("Origin")
		cleanOrigin := strings.TrimRight(origin, "/")

		// Echo back origin only if explicitly permitted
		if origin != "" && m.allowedOrigins[cleanOrigin] {
			c.Header("Access-Control-Allow-Origin", origin)
			c.Header("Access-Control-Allow-Credentials", "true")
			c.Header("Vary", "Origin")
		}

		c.Header("Access-Control-Allow-Methods", "GET, POST, PUT, PATCH, DELETE, OPTIONS")
		c.Header("Access-Control-Allow-Headers", "Origin, Content-Type, Accept, Authorization, X-Requested-With, X-Correlation-ID, X-Request-ID")
		c.Header("Access-Control-Expose-Headers", "X-Correlation-ID, X-Request-ID")
		c.Header("Access-Control-Max-Age", "86400")

		if c.Request.Method == http.MethodOptions {
			c.AbortWithStatus(http.StatusNoContent)
			return
		}

		c.Next()
	}
}

// IsOriginAllowed checks if an origin is in the allowed list
func (m *CORSMiddleware) IsOriginAllowed(origin string) bool {
	if origin == "" {
		return false
	}
	return m.allowedOrigins[strings.TrimRight(origin, "/")]
}