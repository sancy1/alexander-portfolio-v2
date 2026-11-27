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
	fmt.Println("\n=== Checking Migration Status ===\n")

	// Check if events table exists
	var eventsTableExists bool
	err = db.QueryRow(`
		SELECT EXISTS (
			SELECT FROM information_schema.tables 
			WHERE table_schema = 'notification' 
			AND table_name = 'events'
		)
	`).Scan(&eventsTableExists)

	if err != nil {
		fmt.Printf("ERROR: Failed to check events table: %v\n", err)
	} else {
		fmt.Printf("✅ notification.events table: %v\n", eventsTableExists)
	}

	// Check if event_routing_config table exists
	var routingTableExists bool
	err = db.QueryRow(`
		SELECT EXISTS (
			SELECT FROM information_schema.tables 
			WHERE table_schema = 'notification' 
			AND table_name = 'event_routing_config'
		)
	`).Scan(&routingTableExists)

	if err != nil {
		fmt.Printf("ERROR: Failed to check routing table: %v\n", err)
	} else {
		fmt.Printf("✅ notification.event_routing_config table: %v\n", routingTableExists)
	}

	// Check if outbox_message_consumers table exists
	var consumersTableExists bool
	err = db.QueryRow(`
		SELECT EXISTS (
			SELECT FROM information_schema.tables 
			WHERE table_schema = 'notification' 
			AND table_name = 'outbox_message_consumers'
		)
	`).Scan(&consumersTableExists)

	if err != nil {
		fmt.Printf("ERROR: Failed to check consumers table: %v\n", err)
	} else {
		fmt.Printf("✅ notification.outbox_message_consumers table: %v\n", consumersTableExists)
	}

	// Check routing configurations
	fmt.Println("\n=== Routing Configurations ===")
	rows, err := db.Query(`
		SELECT source_service, event_type, notification_type, is_active
		FROM notification.event_routing_config
		ORDER BY source_service, event_type
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to query routing configs: %v\n", err)
	} else {
		defer rows.Close()
		fmt.Printf("%-25s %-30s %-20s %s\n", "Source Service", "Event Type", "Notification Type", "Active")
		fmt.Println("--------------------------------------------------------------------------------")
		for rows.Next() {
			var sourceService, eventType, notificationType string
			var isActive bool
			if err := rows.Scan(&sourceService, &eventType, &notificationType, &isActive); err != nil {
				fmt.Printf("ERROR: Failed to scan row: %v\n", err)
				continue
			}
			fmt.Printf("%-25s %-30s %-20s %v\n", sourceService, eventType, notificationType, isActive)
		}
	}

	// Check events count
	fmt.Println("\n=== Events Summary ===")
	var totalEvents int
	err = db.QueryRow(`SELECT COUNT(*) FROM notification.events`).Scan(&totalEvents)
	if err != nil {
		fmt.Printf("ERROR: Failed to count events: %v\n", err)
	} else {
		fmt.Printf("Total events in notification.events: %d\n", totalEvents)
	}

	var landingPageEvents int
	err = db.QueryRow(`SELECT COUNT(*) FROM notification.events WHERE source_service = 'landing-page-service'`).Scan(&landingPageEvents)
	if err != nil {
		fmt.Printf("ERROR: Failed to count landing-page events: %v\n", err)
	} else {
		fmt.Printf("Landing-page-service events: %d\n", landingPageEvents)
	}

	var contentUpdatedEvents int
	err = db.QueryRow(`SELECT COUNT(*) FROM notification.events WHERE event_type = 'content.updated'`).Scan(&contentUpdatedEvents)
	if err != nil {
		fmt.Printf("ERROR: Failed to count content.updated events: %v\n", err)
	} else {
		fmt.Printf("content.updated events: %d\n", contentUpdatedEvents)
	}

	fmt.Println("\n=== Migration Check Complete ===")
}
