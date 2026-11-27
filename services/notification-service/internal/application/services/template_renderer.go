// File: internal/application/services/template_renderer.go
package services

import (
	"bytes"
	"strings"
	"text/template"
	"time"

	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
	"golang.org/x/text/cases"
	"golang.org/x/text/language"
)

// TemplateRenderer handles rendering of notification templates with payload data.
// Uses Go's text/template package with custom delimiters {{ }} to match auth-service format.
type TemplateRenderer struct {
	funcMap template.FuncMap
}

// NewTemplateRenderer creates a new template renderer instance with all custom functions.
func NewTemplateRenderer() *TemplateRenderer {
	titleCase := cases.Title(language.English)

	return &TemplateRenderer{
		funcMap: template.FuncMap{
			// String transformation functions
			"upper":    strings.ToUpper,
			"lower":    strings.ToLower,
			"title":    titleCase.String,
			"truncate": truncate,

			// Date/time formatting functions
			"formatDate":     formatDate,
			"formatTime":     formatTime,
			"formatDateTime": formatDateTime,

			// Utility functions
			"default":  defaultValue,
			"contains": strings.Contains,
			"replace":  strings.ReplaceAll,
		},
	}
}

// Render renders a template string with the given payload data.
// Supports nested field access like {{payload.userId}}, {{payload.loginMethod}}
// Supports conditionals like {{if payload.location}}from {{payload.location}}{{end}}
// Supports loops like {{range payload.items}}...{{end}}
func (tr *TemplateRenderer) Render(templateStr string, payload map[string]interface{}) (string, error) {
	if strings.TrimSpace(templateStr) == "" {
		return "", nil
	}

	tmpl, err := template.New("notification").
		Funcs(tr.funcMap).
		Delims("{{", "}}").
		Option("missingkey=zero").
		Parse(templateStr)

	if err != nil {
		logger.Error("Failed to parse template, using fallback message",
			zap.String("template", templateStr),
			zap.Error(err))
		return "[Template Error]", nil
	}

	data := map[string]interface{}{
		"payload": payload,
		"now":     time.Now().UTC(),
	}

	var buf bytes.Buffer
	if err := tmpl.Execute(&buf, data); err != nil {
		logger.Error("Failed to execute template, using fallback message",
			zap.String("template", templateStr),
			zap.Error(err))
		return "[Template Error]", nil
	}

	return buf.String(), nil
}

// RenderWithExtra renders a template with both payload and extra context data.
// Used for digest notifications where additional aggregated data is needed.
func (tr *TemplateRenderer) RenderWithExtra(
	templateStr string,
	payload map[string]interface{},
	extra map[string]interface{},
) (string, error) {
	if strings.TrimSpace(templateStr) == "" {
		return "", nil
	}

	tmpl, err := template.New("notification").
		Funcs(tr.funcMap).
		Delims("{{", "}}").
		Option("missingkey=zero").
		Parse(templateStr)

	if err != nil {
		logger.Error("Failed to parse template with extra, using fallback message",
			zap.String("template", templateStr),
			zap.Error(err))
		return "[Template Error]", nil
	}

	data := map[string]interface{}{
		"payload": payload,
		"extra":   extra,
		"now":     time.Now().UTC(),
	}

	var buf bytes.Buffer
	if err := tmpl.Execute(&buf, data); err != nil {
		logger.Error("Failed to execute template with extra, using fallback message",
			zap.String("template", templateStr),
			zap.Error(err))
		return "[Template Error]", nil
	}

	return buf.String(), nil
}

// ============================================================================
// Custom Template Functions
// ============================================================================

// truncate limits string length and adds ellipsis if exceeded.
// Usage: {{truncate 50 .payload.message}}
func truncate(maxLen int, s string) string {
	if len(s) <= maxLen {
		return s
	}
	if maxLen <= 3 {
		return s[:maxLen]
	}
	return s[:maxLen-3] + "..."
}

// formatDate formats a timestamp as "2006-01-02".
// Usage: {{formatDate .payload.loginTime}}
func formatDate(input interface{}) string {
	t := parseTime(input)
	if t.IsZero() {
		return ""
	}
	return t.Format("2006-01-02")
}

// formatTime formats a timestamp as "15:04:05".
// Usage: {{formatTime .payload.loginTime}}
func formatTime(input interface{}) string {
	t := parseTime(input)
	if t.IsZero() {
		return ""
	}
	return t.Format("15:04:05")
}

// formatDateTime formats a timestamp as "2006-01-02 15:04:05".
// Usage: {{formatDateTime .payload.changedAt}}
func formatDateTime(input interface{}) string {
	t := parseTime(input)
	if t.IsZero() {
		return ""
	}
	return t.Format("2006-01-02 15:04:05")
}

// defaultValue returns default value if the given value is nil or empty string.
// Usage: {{default "Unknown" .payload.location}}
func defaultValue(defaultVal, given interface{}) interface{} {
	if given == nil {
		return defaultVal
	}

	switch v := given.(type) {
	case string:
		if strings.TrimSpace(v) == "" {
			return defaultVal
		}
	case *string:
		if v == nil || strings.TrimSpace(*v) == "" {
			return defaultVal
		}
	case time.Time:
		if v.IsZero() {
			return defaultVal
		}
	case *time.Time:
		if v == nil || v.IsZero() {
			return defaultVal
		}
	}

	return given
}

// parseTime converts various input types (including pointers) to time.Time.
func parseTime(input interface{}) time.Time {
	if input == nil {
		return time.Time{}
	}

	// De-reference pointers if encountered
	switch v := input.(type) {
	case *time.Time:
		if v != nil {
			return *v
		}
		return time.Time{}
	case *string:
		if v != nil {
			input = *v
		} else {
			return time.Time{}
		}
	}

	switch v := input.(type) {
	case time.Time:
		return v
	case string:
		if t, err := time.Parse(time.RFC3339, v); err == nil {
			return t
		}
		formats := []string{
			"2006-01-02T15:04:05Z",
			"2006-01-02T15:04:05.999Z",
			"2006-01-02 15:04:05",
			"2006-01-02",
		}
		for _, format := range formats {
			if t, err := time.Parse(format, v); err == nil {
				return t
			}
		}
	case int64:
		return time.Unix(v, 0)
	case int:
		return time.Unix(int64(v), 0)
	case float64:
		return time.Unix(int64(v), 0)
	}
	return time.Time{}
}