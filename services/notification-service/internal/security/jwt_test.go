package security

import (
	"testing"
	"time"

	"github.com/golang-jwt/jwt/v5"
	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
)

func TestValidateTokenAcceptsAuthServiceClaims(t *testing.T) {
	userID := uuid.New()
	claims := jwt.MapClaims{
		nameIdentifierClaim: userID.String(),
		roleClaim:           "Admin",
		"type":              "admin",
		"iss":               "auth-service",
		"aud":               "portfolio-api",
		"exp":               jwt.NewNumericDate(time.Now().Add(time.Hour)),
	}
	token := jwt.NewWithClaims(jwt.SigningMethodHS256, claims)
	tokenString, err := token.SignedString([]byte("test-secret"))
	if err != nil {
		t.Fatal(err)
	}

	gotID, gotType, err := ValidateToken(tokenString, &config.JWTConfig{
		Secret:     "test-secret",
		Issuer:     "auth-service",
		Audience:   "portfolio-api",
		AllowHS256: true,
	})
	if err != nil {
		t.Fatalf("ValidateToken returned error: %v", err)
	}
	if gotID != userID || gotType != "admin" {
		t.Fatalf("got user %s/%q, want %s/admin", gotID, gotType, userID)
	}
}
