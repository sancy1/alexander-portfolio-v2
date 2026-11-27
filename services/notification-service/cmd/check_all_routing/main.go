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

	// Check all routing configurations
	rows, err := db.Query(`
		SELECT DISTINCT source_service, COUNT(*) as count
		FROM notification.event_routing_config
		GROUP BY source_service
		ORDER BY source_service
	`)
	if err != nil {
		log.Fatal(err)
	}
	defer rows.Close()

	fmt.Println("Routing configurations by source service:")
	fmt.Println("========================================")
	for rows.Next() {
		var sourceService string
		var count int
		
		if err := rows.Scan(&sourceService, &count); err != nil {
			log.Fatal(err)
		}
		
		fmt.Printf("  %s: %d configurations\n", sourceService, count)
	}
}
