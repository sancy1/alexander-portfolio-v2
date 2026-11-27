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

	// Get one recent inbox message to see the payload format
	var eventID, eventType string
	var payload []byte
	var receivedAt string
	
	err = db.QueryRow(`
		SELECT event_id, event_type, payload, received_at
		FROM notification.inbox_messages
		ORDER BY received_at DESC
		LIMIT 1
	`).Scan(&eventID, &eventType, &payload, &receivedAt)
	
	if err != nil {
		log.Fatal(err)
	}

	fmt.Printf("EventID: %s\n", eventID)
	fmt.Printf("EventType: %s\n", eventType)
	fmt.Printf("ReceivedAt: %s\n", receivedAt)
	fmt.Printf("Payload: %s\n", string(payload))
	fmt.Printf("Payload length: %d\n", len(payload))
}
