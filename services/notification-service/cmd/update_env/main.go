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
		
		// Create a new .env file with the direct URL
		newEnvContent := fmt.Sprintf("DATABASE_URL=%s\n", directURL)
		
		// Read existing .env file
		existingEnv, err := os.ReadFile(".env")
		if err != nil {
			fmt.Printf("Error reading .env file: %v\n", err)
			return
		}
		
		// Replace the DATABASE_URL line
		lines := strings.Split(string(existingEnv), "\n")
		var newLines []string
		for _, line := range lines {
			if strings.HasPrefix(line, "DATABASE_URL=") {
				newLines = append(newLines, newEnvContent)
			} else {
				newLines = append(newLines, line)
			}
		}
		
		// Write back to .env file
		newEnvContent = strings.Join(newLines, "\n")
		err = os.WriteFile(".env", []byte(newEnvContent), 0644)
		if err != nil {
			fmt.Printf("Error writing .env file: %v\n", err)
			return
		}
		
		fmt.Println("✓ Updated .env file with direct connection URL")
		fmt.Println("Please restart the notification-service")
	} else {
		fmt.Println("Current URL does NOT use pooler endpoint")
		fmt.Println("This should work correctly with lib/pq")
	}
}
