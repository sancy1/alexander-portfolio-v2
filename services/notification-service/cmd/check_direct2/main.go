package main

import (
	"fmt"
	"os"
	"strings"

	"github.com/joho/godotenv"
)

func main() {
	// Load environment variables
	_ = godotenv.Load()

	// Get database URL
	dbURL := os.Getenv("DATABASE_URL")
	if dbURL == "" {
		fmt.Println("DATABASE_URL not set")
		return
	}

	// Check if it's a pooler URL
	if strings.Contains(dbURL, "pooler") {
		fmt.Println("Current URL uses POOLER endpoint")
		fmt.Println("This can cause prepared statement issues with lib/pq")
		fmt.Println("")
		
		// Try to construct direct connection URL
		directURL := strings.Replace(dbURL, "-pooler", "", 1)
		fmt.Println("Suggested direct connection URL:")
		fmt.Println(directURL)
		fmt.Println("")
		fmt.Println("To use direct connection:")
		fmt.Println("1. Update DATABASE_URL in .env file")
		fmt.Println("2. Remove '-pooler' from the hostname")
		fmt.Println("3. Restart the service")
	} else {
		fmt.Println("Current URL does NOT use pooler endpoint")
		fmt.Println("This should work correctly with lib/pq")
	}
}
