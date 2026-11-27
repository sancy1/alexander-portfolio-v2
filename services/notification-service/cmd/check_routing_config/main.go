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

	// Check routing configuration for admin.profile.updated
	fmt.Println("\n=== Routing Configuration for admin.profile.updated ===")
	rows, err := db.Query(`
		SELECT event_type, source_service, is_active, notification_type, priority
		FROM notification.event_routing_config
		WHERE event_type = 'admin.profile.updated'
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to query routing config: %v\n", err)
		os.Exit(1)
	}
	defer rows.Close()

	count := 0
	for rows.Next() {
		var eventType, sourceService, notificationType, priority string
		var isActive bool

		if err := rows.Scan(&eventType, &sourceService, &isActive, &notificationType, &priority); err != nil {
			fmt.Printf("ERROR: Failed to scan row: %v\n", err)
			continue
		}

		fmt.Printf("✅ Event Type: %s\n", eventType)
		fmt.Printf("   Source Service: %s\n", sourceService)
		fmt.Printf("   Is Active: %v\n", isActive)
		fmt.Printf("   Notification Type: %s\n", notificationType)
		fmt.Printf("   Priority: %s\n", priority)
		fmt.Println()
		count++
	}

	if count == 0 {
		fmt.Println("❌ NO ROUTING CONFIGURATION FOUND for admin.profile.updated")
		fmt.Println("   This is why no notification is being generated!")
	} else {
		fmt.Printf("✅ Found %d routing configuration(s)\n", count)
	}

	// Check all routing configurations
	fmt.Println("\n=== All Routing Configurations ===")
	rows2, err := db.Query(`
		SELECT event_type, source_service, is_active, notification_type
		FROM notification.event_routing_config
		ORDER BY event_type, source_service
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to query all routing configs: %v\n", err)
		os.Exit(1)
	}
	defer rows2.Close()

	for rows2.Next() {
		var eventType, sourceService, notificationType string
		var isActive bool

		if err := rows2.Scan(&eventType, &sourceService, &isActive, &notificationType); err != nil {
			fmt.Printf("ERROR: Failed to scan row: %v\n", err)
			continue
		}

		status := "❌"
		if isActive {
			status = "✅"
		}
		fmt.Printf("%s %s (%s) -> %s\n", status, eventType, sourceService, notificationType)
	}
}
