package main

import (
	"database/sql"
	"fmt"
	"log"

	_ "github.com/lib/pq"
)

func main() {
	// Connect to database
	db, err := sql.Open("postgres", "postgresql://neondb_owner:***REMOVED-ROTATE***@ep-fragrant-bread-aqz5rywh.c-8.us-east-1.aws.neon.tech/neondb?sslmode=require&search_path=notification,public")
	if err != nil {
		log.Fatal(err)
	}
	defer db.Close()

	// Check routing configurations for landing-page-service
	rows, err := db.Query(`
		SELECT id, source_service, event_type, event_version, notification_type, priority, title_template, message_template, is_active
		FROM notification.event_routing_config
		WHERE source_service = 'landing-page-service'
		ORDER BY event_type
	`)
	if err != nil {
		log.Fatal(err)
	}
	defer rows.Close()

	fmt.Println("Routing configurations for landing-page-service:")
	fmt.Println("==========================================")
	count := 0
	for rows.Next() {
		var id int
		var sourceService, eventType, eventVersion, notificationType, priority, titleTemplate, messageTemplate string
		var isActive bool
		
		if err := rows.Scan(&id, &sourceService, &eventType, &eventVersion, &notificationType, &priority, &titleTemplate, &messageTemplate, &isActive); err != nil {
			log.Fatal(err)
		}
		
		fmt.Printf("ID: %d\n", id)
		fmt.Printf("  Source Service: %s\n", sourceService)
		fmt.Printf("  Event Type: %s\n", eventType)
		fmt.Printf("  Event Version: %s\n", eventVersion)
		fmt.Printf("  Notification Type: %s\n", notificationType)
		fmt.Printf("  Priority: %s\n", priority)
		fmt.Printf("  Title Template: %s\n", titleTemplate)
		fmt.Printf("  Message Template: %s\n", messageTemplate)
		fmt.Printf("  Is Active: %v\n", isActive)
		fmt.Println()
		count++
	}
	
	if count == 0 {
		fmt.Println("No routing configurations found for landing-page-service")
	} else {
		fmt.Printf("Total routing configurations: %d\n", count)
	}
}
