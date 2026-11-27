// File: internal/domain/entities/analytics.go
package entities

import (
	"time"
)

// NotificationAnalyticsDaily stores daily aggregated notification metrics.
type NotificationAnalyticsDaily struct {
	ID               int64     `json:"id" gorm:"column:id;primaryKey"`
	AnalyticsDate    time.Time `json:"analytics_date" gorm:"column:analytics_date;type:date;not null;uniqueIndex:idx_analytics_composite,priority:1" db:"analytics_date"`
	SourceService    *string   `json:"source_service,omitempty" gorm:"column:source_service;type:varchar(100);uniqueIndex:idx_analytics_composite,priority:2" db:"source_service"`
	NotificationType *string   `json:"notification_type,omitempty" gorm:"column:notification_type;type:varchar(100);uniqueIndex:idx_analytics_composite,priority:3" db:"notification_type"`
	UserType         *string   `json:"user_type,omitempty" gorm:"column:user_type;type:varchar(50);uniqueIndex:idx_analytics_composite,priority:4" db:"user_type"`

	// Counters
	TotalSent      int `json:"total_sent" gorm:"column:total_sent;not null;default:0" db:"total_sent"`
	TotalDelivered int `json:"total_delivered" gorm:"column:total_delivered;not null;default:0" db:"total_delivered"`
	TotalRead      int `json:"total_read" gorm:"column:total_read;not null;default:0" db:"total_read"`
	TotalClicked   int `json:"total_clicked" gorm:"column:total_clicked;not null;default:0" db:"total_clicked"`
	TotalDismissed int `json:"total_dismissed" gorm:"column:total_dismissed;not null;default:0" db:"total_dismissed"`
	TotalArchived  int `json:"total_archived" gorm:"column:total_archived;not null;default:0" db:"total_archived"`
	TotalDeleted   int `json:"total_deleted" gorm:"column:total_deleted;not null;default:0" db:"total_deleted"`

	// Unique users
	UniqueUsersReached int `json:"unique_users_reached" gorm:"column:unique_users_reached;not null;default:0" db:"unique_users_reached"`
	UniqueUsersRead    int `json:"unique_users_read" gorm:"column:unique_users_read;not null;default:0" db:"unique_users_read"`

	// Rates
	ReadRate         *float64 `json:"read_rate,omitempty" gorm:"column:read_rate" db:"read_rate"`
	ClickThroughRate *float64 `json:"click_through_rate,omitempty" gorm:"column:click_through_rate" db:"click_through_rate"`

	// Time metrics
	AvgTimeToReadSeconds    *int `json:"avg_time_to_read_seconds,omitempty" gorm:"column:avg_time_to_read_seconds" db:"avg_time_to_read_seconds"`
	AvgTimeToDismissSeconds *int `json:"avg_time_to_dismiss_seconds,omitempty" gorm:"column:avg_time_to_dismiss_seconds" db:"avg_time_to_dismiss_seconds"`

	// Channel breakdown
	InAppCount int       `json:"in_app_count" gorm:"column:in_app_count;not null;default:0" db:"in_app_count"`
	EmailCount int       `json:"email_count" gorm:"column:email_count;not null;default:0" db:"email_count"`
	PushCount  int       `json:"push_count" gorm:"column:push_count;not null;default:0" db:"push_count"`
	SmsCount   int       `json:"sms_count" gorm:"column:sms_count;not null;default:0" db:"sms_count"`
	CreatedAt  time.Time `json:"created_at" gorm:"column:created_at;not null" db:"created_at"`
}

// TableName returns the exact PostgreSQL table name.
func (NotificationAnalyticsDaily) TableName() string {
	return "notification_analytics_daily"
}

// CalculateRates executes internal dynamic metrics conversions.
func (a *NotificationAnalyticsDaily) CalculateRates() {
	if a.TotalDelivered > 0 {
		rate := (float64(a.TotalRead) / float64(a.TotalDelivered)) * 100
		a.ReadRate = &rate
	}
	if a.TotalRead > 0 {
		ctr := (float64(a.TotalClicked) / float64(a.TotalRead)) * 100
		a.ClickThroughRate = &ctr
	}
}

func (a *NotificationAnalyticsDaily) IncrementSent() {
	a.TotalSent++
}

func (a *NotificationAnalyticsDaily) IncrementDelivered() {
	a.TotalDelivered++
}

func (a *NotificationAnalyticsDaily) IncrementRead() {
	a.TotalRead++
}

func (a *NotificationAnalyticsDaily) IncrementClicked() {
	a.TotalClicked++
}