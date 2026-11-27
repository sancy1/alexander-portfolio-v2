package main

import (
	"database/sql"
	"fmt"
	"os"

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

	// Update admin.profile.updated to have normal priority
	fmt.Println("\n=== Updating admin.profile.updated priority to 'normal' ===")
	result, err := db.Exec(`
		UPDATE notification.event_routing_config
		SET priority = 'normal'
		WHERE event_type = 'admin.profile.updated'
		  AND source_service = 'auth-service'
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to update priority: %v\n", err)
		os.Exit(1)
	}

	rowsAffected, err := result.RowsAffected()
	if err != nil {
		fmt.Printf("ERROR: Failed to get rows affected: %v\n", err)
		os.Exit(1)
	}
	fmt.Printf("✅ Updated %d row(s)\n", rowsAffected)

	// Verify the update
	fmt.Println("\n=== Verifying update ===")
	rows, err := db.Query(`
		SELECT 
			event_type,
			source_service,
			priority,
			notification_type,
			is_active
		FROM notification.event_routing_config
		WHERE event_type = 'admin.profile.updated'
		  AND source_service = 'auth-service'
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to verify update: %v\n", err)
		os.Exit(1)
	}
	defer rows.Close()

	for rows.Next() {
		var eventType, sourceService, priority, notificationType string
		var isActive bool

		if err := rows.Scan(&eventType, &sourceService, &priority, &notificationType, &isActive); err != nil {
			fmt.Printf("ERROR: Failed to scan row: %v\n", err)
			continue
		}

		fmt.Printf("✅ Event Type: %s\n", eventType)
		fmt.Printf("   Source Service: %s\n", sourceService)
		fmt.Printf("   Priority: %s\n", priority)
		fmt.Printf("   Notification Type: %s\n", notificationType)
		fmt.Printf("   Is Active: %v\n", isActive)
	}

	fmt.Println("\n✅ Priority updated successfully!")
	fmt.Println("   New notifications will now appear at the top of the list")
}
