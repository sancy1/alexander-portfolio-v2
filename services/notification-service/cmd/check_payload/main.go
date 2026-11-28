package main

import (
	"database/sql"
	"fmt"
	"log"
	"os"

	_ "github.com/lib/pq"
)

func main() {
	// Connect to database
	db, err := sql.Open("postgres", os.Getenv("DATABASE_URL"))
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
