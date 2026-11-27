package main

import (
	"database/sql"
	"fmt"
	"os"
	"time"

	_ "github.com/lib/pq"
)

func main() {
	// Get database URL from environment
	dbURL := os.Getenv("DATABASE_URL")
	if dbURL == "" {
		fmt.Println("ERROR: DATABASE_URL environment variable not set")
		os.Exit(1)
	}

	// Connect to database
	db, err := sql.Open("postgres", dbURL)
	if err != nil {
		fmt.Printf("ERROR: Failed to connect to database: %v\n", err)
		os.Exit(1)
	}
	defer db.Close()

	// Test connection
	if err := db.Ping(); err != nil {
		fmt.Printf("ERROR: Failed to ping database: %v\n", err)
		os.Exit(1)
	}

	fmt.Println("Connected to database successfully")

	// List all tables in notification schema
	fmt.Println("\n=== Tables in notification schema ===")
	rows, err := db.Query(`
		SELECT table_name 
		FROM information_schema.tables 
		WHERE table_schema = 'notification'
		ORDER BY table_name
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to query tables: %v\n", err)
		os.Exit(1)
	}
	defer rows.Close()

	for rows.Next() {
		var tableName string
		if err := rows.Scan(&tableName); err != nil {
			fmt.Printf("ERROR: Failed to scan row: %v\n", err)
			continue
		}
		fmt.Printf("  - %s\n", tableName)
	}

	// Check recent admin.profile.updated events
	fmt.Println("\n=== Recent admin.profile.updated events ===")
	rows2, err := db.Query(`
		SELECT 
			e.event_id,
			e.event_type,
			e.source_service,
			e.user_id,
			e.processed_at,
			e.created_at,
			CASE 
				WHEN n.id IS NOT NULL THEN 'NOTIFICATION_CREATED'
				ELSE 'NO_NOTIFICATION'
			END as notification_status,
			n.id as notification_id,
			n.notification_type,
			n.title,
			n.created_at as notification_created_at
		FROM notification.events e
		LEFT JOIN notification.notifications n ON n.metadata->>'eventId' = e.event_id::text
		WHERE e.event_type = 'admin.profile.updated'
		ORDER BY e.created_at DESC
		LIMIT 10
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to query events: %v\n", err)
		os.Exit(1)
	}
	defer rows2.Close()

	for rows2.Next() {
		var eventID, eventType, sourceService, userID string
		var processedAt, createdAt sql.NullTime
		var notificationStatus string
		var notificationID, notificationType, title sql.NullString
		var notificationCreatedAt sql.NullTime

		if err := rows2.Scan(&eventID, &eventType, &sourceService, &userID, &processedAt, &createdAt, &notificationStatus, &notificationID, &notificationType, &title, &notificationCreatedAt); err != nil {
			fmt.Printf("ERROR: Failed to scan row: %v\n", err)
			continue
		}

		fmt.Printf("Event ID: %s\n", eventID)
		fmt.Printf("  Type: %s\n", eventType)
		fmt.Printf("  Source: %s\n", sourceService)
		fmt.Printf("  User ID: %s\n", userID)
		fmt.Printf("  Processed At: %v\n", processedAt.Time)
		fmt.Printf("  Created At: %v\n", createdAt.Time)
		fmt.Printf("  Status: %s\n", notificationStatus)
		if notificationID.Valid {
			fmt.Printf("  Notification ID: %s\n", notificationID.String)
			fmt.Printf("  Notification Type: %s\n", notificationType.String)
			fmt.Printf("  Title: %s\n", title.String)
			fmt.Printf("  Notification Created: %v\n", notificationCreatedAt.Time)
		}
		fmt.Println()
	}

	// Check if there are any notifications with account_update type
	fmt.Println("\n=== Recent account_update notifications ===")
	rows3, err := db.Query(`
		SELECT 
			id,
			user_id,
			event_type,
			notification_type,
			title,
			message,
			is_read,
			is_archived,
			is_deleted,
			is_dismissed,
			created_at
		FROM notification.notifications
		WHERE notification_type = 'account_update'
		ORDER BY created_at DESC
		LIMIT 10
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to query notifications: %v\n", err)
		os.Exit(1)
	}
	defer rows3.Close()

	for rows3.Next() {
		var id, userID, eventType, notificationType, title, message string
		var isRead, isArchived, isDeleted, isDismissed bool
		var createdAt time.Time

		if err := rows3.Scan(&id, &userID, &eventType, &notificationType, &title, &message, &isRead, &isArchived, &isDeleted, &isDismissed, &createdAt); err != nil {
			fmt.Printf("ERROR: Failed to scan row: %v\n", err)
			continue
		}

		fmt.Printf("ID: %s\n", id)
		fmt.Printf("  User ID: %s\n", userID)
		fmt.Printf("  Event Type: %s\n", eventType)
		fmt.Printf("  Notification Type: %s\n", notificationType)
		fmt.Printf("  Title: %s\n", title)
		fmt.Printf("  Message: %s\n", message)
		fmt.Printf("  Is Read: %v\n", isRead)
		fmt.Printf("  Is Archived: %v\n", isArchived)
		fmt.Printf("  Is Deleted: %v\n", isDeleted)
		fmt.Printf("  Is Dismissed: %v\n", isDismissed)
		fmt.Printf("  Created At: %v\n", createdAt)
		fmt.Println()
	}

	// Check what GetByUserID would return
	fmt.Println("\n=== What GetByUserID would return ===")
	rows4, err := db.Query(`
		SELECT COUNT(*) as total
		FROM notification.notifications
		WHERE user_id = '11adabcd-664f-4c08-94f2-400b603d4bef' 
		  AND is_deleted = false 
		  AND is_archived = false
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to count notifications: %v\n", err)
		os.Exit(1)
	}
	defer rows4.Close()

	var total int64
	if rows4.Next() {
		if err := rows4.Scan(&total); err != nil {
			fmt.Printf("ERROR: Failed to scan count: %v\n", err)
			os.Exit(1)
		}
		fmt.Printf("Total notifications that would be returned: %d\n", total)
	}

	// Check all notifications regardless of status
	fmt.Println("\n=== All notifications for user (including archived/deleted) ===")
	rows5, err := db.Query(`
		SELECT 
			COUNT(*) as total,
			SUM(CASE WHEN is_deleted = false AND is_archived = false THEN 1 ELSE 0 END) as active,
			SUM(CASE WHEN is_archived = true THEN 1 ELSE 0 END) as archived,
			SUM(CASE WHEN is_deleted = true THEN 1 ELSE 0 END) as deleted,
			SUM(CASE WHEN is_dismissed = true THEN 1 ELSE 0 END) as dismissed
		FROM notification.notifications
		WHERE user_id = '11adabcd-664f-4c08-94f2-400b603d4bef'
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to get notification stats: %v\n", err)
		os.Exit(1)
	}
	defer rows5.Close()

	if rows5.Next() {
		var total, active, archived, deleted, dismissed int64
		if err := rows5.Scan(&total, &active, &archived, &deleted, &dismissed); err != nil {
			fmt.Printf("ERROR: Failed to scan stats: %v\n", err)
			os.Exit(1)
		}
		fmt.Printf("Total: %d\n", total)
		fmt.Printf("Active (not deleted/archived): %d\n", active)
		fmt.Printf("Archived: %d\n", archived)
		fmt.Printf("Deleted: %d\n", deleted)
		fmt.Printf("Dismissed: %d\n", dismissed)
	}
}
