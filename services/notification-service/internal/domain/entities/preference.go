// File: internal/domain/entities/preference.go
package entities

import (
	"time"

	"github.com/google/uuid"
)

// UserNotificationPreference stores per-user notification channel, muting, and lifecycle behaviors.
type UserNotificationPreference struct {
	ID             uuid.UUID `json:"id" gorm:"column:id;type:uuid;primaryKey" db:"id"`
	UserID         uuid.UUID `json:"user_id" gorm:"column:user_id;type:uuid;not null;uniqueIndex" db:"user_id"`
	UserType       string    `json:"user_type" gorm:"column:user_type;type:varchar(50);not null" db:"user_type"`
	InAppEnabled   bool      `json:"in_app_enabled" gorm:"column:in_app_enabled;not null;default:true" db:"in_app_enabled"`
	EmailEnabled   bool      `json:"email_enabled" gorm:"column:email_enabled;not null;default:true" db:"email_enabled"`
	PushEnabled    bool      `json:"push_enabled" gorm:"column:push_enabled;not null;default:true" db:"push_enabled"`
	SMSEnabled     bool      `json:"sms_enabled" gorm:"column:sms_enabled;not null;default:false" db:"sms_enabled"`
	WebhookEnabled bool      `json:"webhook_enabled" gorm:"column:webhook_enabled;not null;default:false" db:"webhook_enabled"`

	// Contact details
	EmailAddress *string `json:"email_address,omitempty" gorm:"column:email_address;type:varchar(255)" db:"email_address"`
	PhoneNumber  *string `json:"phone_number,omitempty" gorm:"column:phone_number;type:varchar(50)" db:"phone_number"`
	WebhookURL   *string `json:"webhook_url,omitempty" gorm:"column:webhook_url;type:varchar(500)" db:"webhook_url"`

	// Mute settings (PostgreSQL native text arrays)
	MutedServices          []string `json:"muted_services" gorm:"column:muted_services;type:text[];not null;default:'{}'" db:"muted_services"`
	MutedNotificationTypes []string `json:"muted_notification_types" gorm:"column:muted_notification_types;type:text[];not null;default:'{}'" db:"muted_notification_types"`
	MutedPriorities        []string `json:"muted_priorities" gorm:"column:muted_priorities;type:text[];not null;default:'{}'" db:"muted_priorities"`

	// Quiet hours (Note: DB expects 'time without time zone', use formatted strings "HH:MM:SS")
	QuietHoursEnabled  bool    `json:"quiet_hours_enabled" gorm:"column:quiet_hours_enabled;not null;default:false" db:"quiet_hours_enabled"`
	QuietHoursStart    *string `json:"quiet_hours_start,omitempty" gorm:"column:quiet_hours_start;type:time" db:"quiet_hours_start"`
	QuietHoursEnd      *string `json:"quiet_hours_end,omitempty" gorm:"column:quiet_hours_end;type:time" db:"quiet_hours_end"`
	QuietHoursTimezone string  `json:"quiet_hours_timezone" gorm:"column:quiet_hours_timezone;type:varchar(50);not null;default:'UTC'" db:"quiet_hours_timezone"`

	// Digest settings
	DigestEnabled    bool       `json:"digest_enabled" gorm:"column:digest_enabled;not null;default:false" db:"digest_enabled"`
	DigestFrequency  string     `json:"digest_frequency" gorm:"column:digest_frequency;type:varchar(20);not null;default:'daily'" db:"digest_frequency"`
	DigestTime       string     `json:"digest_time" gorm:"column:digest_time;type:time;not null;default:'09:00:00'" db:"digest_time"`
	LastDigestSentAt *time.Time `json:"last_digest_sent_at,omitempty" gorm:"column:last_digest_sent_at" db:"last_digest_sent_at"`

	// Auto-delete settings
	AutoDeleteEnabled   bool `json:"auto_delete_enabled" gorm:"column:auto_delete_enabled;not null;default:true" db:"auto_delete_enabled"`
	AutoDeleteDays      int  `json:"auto_delete_days" gorm:"column:auto_delete_days;not null;default:90" db:"auto_delete_days"`
	AutoDeleteReadOnly  bool `json:"auto_delete_read_only" gorm:"column:auto_delete_read_only;not null;default:true" db:"auto_delete_read_only"`
	AutoArchiveReadDays int  `json:"auto_archive_read_days" gorm:"column:auto_archive_read_days;not null;default:30" db:"auto_archive_read_days"`

	// Email batching
	EmailBatchEnabled       bool  `json:"email_batch_enabled" gorm:"column:email_batch_enabled;not null;default:true" db:"email_batch_enabled"`
	EmailBatchIntervalHours int16 `json:"email_batch_interval_hours" gorm:"column:email_batch_interval_hours;type:smallint;not null;default:1" db:"email_batch_interval_hours"`

	// Push preferences
	PushSoundEnabled bool `json:"push_sound_enabled" gorm:"column:push_sound_enabled;not null;default:true" db:"push_sound_enabled"`
	PushBadgeEnabled bool `json:"push_badge_enabled" gorm:"column:push_badge_enabled;not null;default:true" db:"push_badge_enabled"`

	// UI preferences
	DefaultPageSize int16  `json:"default_page_size" gorm:"column:default_page_size;type:smallint;not null;default:20" db:"default_page_size"`
	SortOrder       string `json:"sort_order" gorm:"column:sort_order;type:varchar(20);not null;default:'desc'" db:"sort_order"`
	GroupByService  bool   `json:"group_by_service" gorm:"column:group_by_service;not null;default:false" db:"group_by_service"`

	// Unsubscribe
	UnsubscribeToken *string `json:"unsubscribe_token,omitempty" gorm:"column:unsubscribe_token;type:varchar(255);index" db:"unsubscribe_token"`
	UnsubscribeAll   bool    `json:"unsubscribe_all" gorm:"column:unsubscribe_all;not null;default:false" db:"unsubscribe_all"`

	// Metadata
	CreatedAt     time.Time  `json:"created_at" gorm:"column:created_at;type:timestamp with time zone;not null" db:"created_at"`
	UpdatedAt     *time.Time `json:"updated_at,omitempty" gorm:"column:updated_at;type:timestamp with time zone" db:"updated_at"`
	LastUpdatedBy *string    `json:"last_updated_by,omitempty" gorm:"column:last_updated_by;type:varchar(255)" db:"last_updated_by"`
}

// TableName returns the exact PostgreSQL table name.
func (UserNotificationPreference) TableName() string {
	return "user_notification_preferences"
}

// DefaultPreferences evaluates a new standard model template instance.
func DefaultPreferences(userID uuid.UUID, userType string) *UserNotificationPreference {
	return &UserNotificationPreference{
		ID:                      uuid.New(),
		UserID:                  userID,
		UserType:                userType,
		InAppEnabled:            true,
		EmailEnabled:            true,
		PushEnabled:             true,
		SMSEnabled:              false,
		WebhookEnabled:          false,
		MutedServices:           []string{},
		MutedNotificationTypes:  []string{},
		MutedPriorities:         []string{},
		QuietHoursEnabled:       false,
		QuietHoursTimezone:      "UTC",
		DigestEnabled:           false,
		DigestFrequency:         "daily",
		DigestTime:              "09:00:00",
		AutoDeleteEnabled:       true,
		AutoDeleteDays:          90,
		AutoDeleteReadOnly:      true,
		AutoArchiveReadDays:     30,
		EmailBatchEnabled:       true,
		EmailBatchIntervalHours: 1,
		PushSoundEnabled:        true,
		PushBadgeEnabled:        true,
		DefaultPageSize:         20,
		SortOrder:               "desc",
		GroupByService:          false,
		UnsubscribeAll:          false,
		CreatedAt:               time.Now().UTC(),
	}
}

func (p *UserNotificationPreference) IsServiceMuted(service string) bool {
	for _, s := range p.MutedServices {
		if s == service {
			return true
		}
	}
	return false
}

func (p *UserNotificationPreference) IsNotificationTypeMuted(notifType string) bool {
	for _, t := range p.MutedNotificationTypes {
		if t == notifType {
			return true
		}
	}
	return false
}

func (p *UserNotificationPreference) IsPriorityMuted(priority string) bool {
	for _, pr := range p.MutedPriorities {
		if pr == priority {
			return true
		}
	}
	return false
}