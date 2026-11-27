// File: pkg/errors/http_errors.go
package errors

import (
	"errors"
	"net/http"
)

// HTTPStatusMapping maps error types to HTTP status codes
var HTTPStatusMapping = map[error]int{
	ErrNotFound:       http.StatusNotFound,
	ErrUnauthorized:   http.StatusUnauthorized,
	ErrForbidden:      http.StatusForbidden,
	ErrBadRequest:     http.StatusBadRequest,
	ErrConflict:       http.StatusConflict,
	ErrInternalServer: http.StatusInternalServerError,
}

// ErrorResponse represents a standardized error response for HTTP APIs
type ErrorResponse struct {
	Error     string            `json:"error"`
	Message   string            `json:"message"`
	Details   map[string]string `json:"details,omitempty"`
	RequestID string            `json:"requestId,omitempty"`
}

// NewErrorResponse creates a standardized error response
func NewErrorResponse(errCode, message string, details map[string]string, requestID string) *ErrorResponse {
	return &ErrorResponse{
		Error:     errCode,
		Message:   message,
		Details:   details,
		RequestID: requestID,
	}
}

// GetHTTPStatusCode returns the appropriate HTTP status code for an error
func GetHTTPStatusCode(err error) int {
	if err == nil {
		return http.StatusOK
	}

	// Check for specific error types
	switch {
	case isValidationError(err):
		return http.StatusBadRequest
	case isUnauthorizedError(err):
		return http.StatusUnauthorized
	case isDomainError(err):
		var domainErr *DomainError
		errors.As(err, &domainErr)
		switch domainErr.Code {
		case "NOTIFICATION_NOT_FOUND", "ROUTING_NOT_FOUND", "DEVICE_NOT_FOUND", "OUTBOX_NOT_FOUND":
			return http.StatusNotFound
		case "UNAUTHORIZED", "INVALID_TOKEN":
			return http.StatusUnauthorized
		case "FORBIDDEN":
			return http.StatusForbidden
		default:
			return http.StatusBadRequest
		}
	case isInfrastructureError(err):
		return http.StatusServiceUnavailable
	}

	// Check for standard errors
	for stdErr, status := range HTTPStatusMapping {
		if errors.Is(err, stdErr) {
			return status
		}
	}

	return http.StatusInternalServerError
}

// GetSafeErrorMessage returns a safe error message for client (no internal details)
func GetSafeErrorMessage(err error) string {
	if err == nil {
		return ""
	}

	// Safe messages for different error types
	switch {
	case isValidationError(err):
		return "Invalid input data"
	case isUnauthorizedError(err):
		return "Authentication required"
	case isDomainError(err):
		var domainErr *DomainError
		errors.As(err, &domainErr)
		switch domainErr.Code {
		case "NOTIFICATION_NOT_FOUND":
			return "Notification not found"
		case "DEVICE_NOT_FOUND":
			return "Device not found"
		default:
			return domainErr.Message
		}
	case isInfrastructureError(err):
		return "Service temporarily unavailable"
	case errors.Is(err, ErrNotFound):
		return "Resource not found"
	case errors.Is(err, ErrUnauthorized):
		return "Unauthorized access"
	case errors.Is(err, ErrForbidden):
		return "Access forbidden"
	case errors.Is(err, ErrBadRequest):
		return "Invalid request"
	}

	return "An internal error occurred"
}

func isValidationError(err error) bool { var target *ValidationError; return errors.As(err, &target) }
func isUnauthorizedError(err error) bool {
	var target *UnauthorizedError
	return errors.As(err, &target)
}
func isDomainError(err error) bool { var target *DomainError; return errors.As(err, &target) }
func isInfrastructureError(err error) bool {
	var target *InfrastructureError
	return errors.As(err, &target)
}
