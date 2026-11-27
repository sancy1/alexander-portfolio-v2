// File: internal/api/security/jwt.go

package security

import (
	"fmt"
	"strings"

	"github.com/golang-jwt/jwt/v5"
	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
)

const nameIdentifierClaim = "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"
const roleClaim = "http://schemas.microsoft.com/ws/2008/06/identity/claims/role"

// ValidateToken accepts both the notification API claims and ASP.NET Core claim names.
func ValidateToken(tokenString string, cfg *config.JWTConfig) (uuid.UUID, string, error) {
	token, err := jwt.Parse(tokenString, func(token *jwt.Token) (interface{}, error) {
		if token.Method != jwt.SigningMethodHS256 {
			return nil, fmt.Errorf("unexpected signing method %s", token.Method.Alg())
		}
		return []byte(cfg.Secret), nil
	})
	if err != nil || !token.Valid {
		return uuid.Nil, "", fmt.Errorf("invalid token: %w", err)
	}

	claims, ok := token.Claims.(jwt.MapClaims)
	if !ok {
		return uuid.Nil, "", fmt.Errorf("invalid token claims")
	}
	if cfg.Issuer != "" && claims["iss"] != cfg.Issuer {
		return uuid.Nil, "", fmt.Errorf("invalid token issuer")
	}
	if cfg.Audience != "" {
		audiences, err := claims.GetAudience()
		matched := false
		for _, audience := range audiences {
			if audience == cfg.Audience {
				matched = true
				break
			}
		}
		if err != nil || !matched {
			return uuid.Nil, "", fmt.Errorf("invalid token audience")
		}
	}

	// Require an expiration claim: jwt/v5 only validates exp when present,
	// so a token without exp would otherwise remain valid indefinitely.
	exp, err := claims.GetExpirationTime()
	if err != nil || exp == nil {
		return uuid.Nil, "", fmt.Errorf("token missing expiration claim")
	}

	userIDValue := firstStringClaim(claims, "userId", "userID", nameIdentifierClaim)
	userID, err := uuid.Parse(userIDValue)
	if err != nil {
		return uuid.Nil, "", fmt.Errorf("invalid user id claim: %w", err)
	}
	userType := strings.ToLower(firstStringClaim(claims, "userType", "type", roleClaim))
	return userID, userType, nil
}

func firstStringClaim(claims jwt.MapClaims, keys ...string) string {
	for _, key := range keys {
		if value, ok := claims[key].(string); ok && value != "" {
			return value
		}
	}
	return ""
}
