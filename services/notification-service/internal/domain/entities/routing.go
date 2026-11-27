// File: internal/domain/entities/routing.go
package entities

import (
	"encoding/json"
	"time"
)

// EventRoutingConfig maps incoming ecosystem data payloads to notification structures.
type EventRoutingConfig struct {
	ID               int    `json:"id" gorm:"column:id;primaryKey"`
	SourceService    string `json:"source_service" gorm:"column:source_service;type:varchar(100);not null;uniqueIndex:idx_service_event_version,priority:1" db:"source_service"`
	EventType        string `json:"event_type" gorm:"column:event_type;type:varchar(200);not null;uniqueIndex:idx_service_event_version,priority:2" db:"event_type"`
	EventVersion     string `json:"event_version" gorm:"column:event_version;type:varchar(20);not null;default:'1.0';uniqueIndex:idx_service_event_version,priority:3" db:"event_version"`
	NotificationType string `json:"notification_type" gorm:"column:notification_type;type:varchar(100);not null" db:"notification_type"`
	Priority         string `json:"priority" gorm:"column:priority;type:varchar(20);not null;default:'normal'" db:"priority"`

	// Template fields
	TitleTemplate        string          `json:"title_template" gorm:"column:title_template;type:text;not null" db:"title_template"`
	MessageTemplate      string          `json:"message_template" gorm:"column:message_template;type:text;not null" db:"message_template"`
	ShortMessageTemplate *string         `json:"short_message_template,omitempty" gorm:"column:short_message_template;type:text" db:"short_message_template"`
	ActionTemplate       json.RawMessage `json:"action_template" gorm:"column:action_template;serializer:json;type:jsonb;not null;default:'{}'" db:"action_template"`
	MetadataMapping      json.RawMessage `json:"metadata_mapping" gorm:"column:metadata_mapping;serializer:json;type:jsonb;not null;default:'{}'" db:"metadata_mapping"`
	ConditionExpression  *string         `json:"condition_expression,omitempty" gorm:"column:condition_expression;type:text" db:"condition_expression"`

	// Rate limiting
	RateLimitPerUser    int `json:"rate_limit_per_user" gorm:"column:rate_limit_per_user;not null;default:0" db:"rate_limit_per_user"`
	RateLimitPerService int `json:"rate_limit_per_service" gorm:"column:rate_limit_per_service;not null;default:0" db:"rate_limit_per_service"`

	// Delivery configuration
	DeliveryChannels    json.RawMessage `json:"delivery_channels" gorm:"column:delivery_channels;serializer:json;type:jsonb;not null;default:'[\"in_app\"]'" db:"delivery_channels"`
	RequireConfirmation bool            `json:"require_confirmation" gorm:"column:require_confirmation;not null;default:false" db:"require_confirmation"`

	// Expiration & cleanup
	DefaultExpiresDays    int  `json:"default_expires_days" gorm:"column:default_expires_days;not null;default:30" db:"default_expires_days"`
	DefaultAutoDeleteDays *int `json:"default_auto_delete_days,omitempty" gorm:"column:default_auto_delete_days" db:"default_auto_delete_days"`

	// State flags
	IsActive     bool `json:"is_active" gorm:"column:is_active;not null;default:true" db:"is_active"`
	IsDeprecated bool `json:"is_deprecated" gorm:"column:is_deprecated;not null;default:false" db:"is_deprecated"`

	// Documentation
	Description    *string         `json:"description,omitempty" gorm:"column:description;type:text" db:"description"`
	ExamplePayload json.RawMessage `json:"example_payload,omitempty" gorm:"column:example_payload;serializer:json;type:jsonb" db:"example_payload"`

	// Metadata
	CreatedAt time.Time  `json:"created_at" gorm:"column:created_at;not null" db:"created_at"`
	UpdatedAt *time.Time `json:"updated_at,omitempty" gorm:"column:updated_at" db:"updated_at"`
	CreatedBy *string    `json:"created_by,omitempty" gorm:"column:created_by;type:varchar(255)" db:"created_by"`
}

// TableName returns the exact PostgreSQL table name.
func (EventRoutingConfig) TableName() string {
	return "event_routing_config"
}

func (r *EventRoutingConfig) GetDeliveryChannels() []string {
	if r.DeliveryChannels == nil {
		return []string{"in_app"}
	}
	var channels []string
	if err := json.Unmarshal(r.DeliveryChannels, &channels); err != nil {
		return []string{"in_app"}
	}
	return channels
}

func (r *EventRoutingConfig) GetActionTemplate() map[string]interface{} {
	if r.ActionTemplate == nil {
		return make(map[string]interface{})
	}
	var actions map[string]interface{}
	if err := json.Unmarshal(r.ActionTemplate, &actions); err != nil {
		return make(map[string]interface{})
	}
	return actions
}

func (r *EventRoutingConfig) IsActiveAndNotDeprecated() bool {
	return r.IsActive && !r.IsDeprecated
}