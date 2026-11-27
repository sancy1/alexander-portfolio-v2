// File: internal/application/dto/responses.go
package dto

import (
	"time"

	"github.com/google/uuid"
)

// ============================================================================
// Notification DTOs
// ============================================================================

// NotificationResponseDTO represents a notification in API responses
type NotificationResponseDTO struct {
	ID               uuid.UUID              `json:"id"`
	UserID           uuid.UUID              `json:"userId"`
	UserType         string                 `json:"userType"`
	SourceService    string                 `json:"sourceService"`
	EventType        string                 `json:"eventType"`
	NotificationType string                 `json:"notificationType"`
	Title            string                 `json:"title"`
	Message          string                 `json:"message"`
	ShortMessage     string                 `json:"shortMessage,omitempty"`
	Priority         string                 `json:"priority"`
	IsCritical       bool                   `json:"isCritical"`
	Metadata         map[string]interface{} `json:"metadata,omitempty"`
	Actions          map[string]interface{} `json:"actions,omitempty"`
	IsRead           bool                   `json:"isRead"`
	IsArchived       bool                   `json:"isArchived"`
	IsDeleted        bool                   `json:"isDeleted"`
	IsDismissed      bool                   `json:"isDismissed"`
	IsFlagged        bool                   `json:"isFlagged"`
	IsPinned         bool                   `json:"isPinned"`
	CreatedAt        time.Time              `json:"createdAt"`
	ReadAt           *time.Time             `json:"readAt,omitempty"`
	DeliveredAt      *time.Time             `json:"deliveredAt,omitempty"`
	SeenAt           *time.Time             `json:"seenAt,omitempty"`
	ExpiresAt        *time.Time             `json:"expiresAt,omitempty"`
}

// PaginatedResponse represents a paginated list response
type PaginatedResponse struct {
	Data       interface{} `json:"data"`
	Total      int64       `json:"total"`
	Page       int         `json:"page"`
	PageSize   int         `json:"pageSize"`
	TotalPages int         `json:"totalPages"`
}

// UnreadCountResponse represents the unread count response
type UnreadCountResponse struct {
	UnreadCount int64 `json:"unreadCount"`
}

// ============================================================================
// Preference DTOs
// ============================================================================

// PreferenceResponseDTO represents user notification preferences
type PreferenceResponseDTO struct {
	ID                     uuid.UUID `json:"id"`
	UserID                 uuid.UUID `json:"userId"`
	UserType               string    `json:"userType"`
	InAppEnabled           bool      `json:"inAppEnabled"`
	EmailEnabled           bool      `json:"emailEnabled"`
	PushEnabled            bool      `json:"pushEnabled"`
	SMSEnabled             bool      `json:"smsEnabled"`
	WebhookEnabled         bool      `json:"webhookEnabled"`
	EmailAddress           *string   `json:"emailAddress,omitempty"`
	PhoneNumber            *string   `json:"phoneNumber,omitempty"`
	WebhookURL             *string   `json:"webhookUrl,omitempty"`
	MutedServices          []string  `json:"mutedServices"`
	MutedNotificationTypes []string  `json:"mutedNotificationTypes"`
	MutedPriorities        []string  `json:"mutedPriorities"`
	QuietHoursEnabled      bool      `json:"quietHoursEnabled"`
	QuietHoursStart        *string   `json:"quietHoursStart,omitempty"`
	QuietHoursEnd          *string   `json:"quietHoursEnd,omitempty"`
	QuietHoursTimezone     string    `json:"quietHoursTimezone"`
	DigestEnabled          bool      `json:"digestEnabled"`
	DigestFrequency        string    `json:"digestFrequency"`
	DigestTime             string    `json:"digestTime"`
	AutoDeleteEnabled      bool      `json:"autoDeleteEnabled"`
	AutoDeleteDays         int       `json:"autoDeleteDays"`
	AutoDeleteReadOnly     bool      `json:"autoDeleteReadOnly"`
	AutoArchiveReadDays    int       `json:"autoArchiveReadDays"`
	DefaultPageSize        int16     `json:"defaultPageSize"`
	SortOrder              string    `json:"sortOrder"`
	GroupByService         bool      `json:"groupByService"`
}

// ============================================================================
// Device DTOs
// ============================================================================

// DeviceResponseDTO represents device in API responses
type DeviceResponseDTO struct {
	ID           uuid.UUID `json:"id"`
	UserID       uuid.UUID `json:"userId"`
	DeviceID     string    `json:"deviceId"`
	DeviceName   *string   `json:"deviceName,omitempty"`
	DeviceType   *string   `json:"deviceType,omitempty"`
	DeviceModel  *string   `json:"deviceModel,omitempty"`
	OSVersion    *string   `json:"osVersion,omitempty"`
	AppVersion   *string   `json:"appVersion,omitempty"`
	PushProvider *string   `json:"pushProvider,omitempty"`
	IsActive     bool      `json:"isActive"`
	LastActiveAt *string   `json:"lastActiveAt,omitempty"`
	CreatedAt    string    `json:"createdAt"`
}

// ============================================================================
// Analytics DTOs
// ============================================================================

// AnalyticsResponseDTO represents daily analytics response
type AnalyticsResponseDTO struct {
	Date               string   `json:"date"`
	SourceService      *string  `json:"sourceService,omitempty"`
	NotificationType   *string  `json:"notificationType,omitempty"`
	UserType           *string  `json:"userType,omitempty"`
	TotalSent          int      `json:"totalSent"`
	TotalDelivered     int      `json:"totalDelivered"`
	TotalRead          int      `json:"totalRead"`
	TotalClicked       int      `json:"totalClicked"`
	TotalDismissed     int      `json:"totalDismissed"`
	TotalArchived      int      `json:"totalArchived"`
	TotalDeleted       int      `json:"totalDeleted"`
	UniqueUsersReached int      `json:"uniqueUsersReached"`
	UniqueUsersRead    int      `json:"uniqueUsersRead"`
	ReadRate           *float64 `json:"readRate,omitempty"`
	ClickThroughRate   *float64 `json:"clickThroughRate,omitempty"`
}