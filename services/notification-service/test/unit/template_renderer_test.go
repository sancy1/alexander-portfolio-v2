// File: test/unit/template_renderer_test.go
package unit

import (
	"testing"

	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/services"
)

func TestTemplateRenderer_Render(t *testing.T) {
	renderer := services.NewTemplateRenderer()

	// Test 1: Basic field substitution
	t.Run("basic field substitution", func(t *testing.T) {
		template := "Hello {{.payload.displayName}}"
		payload := map[string]interface{}{"displayName": "John Doe"}
		result, err := renderer.Render(template, payload)
		if err != nil {
			t.Errorf("Expected no error, got %v", err)
		}
		if result != "Hello John Doe" {
			t.Errorf("Expected 'Hello John Doe', got '%s'", result)
		}
	})

	// Test 2: Nested field access
	t.Run("nested field access", func(t *testing.T) {
		template := "{{.payload.user.profile.name}}"
		payload := map[string]interface{}{
			"user": map[string]interface{}{
				"profile": map[string]interface{}{
					"name": "Alexander",
				},
			},
		}
		result, _ := renderer.Render(template, payload)
		if result != "Alexander" {
			t.Errorf("Expected 'Alexander', got '%s'", result)
		}
	})

	// Test 3: Conditional logic
	t.Run("conditional logic", func(t *testing.T) {
		template := "{{if .payload.location}}from {{.payload.location}}{{end}}"
		
		// With location
		payload := map[string]interface{}{"location": "Lagos"}
		result, _ := renderer.Render(template, payload)
		if result != "from Lagos" {
			t.Errorf("Expected 'from Lagos', got '%s'", result)
		}

		// Without location
		payload = map[string]interface{}{}
		result, _ = renderer.Render(template, payload)
		if result != "" {
			t.Errorf("Expected empty string, got '%s'", result)
		}
	})

	// Test 4: formatDate function
	t.Run("formatDate function", func(t *testing.T) {
		template := "{{formatDate .payload.time}}"
		payload := map[string]interface{}{"time": "2026-06-08T10:00:00Z"}
		result, _ := renderer.Render(template, payload)
		if result != "2026-06-08" {
			t.Errorf("Expected '2026-06-08', got '%s'", result)
		}
	})

	// Test 5: formatDateTime function
	t.Run("formatDateTime function", func(t *testing.T) {
		template := "{{formatDateTime .payload.time}}"
		payload := map[string]interface{}{"time": "2026-06-08T10:00:00Z"}
		result, _ := renderer.Render(template, payload)
		if result != "2026-06-08 10:00:00" {
			t.Errorf("Expected '2026-06-08 10:00:00', got '%s'", result)
		}
	})

	// Test 6: truncate function
	t.Run("truncate function", func(t *testing.T) {
		template := "{{truncate 10 .payload.message}}"
		payload := map[string]interface{}{"message": "This is a very long message"}
		result, _ := renderer.Render(template, payload)
		if result != "This is..." {
			t.Errorf("Expected 'This is...', got '%s'", result)
		}
	})

	// Test 7: default function
	t.Run("default function", func(t *testing.T) {
		template := "{{default \"Unknown\" .payload.location}}"
		
		// With location
		payload := map[string]interface{}{"location": "New York"}
		result, _ := renderer.Render(template, payload)
		if result != "New York" {
			t.Errorf("Expected 'New York', got '%s'", result)
		}

		// Without location
		payload = map[string]interface{}{}
		result, _ = renderer.Render(template, payload)
		if result != "Unknown" {
			t.Errorf("Expected 'Unknown', got '%s'", result)
		}
	})

	// Test 8: upper function
	t.Run("upper function", func(t *testing.T) {
		template := "{{upper .payload.status}}"
		payload := map[string]interface{}{"status": "active"}
		result, _ := renderer.Render(template, payload)
		if result != "ACTIVE" {
			t.Errorf("Expected 'ACTIVE', got '%s'", result)
		}
	})

	// Test 9: lower function
	t.Run("lower function", func(t *testing.T) {
		template := "{{lower .payload.status}}"
		payload := map[string]interface{}{"status": "ACTIVE"}
		result, _ := renderer.Render(template, payload)
		if result != "active" {
			t.Errorf("Expected 'active', got '%s'", result)
		}
	})

	// Test 10: auth-service admin.loggedin template (PascalCase from EF Core)
	t.Run("admin.loggedin template with PascalCase", func(t *testing.T) {
		template := "Sign-in from {{default \"Unknown location\" .payload.Location}} using {{.payload.LoginMethod}} on {{formatDate .payload.LoginTime}}"
		payload := map[string]interface{}{
			"Location":    "192.168.1.100",
			"LoginMethod": "password",
			"LoginTime":   "2026-06-08T10:00:00Z",
		}
		result, _ := renderer.Render(template, payload)
		expected := "Sign-in from 192.168.1.100 using password on 2026-06-08"
		if result != expected {
			t.Errorf("Expected '%s', got '%s'", expected, result)
		}
	})

	// Test 11: Empty template
	t.Run("empty template", func(t *testing.T) {
		result, _ := renderer.Render("", nil)
		if result != "" {
			t.Errorf("Expected empty string, got '%s'", result)
		}
	})
}

func TestTemplateRenderer_RenderWithExtra(t *testing.T) {
	renderer := services.NewTemplateRenderer()

	t.Run("extra context for digest", func(t *testing.T) {
		template := "You have {{.extra.count}} unread notifications"
		payload := map[string]interface{}{}
		extra := map[string]interface{}{"count": 5}
		result, _ := renderer.RenderWithExtra(template, payload, extra)
		expected := "You have 5 unread notifications"
		if result != expected {
			t.Errorf("Expected '%s', got '%s'", expected, result)
		}
	})
}