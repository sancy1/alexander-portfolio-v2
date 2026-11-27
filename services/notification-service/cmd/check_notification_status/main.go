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

	// Check notification status for admin.profile.updated events
	fmt.Println("\n=== Notification Status for admin.profile.updated ===")
	rows, err := db.Query(`
		SELECT 
			n.id,
			n.user_id,
			n.event_type,
			n.notification_type,
			n.title,
			n.is_read,
			n.is_archived,
			n.is_deleted,
			n.is_dismissed,
			n.created_at,
			n.archived_at,
			n.deleted_at,
			n.dismissed_at
		FROM notification.notifications n
		WHERE n.event_type = 'admin.profile.updated'
		ORDER BY n.created_at DESC
		LIMIT 10
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to query notifications: %v\n", err)
		os.Exit(1)
	}
	defer rows.Close()

	for rows.Next() {
		var id, userID, eventType, notificationType, title string
		var isRead, isArchived, isDeleted, isDismissed bool
		var createdAt time.Time
		var archivedAt, deletedAt, dismissedAt sql.NullTime

		if err := rows.Scan(&id, &userID, &eventType, &notificationType, &title, &isRead, &isArchived, &isDeleted, &isDismissed, &createdAt, &archivedAt, &deletedAt, &dismissedAt); err != nil {
			fmt.Printf("ERROR: Failed to scan row: %v\n", err)
			continue
		}

		fmt.Printf("ID: %s\n", id)
		fmt.Printf("  User ID: %s\n", userID)
		fmt.Printf("  Event Type: %s\n", eventType)
		fmt.Printf("  Notification Type: %s\n", notificationType)
		fmt.Printf("  Title: %s\n", title)
		fmt.Printf("  Is Read: %v\n", isRead)
		fmt.Printf("  Is Archived: %v\n", isArchived)
		fmt.Printf("  Is Deleted: %v\n", isDeleted)
		fmt.Printf("  Is Dismissed: %v\n", isDismissed)
		fmt.Printf("  Created At: %v\n", createdAt)
		if archivedAt.Valid {
			fmt.Printf("  Archived At: %v\n", archivedAt.Time)
		}
		if deletedAt.Valid {
			fmt.Printf("  Deleted At: %v\n", deletedAt.Time)
		}
		if dismissedAt.Valid {
			fmt.Printf("  Dismissed At: %v\n", dismissedAt.Time)
		}
		fmt.Println()
	}

	// Check what GetByUserID would return
	fmt.Println("\n=== What GetByUserID would return ===")
	rows2, err := db.Query(`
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
	defer rows2.Close()

	var total int64
	if rows2.Next() {
		if err := rows2.Scan(&total); err != nil {
			fmt.Printf("ERROR: Failed to scan count: %v\n", err)
			os.Exit(1)
		}
		fmt.Printf("Total notifications that would be returned: %d\n", total)
	}

	// Check all notifications regardless of status
	fmt.Println("\n=== All notifications for user (including archived/deleted) ===")
	rows3, err := db.Query(`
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
	defer rows3.Close()

	if rows3.Next() {
		var total, active, archived, deleted, dismissed int64
		if err := rows3.Scan(&total, &active, &archived, &deleted, &dismissed); err != nil {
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
