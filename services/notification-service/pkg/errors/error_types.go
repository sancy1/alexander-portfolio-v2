// File: pkg/errors/error_types.go
package errors

import (
	"fmt"
)

// ValidationError represents input validation failures
type ValidationError struct {
	Field   string
	Message string
	Err     error
}

func (e *ValidationError) Error() string {
	if e.Err != nil {
		return fmt.Sprintf("validation error on %s: %s: %v", e.Field, e.Message, e.Err)
	}
	return fmt.Sprintf("validation error on %s: %s", e.Field, e.Message)
}

func (e *ValidationError) Unwrap() error {
	return e.Err
}

// NewValidationError creates a new validation error
func NewValidationError(field, message string, err error) *ValidationError {
	return &ValidationError{
		Field:   field,
		Message: message,
		Err:     err,
	}
}

// UnauthorizedError represents authentication/authorization failures
type UnauthorizedError struct {
	Reason  string
	Message string
	Err     error
}

func (e *UnauthorizedError) Error() string {
	if e.Err != nil {
		return fmt.Sprintf("unauthorized: %s: %v", e.Message, e.Err)
	}
	return fmt.Sprintf("unauthorized: %s", e.Message)
}

func (e *UnauthorizedError) Unwrap() error {
	return e.Err
}

// NewUnauthorizedError creates a new unauthorized error
func NewUnauthorizedError(reason, message string, err error) *UnauthorizedError {
	return &UnauthorizedError{
		Reason:  reason,
		Message: message,
		Err:     err,
	}
}

// NotFoundError represents resource not found errors
type NotFoundError struct {
	ResourceType string
	ResourceID   string
	Message      string
	Err          error
}

func (e *NotFoundError) Error() string {
	if e.Err != nil {
		return fmt.Sprintf("%s not found (id: %s): %v", e.ResourceType, e.ResourceID, e.Err)
	}
	return fmt.Sprintf("%s not found (id: %s)", e.ResourceType, e.ResourceID)
}

func (e *NotFoundError) Unwrap() error {
	return e.Err
}

// NewNotFoundError creates a new not found error
func NewNotFoundError(resourceType, resourceID, message string, err error) *NotFoundError {
	return &NotFoundError{
		ResourceType: resourceType,
		ResourceID:   resourceID,
		Message:      message,
		Err:          err,
	}
}