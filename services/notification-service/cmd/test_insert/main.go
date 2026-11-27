package main

import (
	"context"
	"fmt"
	"log"
	"time"

	"github.com/google/uuid"
	"github.com/jmoiron/sqlx"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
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

	// Create a test event
	userID := uuid.MustParse("11adabcd-664f-4c08-94f2-400b603d4bef")
	event := &entities.Event{
		ID:            uuid.New(),
		EventID:       uuid.New(),
		EventType:     "test.event",
		SourceService: "test-service",
		UserID:        &userID,
		UserType:      strPtr("admin"),
		Payload:       []byte(`{"test": "data"}`),
		CreatedAt:     time.Now(),
	}

	// Try to insert the event
	ctx := context.Background()
	inserted, err := eventRepo.InsertIfNotExists(ctx, event)
	if err != nil {
		log.Fatalf("Failed to insert event: %v", err)
	}

	fmt.Printf("Insert result: inserted=%v, eventID=%s\n", inserted, event.EventID)
}

func strPtr(s string) *string {
	return &s
}
