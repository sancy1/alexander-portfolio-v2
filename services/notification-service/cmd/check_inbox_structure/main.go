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

	// Check inbox_messages table structure
	rows, err := db.Query(`
		SELECT column_name, data_type, is_nullable
		FROM information_schema.columns
		WHERE table_schema = 'notification' AND table_name = 'inbox_messages'
		ORDER BY ordinal_position
	`)
	if err != nil {
		log.Fatal(err)
	}
	defer rows.Close()

	fmt.Println("inbox_messages table structure:")
	for rows.Next() {
		var name, dataType, nullable string
		if err := rows.Scan(&name, &dataType, &nullable); err != nil {
			log.Fatal(err)
		}
		fmt.Printf("  %s: %s (%s)\n", name, dataType, nullable)
	}

	// Get recent inbox messages with correct columns
	rows2, err := db.Query(`
		SELECT event_id, event_type, payload, received_at
		FROM notification.inbox_messages
		ORDER BY received_at DESC
		LIMIT 5
	`)
	if err != nil {
		log.Printf("Error querying inbox_messages: %v", err)
	} else {
		defer rows2.Close()
		fmt.Println("\nRecent inbox messages:")
		for rows2.Next() {
			var eventID, eventType string
			var payload []byte
			var receivedAt string
			if err := rows2.Scan(&eventID, &eventType, &payload, &receivedAt); err != nil {
				log.Fatal(err)
			}
			fmt.Printf("  EventID: %s, Type: %s, Received: %s\n", eventID, eventType, receivedAt)
			fmt.Printf("    Payload: %s\n", string(payload))
		}
	}
}
