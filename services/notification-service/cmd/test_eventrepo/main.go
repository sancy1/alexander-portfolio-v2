package main

import (
	"fmt"
	"log"

	"github.com/jmoiron/sqlx"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/repositories"
	_ "github.com/lib/pq"
)

func main() {
	// Connect to database
	db, err := sqlx.Connect("postgres", "postgresql://neondb_owner:***REMOVED-ROTATE***@ep-fragrant-bread-aqz5rywh-pooler.c-8.us-east-1.aws.neon.tech/neondb?sslmode=require&search_path=notification,public")
	if err != nil {
		log.Fatal(err)
	}
	defer db.Close()

	// Create event repository
	eventRepo := repositories.NewEventRepository(db)
	if eventRepo == nil {
		log.Fatal("eventRepo is nil")
	}

	fmt.Println("eventRepo created successfully")
	fmt.Printf("eventRepo type: %T\n", eventRepo)
}
