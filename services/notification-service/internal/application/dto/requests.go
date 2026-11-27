// File: internal/application/dto/requests.go
package dto

import (
	"time"

	"github.com/google/uuid"
)

// ============================================================================
// Notification Request DTOs
// ============================================================================

// GetNotificationsRequest represents query parameters for fetching notifications
type GetNotificationsRequest struct {
	Page       int    `form:"page" json:"page" validate:"min=1"`
	PageSize   int    `form:"pageSize" json:"pageSize" validate:"min=1,max=100"`
	IsRead     *bool  `form:"isRead" json:"isRead,omitempty"`
	IsArchived *bool  `form:"isArchived" json:"isArchived,omitempty"`
	Priority   string `form:"priority" json:"priority,omitempty" validate:"omitempty,priority"`
	StartDate  string `form:"startDate" json:"startDate,omitempty" validate:"omitempty,datetime=2006-01-02"`
	EndDate    string `form:"endDate" json:"endDate,omitempty" validate:"omitempty,datetime=2006-01-02"`
}

// SetDefaults sets default values for optional fields
func (r *GetNotificationsRequest) SetDefaults() {
	if r.Page < 1 {
		r.Page = 1
	}
	if r.PageSize < 1 || r.PageSize > 100 {
		r.PageSize = 20
	}
}

// BulkOperationRequest represents a request for bulk operations (already exists, add validation)
type BulkOperationRequest struct {
	IDs []uuid.UUID `json:"ids" validate:"required,min=1,dive,uuid"`
}

// MarkReadRequest represents marking a single notification as read
type MarkReadRequest struct {
	NotificationID uuid.UUID `uri:"id" validate:"required,uuid"`
}

// ============================================================================
// Preference Request DTOs
// ============================================================================

// UpdatePreferencesRequest represents preference update request (extends existing)
type UpdatePreferencesRequest struct {
	InAppEnabled       *bool    `json:"inAppEnabled,omitempty"`
	EmailEnabled       *bool    `json:"emailEnabled,omitempty"`
	PushEnabled        *bool    `json:"pushEnabled,omitempty"`
	SMSEnabled         *bool    `json:"smsEnabled,omitempty"`
	WebhookEnabled     *bool    `json:"webhookEnabled,omitempty"`
	EmailAddress       *string  `json:"emailAddress,omitempty" validate:"omitempty,email"`
	PhoneNumber        *string  `json:"phoneNumber,omitempty"`
	WebhookURL         *string  `json:"webhookUrl,omitempty" validate:"omitempty,url"`
	MutedServices      []string `json:"mutedServices,omitempty"`
	MutedTypes         []string `json:"mutedNotificationTypes,omitempty"`
	MutedPriorities    []string `json:"mutedPriorities,omitempty" validate:"omitempty,dive,priority"`
	QuietHoursEnabled  *bool    `json:"quietHoursEnabled,omitempty"`
	QuietHoursStart    *string  `json:"quietHoursStart,omitempty" validate:"omitempty,time"`
	QuietHoursEnd      *string  `json:"quietHoursEnd,omitempty" validate:"omitempty,time"`
	QuietHoursTimezone *string  `json:"quietHoursTimezone,omitempty"`
	DigestEnabled      *bool    `json:"digestEnabled,omitempty"`
	DigestFrequency    *string  `json:"digestFrequency,omitempty" validate:"omitempty,digest_frequency"`
	DigestTime         *string  `json:"digestTime,omitempty" validate:"omitempty,time"`
	AutoDeleteEnabled  *bool    `json:"autoDeleteEnabled,omitempty"`
	AutoDeleteDays     *int     `json:"autoDeleteDays,omitempty" validate:"omitempty,min=1,max=365"`
	DefaultPageSize    *int16   `json:"defaultPageSize,omitempty" validate:"omitempty,min=5,max=100"`
	SortOrder          *string  `json:"sortOrder,omitempty" validate:"omitempty,oneof=asc desc"`
	GroupByService     *bool    `json:"groupByService,omitempty"`
}

// MuteServiceRequest represents request to mute/unmute a service
type MuteServiceRequest struct {
	Service string `json:"service" validate:"required,min=1,max=100"`
}

// MuteTypeRequest represents request to mute/unmute a notification type
type MuteTypeRequest struct {
	NotificationType string `json:"notificationType" validate:"required,min=1,max=100"`
}

// QuietHoursRequest represents quiet hours update request
type QuietHoursRequest struct {
	Enabled  bool    `json:"enabled"`
	Start    *string `json:"start,omitempty" validate:"omitempty,time"`
	End      *string `json:"end,omitempty" validate:"omitempty,time"`
	Timezone *string `json:"timezone,omitempty" validate:"omitempty,timezone"`
}

// DigestRequest represents digest settings update request
type DigestRequest struct {
	Enabled   bool    `json:"enabled"`
	Frequency *string `json:"frequency,omitempty" validate:"omitempty,digest_frequency"`
	Time      *string `json:"time,omitempty" validate:"omitempty,time"`
}

// ============================================================================
// Device Request DTOs
// ============================================================================

// RegisterDeviceRequest represents device registration request (enhance with validation)
type RegisterDeviceRequest struct {
	DeviceID     string  `json:"deviceId" validate:"required,min=1,max=255"`
	DeviceName   *string `json:"deviceName,omitempty" validate:"omitempty,max=255"`
	DeviceType   *string `json:"deviceType,omitempty" validate:"omitempty,oneof=ios android web desktop"`
	DeviceModel  *string `json:"deviceModel,omitempty" validate:"omitempty,max=100"`
	OSVersion    *string `json:"osVersion,omitempty" validate:"omitempty,max=50"`
	AppVersion   *string `json:"appVersion,omitempty" validate:"omitempty,max=50"`
	PushToken    string  `json:"pushToken" validate:"required,min=1,max=500"`
	PushProvider *string `json:"pushProvider,omitempty" validate:"omitempty,oneof=fcm apns webpush"`
	Timezone     *string `json:"timezone,omitempty" validate:"omitempty,timezone"`
	Language     *string `json:"language,omitempty" validate:"omitempty,min=2,max=10"`
}

// DeviceIDRequest represents request with device ID in URL
type DeviceIDRequest struct {
	DeviceID string `uri:"device_id" validate:"required,uuid_or_string"`
}

// ============================================================================
// Admin Request DTOs
// ============================================================================

// DailyAnalyticsRequest represents query for daily analytics
type DailyAnalyticsRequest struct {
	StartDate        string  `form:"start_date" json:"start_date" validate:"omitempty,datetime=2006-01-02"`
	EndDate          string  `form:"end_date" json:"end_date" validate:"omitempty,datetime=2006-01-02"`
	SourceService    *string `form:"source_service" json:"source_service,omitempty"`
	NotificationType *string `form:"notification_type" json:"notification_type,omitempty"`
	UserType         *string `form:"user_type" json:"user_type,omitempty" validate:"omitempty,user_type"`
}

// SetDefaults sets default date range (last 7 days)
func (r *DailyAnalyticsRequest) SetDefaults() {
	if r.StartDate == "" {
		r.StartDate = time.Now().AddDate(0, 0, -7).Format("2006-01-02")
	}
	if r.EndDate == "" {
		r.EndDate = time.Now().Format("2006-01-02")
	}
}

// UserAnalyticsRequest represents query for user analytics
type UserAnalyticsRequest struct {
	UserID    string `uri:"user_id" validate:"required,uuid"`
	StartDate string `form:"start_date" json:"start_date" validate:"omitempty,datetime=2006-01-02"`
	EndDate   string `form:"end_date" json:"end_date" validate:"omitempty,datetime=2006-01-02"`
}


// UpdatePreferenceRequest represents preference update request
type UpdatePreferenceRequest struct {
	InAppEnabled       *bool    `json:"inAppEnabled,omitempty"`
	EmailEnabled       *bool    `json:"emailEnabled,omitempty"`
	PushEnabled        *bool    `json:"pushEnabled,omitempty"`
	SMSEnabled         *bool    `json:"smsEnabled,omitempty"`
	WebhookEnabled     *bool    `json:"webhookEnabled,omitempty"`
	EmailAddress       *string  `json:"emailAddress,omitempty" validate:"omitempty,email"`
	PhoneNumber        *string  `json:"phoneNumber,omitempty"`
	WebhookURL         *string  `json:"webhookUrl,omitempty" validate:"omitempty,url"`
	MutedServices      []string `json:"mutedServices,omitempty"`
	MutedTypes         []string `json:"mutedNotificationTypes,omitempty"`
	MutedPriorities    []string `json:"mutedPriorities,omitempty" validate:"omitempty,dive,priority"`
	QuietHoursEnabled  *bool    `json:"quietHoursEnabled,omitempty"`
	QuietHoursStart    *string  `json:"quietHoursStart,omitempty" validate:"omitempty,time"`
	QuietHoursEnd      *string  `json:"quietHoursEnd,omitempty" validate:"omitempty,time"`
	QuietHoursTimezone *string  `json:"quietHoursTimezone,omitempty"`
	DigestEnabled      *bool    `json:"digestEnabled,omitempty"`
	DigestFrequency    *string  `json:"digestFrequency,omitempty" validate:"omitempty,digest_frequency"`
	DigestTime         *string  `json:"digestTime,omitempty" validate:"omitempty,time"`
	AutoDeleteEnabled  *bool    `json:"autoDeleteEnabled,omitempty"`
	AutoDeleteDays     *int     `json:"autoDeleteDays,omitempty" validate:"omitempty,min=1,max=365"`
}