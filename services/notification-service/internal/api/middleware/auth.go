// File: internal/api/middleware/auth.go
// Purpose: Hybrid JWT authentication (HttpOnly cookie + Bearer header fallback)
// Layer: API Middleware

package middleware

import (
	"net/http"
	"strings"

	"github.com/gin-gonic/gin"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/security"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

const authCookieName = "access_token"

type AuthMiddleware struct {
	jwtCfg *config.JWTConfig
}

func NewAuthMiddleware(cfg *config.JWTConfig) *AuthMiddleware {
	return &AuthMiddleware{
		jwtCfg: cfg,
	}
}

// extractToken resolves the JWT string from the HttpOnly cookie first,
// then falls back to the Authorization: Bearer <token> header.
func (m *AuthMiddleware) extractToken(c *gin.Context) (string, string) {
	// 1. HttpOnly cookie (browser / React clients)
	if cookieVal, err := c.Cookie(authCookieName); err == nil && cookieVal != "" {
		return cookieVal, "cookie"
	}

	// 2. Authorization header (Postman, CLI, inter-service)
	authHeader := c.GetHeader("Authorization")
	if authHeader == "" {
		return "", ""
	}

	parts := strings.SplitN(authHeader, " ", 2)
	if len(parts) != 2 || !strings.EqualFold(parts[0], "bearer") {
		return "", ""
	}

	return parts[1], "header"
}

func (m *AuthMiddleware) Authenticate() gin.HandlerFunc {
	return func(c *gin.Context) {
		tokenString, source := m.extractToken(c)
		if tokenString == "" {
			c.JSON(http.StatusUnauthorized, gin.H{
				"error":   "unauthorized",
				"message": "Authentication token missing from cookie or Authorization header",
			})
			c.Abort()
			return
		}

		userID, userType, err := security.ValidateToken(tokenString, m.jwtCfg)
		if err != nil {
			logger.Warn("JWT signature validation or claims verification failed",
				zap.Error(err),
				zap.String("token_source", source),
				zap.String("client_ip", c.ClientIP()),
			)
			c.JSON(http.StatusUnauthorized, gin.H{
				"error":   "unauthorized",
				"message": "Token verification failed or token has expired",
			})
			c.Abort()
			return
		}

		c.Set("userID", userID)
		c.Set("userType", userType)
		c.Next()
	}
}