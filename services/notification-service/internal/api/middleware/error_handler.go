// File: internal/api/middleware/error_handler.go
package middleware

import (
	"errors"

	"github.com/gin-gonic/gin"
	pkgerrors "github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/errors"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/metrics"
	"go.uber.org/zap"
)

// ErrorHandler handles errors and returns standardized responses
func ErrorHandler() gin.HandlerFunc {
	m := metrics.Get()
	return func(c *gin.Context) {
		c.Next()

		// Check for errors after request processing
		if len(c.Errors) > 0 {
			err := c.Errors.Last().Err
			statusCode := pkgerrors.GetHTTPStatusCode(err)
			safeMessage := pkgerrors.GetSafeErrorMessage(err)

			// Record error metric
			errorType := getErrorType(err)
			m.ErrorsTotal.WithLabelValues(errorType, c.Request.Method).Inc()

			// Extract trace metadata safely using existing context extractors
			correlationID := GetCorrelationID(c)
			requestID := GetRequestID(c)

			// Log error with details
			logger.Error("Request error",
				zap.Error(err),
				zap.String("path", c.Request.URL.Path),
				zap.String("method", c.Request.Method),
				zap.Int("status", statusCode),
				zap.String("correlation_id", correlationID),
				zap.String("request_id", requestID),
			)

			c.JSON(statusCode, pkgerrors.NewErrorResponse(
				errorType,
				safeMessage,
				nil,
				requestID,
			))
			c.Abort()
		}
	}
}

// getErrorType returns a string representation of the error type for metrics
func getErrorType(err error) string {
	if err == nil {
		return "unknown"
	}

	switch {
	case isValidationError(err):
		return "validation"
	case isUnauthorizedError(err):
		return "unauthorized"
	case isNotFoundError(err):
		return "not_found"
	case isDomainError(err):
		return "domain"
	case isInfrastructureError(err):
		return "infrastructure"
	default:
		return "unknown"
	}
}

func isValidationError(err error) bool {
	var target *pkgerrors.ValidationError
	return errors.As(err, &target)
}
func isUnauthorizedError(err error) bool {
	var target *pkgerrors.UnauthorizedError
	return errors.As(err, &target)
}
func isNotFoundError(err error) bool {
	var target *pkgerrors.NotFoundError
	return errors.As(err, &target)
}
func isDomainError(err error) bool { var target *pkgerrors.DomainError; return errors.As(err, &target) }
func isInfrastructureError(err error) bool {
	var target *pkgerrors.InfrastructureError
	return errors.As(err, &target)
}
