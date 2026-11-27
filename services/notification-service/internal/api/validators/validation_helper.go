// File: internal/api/validators/validation_helper.go
package validators

import (
	"net/http"
	"strings"

	"github.com/gin-gonic/gin"
	"github.com/google/uuid"
)

// ValidationErrorResponse represents a validation error response struct payload
type ValidationErrorResponse struct {
	Error   string            `json:"error"`
	Message string            `json:"message"`
	Details map[string]string `json:"details,omitempty"`
}

// Global CustomValidator instance to preserve tag parsing strategy configurations
var globalValidator *CustomValidator

func init() {
	globalValidator = NewCustomValidator()
}

// BindAndValidate binds request body data and validates it against struct tags.
// Returns true if validation passes, false with an error response attached otherwise.
func BindAndValidate(c *gin.Context, obj interface{}) bool {
	// Bind based on content type
	if err := c.ShouldBind(obj); err != nil {
		c.JSON(http.StatusBadRequest, ValidationErrorResponse{
			Error:   "invalid_request",
			Message: "Invalid request format: " + err.Error(),
		})
		return false
	}

	// Validate using the unified custom validator engine
	if errs := globalValidator.ValidateStruct(obj); errs != nil {
		c.JSON(http.StatusBadRequest, ValidationErrorResponse{
			Error:   "validation_failed",
			Message: "Request validation failed",
			Details: errs,
		})
		return false
	}
	return true
}

// BindQueryAndValidate binds query parameters and validates against struct tags.
func BindQueryAndValidate(c *gin.Context, obj interface{}) bool {
	if err := c.ShouldBindQuery(obj); err != nil {
		c.JSON(http.StatusBadRequest, ValidationErrorResponse{
			Error:   "invalid_request",
			Message: "Invalid query parameters: " + err.Error(),
		})
		return false
	}
	if defaults, ok := obj.(interface{ SetDefaults() }); ok {
		defaults.SetDefaults()
	}

	if errs := globalValidator.ValidateStruct(obj); errs != nil {
		c.JSON(http.StatusBadRequest, ValidationErrorResponse{
			Error:   "validation_failed",
			Message: "Query parameter validation failed",
			Details: errs,
		})
		return false
	}
	return true
}

// BindURIAndValidate binds URI parameters and validates against struct tags.
func BindURIAndValidate(c *gin.Context, obj interface{}) bool {
	if err := c.ShouldBindUri(obj); err != nil {
		c.JSON(http.StatusBadRequest, ValidationErrorResponse{
			Error:   "invalid_request",
			Message: "Invalid URI parameters: " + err.Error(),
		})
		return false
	}

	if errs := globalValidator.ValidateStruct(obj); errs != nil {
		c.JSON(http.StatusBadRequest, ValidationErrorResponse{
			Error:   "validation_failed",
			Message: "URI parameter validation failed",
			Details: errs,
		})
		return false
	}
	return true
}

// ValidateUUID validates a UUID string parameter manually and returns parsed UUID
func ValidateUUID(c *gin.Context, id string, paramName string) (uuid.UUID, bool) {
	parsedID, err := uuid.Parse(strings.TrimSpace(id))
	if err != nil {
		c.JSON(http.StatusBadRequest, ValidationErrorResponse{
			Error:   "invalid_id",
			Message: "Invalid " + paramName + " format. Must be a valid UUID.",
		})
		return uuid.Nil, false
	}
	return parsedID, true
}
