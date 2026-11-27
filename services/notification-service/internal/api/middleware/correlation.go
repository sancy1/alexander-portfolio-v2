// File: internal/api/middleware/correlation.go
package middleware

import (
	"github.com/gin-gonic/gin"
	"github.com/google/uuid"
)

// CorrelationIDHeader is the header name for correlation ID
const CorrelationIDHeader = "X-Correlation-ID"

// RequestIDHeader is the header name for request ID
const RequestIDHeader = "X-Request-ID"

// Correlation adds correlation ID and request ID to the context
func Correlation() gin.HandlerFunc {
	return func(c *gin.Context) {
		// Get or generate correlation ID
		correlationID := c.GetHeader(CorrelationIDHeader)
		if correlationID == "" {
			correlationID = uuid.New().String()
		}

		// Generate request ID
		requestID := uuid.New().String()

		// Set in context
		c.Set("correlation_id", correlationID)
		c.Set("request_id", requestID)

		// Set response headers
		c.Header(CorrelationIDHeader, correlationID)
		c.Header(RequestIDHeader, requestID)

		c.Next()
	}
}

// GetCorrelationID returns the correlation ID from context
func GetCorrelationID(c *gin.Context) string {
	if id, exists := c.Get("correlation_id"); exists {
		return id.(string)
	}
	return ""
}

// GetRequestID returns the request ID from context
func GetRequestID(c *gin.Context) string {
	if id, exists := c.Get("request_id"); exists {
		return id.(string)
	}
	return ""
}