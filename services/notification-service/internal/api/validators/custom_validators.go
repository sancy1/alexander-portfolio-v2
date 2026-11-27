// File: internal/api/validators/custom_validators.go
package validators

import (
	"fmt"
	"reflect"
	"regexp"
	"strings"
	"time"

	"github.com/go-playground/validator/v10"
	"github.com/google/uuid"
)

// CustomValidator wraps the validator instance with custom validation rules
type CustomValidator struct {
	Validate *validator.Validate
}

// NewCustomValidator creates a new validator with custom validation rules
func NewCustomValidator() *CustomValidator {
	v := validator.New()

	// Register custom validation functions
	_ = v.RegisterValidation("priority", validatePriority)
	_ = v.RegisterValidation("digest_frequency", validateDigestFrequency)
	_ = v.RegisterValidation("user_type", validateUserType)
	_ = v.RegisterValidation("time", validateTime)
	_ = v.RegisterValidation("timezone", validateTimezone)
	_ = v.RegisterValidation("uuid_or_string", validateUUIDOrString)

	// Register tag name function for better error messages
	v.RegisterTagNameFunc(func(fld reflect.StructField) string {
		name := strings.SplitN(fld.Tag.Get("json"), ",", 2)[0]
		if name == "-" {
			return ""
		}
		// Fallback to form tag if json isn't present
		if name == "" {
			name = strings.SplitN(fld.Tag.Get("form"), ",", 2)[0]
		}
		if name == "" {
			name = strings.SplitN(fld.Tag.Get("uri"), ",", 2)[0]
		}
		return name
	})

	return &CustomValidator{
		Validate: v,
	}
}

// ValidateStruct validates a struct and returns formatted errors
func (cv *CustomValidator) ValidateStruct(s interface{}) map[string]string {
	err := cv.Validate.Struct(s)
	if err == nil {
		return nil
	}

	errors := make(map[string]string)
	if valErrors, ok := err.(validator.ValidationErrors); ok {
		for _, err := range valErrors {
			field := err.Field()
			if field == "" {
				field = err.StructField()
			}
			tag := err.Tag()
			param := err.Param()
			message := getErrorMessage(field, tag, param)
			errors[strings.ToLower(field)] = message
		}
	}
	return errors
}

// getErrorMessage returns human-readable error messages
func getErrorMessage(field, tag, param string) string {
	switch tag {
	case "required":
		return fmt.Sprintf("%s is required", field)
	case "min":
		return fmt.Sprintf("%s must be at least %s", field, param)
	case "max":
		return fmt.Sprintf("%s must be at most %s", field, param)
	case "email":
		return fmt.Sprintf("%s must be a valid email address", field)
	case "url":
		return fmt.Sprintf("%s must be a valid URL", field)
	case "uuid":
		return fmt.Sprintf("%s must be a valid UUID", field)
	case "priority":
		return fmt.Sprintf("%s must be one of: low, normal, high, urgent", field)
	case "digest_frequency":
		return fmt.Sprintf("%s must be one of: hourly, daily, weekly", field)
	case "user_type":
		return fmt.Sprintf("%s must be one of: admin, social-user, blog-author, system", field)
	case "time":
		return fmt.Sprintf("%s must be a valid time in format HH:MM:SS", field)
	case "timezone":
		return fmt.Sprintf("%s must be a valid IANA timezone (e.g., UTC, America/New_York)", field)
	case "oneof":
		return fmt.Sprintf("%s must be one of: %s", field, param)
	case "datetime":
		return fmt.Sprintf("%s must be a valid date in format YYYY-MM-DD", field)
	case "uuid_or_string":
		return fmt.Sprintf("%s must be a valid UUID or alphanumeric string", field)
	default:
		return fmt.Sprintf("%s is invalid", field)
	}
}

// ============================================================================
// Custom Validation Functions
// ============================================================================

// validatePriority validates that priority is one of: low, normal, high, urgent
func validatePriority(fl validator.FieldLevel) bool {
	priority := fl.Field().String()
	if priority == "" {
		return true // Allow optional verification checks handled via 'omitempty'
	}
	validPriorities := map[string]bool{
		"low":    true,
		"normal": true,
		"high":   true,
		"urgent": true,
	}
	return validPriorities[priority]
}

// validateDigestFrequency validates that digest_frequency is one of: hourly, daily, weekly
func validateDigestFrequency(fl validator.FieldLevel) bool {
	frequency := fl.Field().String()
	if frequency == "" {
		return true
	}
	validFrequencies := map[string]bool{
		"hourly": true,
		"daily":  true,
		"weekly": true,
	}
	return validFrequencies[frequency]
}

// validateUserType validates that user_type is one of: admin, social-user, blog-author, system
func validateUserType(fl validator.FieldLevel) bool {
	userType := fl.Field().String()
	if userType == "" {
		return true
	}
	validTypes := map[string]bool{
		"admin":        true,
		"social-user":  true,
		"blog-author":  true,
		"system":       true,
	}
	return validTypes[userType]
}

// validateTime validates time format HH:MM:SS
func validateTime(fl validator.FieldLevel) bool {
	timeStr := fl.Field().String()
	if timeStr == "" {
		return true
	}
	matched, _ := regexp.MatchString(`^([0-1][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9]$`, timeStr)
	return matched
}

// validateTimezone validates IANA timezone
func validateTimezone(fl validator.FieldLevel) bool {
	tz := fl.Field().String()
	if tz == "" {
		return true
	}
	_, err := time.LoadLocation(tz)
	return err == nil
}

// validateUUIDOrString validates either UUID or alphanumeric string
func validateUUIDOrString(fl validator.FieldLevel) bool {
	value := fl.Field().String()
	if value == "" {
		return true
	}
	// Check if it's a valid UUID
	if _, err := uuid.Parse(value); err == nil {
		return true
	}
	// Check if it's alphanumeric with underscores/hyphens
	matched, _ := regexp.MatchString(`^[a-zA-Z0-9_-]+$`, value)
	return matched
}