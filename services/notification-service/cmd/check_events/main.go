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

	// Check if events table exists
	var tableExists bool
	err = db.QueryRow("SELECT EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'notification' AND table_name = 'events')").Scan(&tableExists)
	if err != nil {
		log.Fatal(err)
	}
	fmt.Printf("Events table exists: %v\n", tableExists)

	// Count events
	var count int
	err = db.QueryRow("SELECT COUNT(*) FROM notification.events").Scan(&count)
	if err != nil {
		log.Fatal(err)
	}
	fmt.Printf("Total events: %d\n", count)

	// Get recent events
	rows, err := db.Query("SELECT id, event_id, event_type, source_service, user_id, created_at FROM notification.events ORDER BY created_at DESC LIMIT 5")
	if err != nil {
		log.Fatal(err)
	}
	defer rows.Close()

	for rows.Next() {
		var id, eventID, eventType, sourceService string
		var userID *string
		var createdAt string
		err := rows.Scan(&id, &eventID, &eventType, &sourceService, &userID, &createdAt)
		if err != nil {
			log.Fatal(err)
		}
		fmt.Printf("Event: %s, Type: %s, Source: %s, UserID: %v, Created: %s\n", eventID, eventType, sourceService, userID, createdAt)
	}
}
