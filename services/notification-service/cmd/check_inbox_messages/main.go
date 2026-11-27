package main

import (
	"database/sql"
	"fmt"
	"log"

	_ "github.com/lib/pq"
)

func main() {
	// Connect to database
	db, err := sql.Open("postgres", "postgresql://neondb_owner:***REMOVED-ROTATE***@ep-fragrant-bread-aqz5rywh-pooler.c-8.us-east-1.aws.neon.tech/neondb?sslmode=require&search_path=notification,public")
	if err != nil {
		log.Fatal(err)
	}
	defer db.Close()

	// Check inbox_messages table
	var inboxCount int
	err = db.QueryRow("SELECT COUNT(*) FROM notification.inbox_messages").Scan(&inboxCount)
	if err != nil {
		log.Printf("Error checking inbox_messages table: %v", err)
	} else {
		fmt.Printf("Inbox messages count: %d\n", inboxCount)
	}

	// Get recent inbox messages
	rows, err := db.Query(`
		SELECT event_id, event_type, source_service, user_id, created_at
		FROM notification.inbox_messages
		ORDER BY created_at DESC
		LIMIT 10
	`)
	if err != nil {
		log.Printf("Error querying inbox_messages: %v", err)
	} else {
		defer rows.Close()
		fmt.Println("\nRecent inbox messages:")
		for rows.Next() {
			var eventID, eventType, sourceService string
			var userID *string
			var createdAt string
			if err := rows.Scan(&eventID, &eventType, &sourceService, &userID, &createdAt); err != nil {
				log.Fatal(err)
			}
			fmt.Printf("  EventID: %s, Type: %s, Source: %s, UserID: %v, Created: %s\n", eventID, eventType, sourceService, userID, createdAt)
		}
	}

	// Check events table again
	var eventsCount int
	err = db.QueryRow("SELECT COUNT(*) FROM notification.events").Scan(&eventsCount)
	if err != nil {
		log.Printf("Error checking events table: %v", err)
	} else {
		fmt.Printf("\nEvents table count: %d\n", eventsCount)
	}
}
