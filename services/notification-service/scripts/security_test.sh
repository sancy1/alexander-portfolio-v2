#!/bin/bash

# Notification-Service Security Remediation Test Suite
# Tests all security fixes from the audit

BASE_URL="http://localhost:8081"
JWT_TOKEN="${JWT_TOKEN:-your-test-jwt-token}"
API_KEY="${INTER_SERVICE_API_KEY:-your-test-api-key}"

echo "=== Notification-Service Security Test Suite ==="
echo "Base URL: $BASE_URL"
echo ""

# Colors for output
GREEN='\033[0;32m'
RED='\033[0;31m'
YELLOW='\033[1;33m'
NC='\033[0m' # No Color

# Test counter
PASSED=0
FAILED=0
SKIPPED=0

# Helper function to run test
test_endpoint() {
    local test_name="$1"
    local expected_code="$2"
    local actual_code="$3"
    local description="$4"
    
    if [ "$actual_code" = "$expected_code" ]; then
        echo -e "${GREEN}✅ PASS${NC}: $test_name"
        echo "   $description"
        ((PASSED++))
    else
        echo -e "${RED}❌ FAIL${NC}: $test_name"
        echo "   Expected: $expected_code, Got: $actual_code"
        echo "   $description"
        ((FAILED++))
    fi
    echo ""
}

# Test 1: Event query without auth (should fail)
echo "Test 1: Event query without authentication"
RESPONSE=$(curl -s -o /dev/null -w "%{http_code}" "$BASE_URL/api/v1/events")
test_endpoint "Event query requires auth" "401" "$RESPONSE" "GET /api/v1/events without JWT should return 401"

# Test 2: Event query with auth (should succeed)
echo "Test 2: Event query with authentication"
RESPONSE=$(curl -s -o /dev/null -w "%{http_code}" -H "Authorization: Bearer $JWT_TOKEN" "$BASE_URL/api/v1/events")
test_endpoint "Event query with auth" "200" "$RESPONSE" "GET /api/v1/events with valid JWT should return 200"

# Test 3: Event ingest without API key (should fail)
echo "Test 3: Event ingest without API key"
RESPONSE=$(curl -s -o /dev/null -w "%{http_code}" -X POST "$BASE_URL/api/v1/events/ingest" \
  -H "Content-Type: application/json" \
  -d '{"eventId":"test","eventType":"test","sourceService":"test","timestamp":"2026-11-26T17:00:00Z","version":"1.0","userId":"550e8400-e29b-41d4-a716-446655440000","userType":"social-user","payload":{}}')
test_endpoint "Event ingest requires API key" "401" "$RESPONSE" "POST /api/v1/events/ingest without API key should return 401"

# Test 4: Event ingest with API key (should succeed)
echo "Test 4: Event ingest with API key"
RESPONSE=$(curl -s -o /dev/null -w "%{http_code}" -X POST "$BASE_URL/api/v1/events/ingest" \
  -H "Content-Type: application/json" \
  -H "X-Api-Key: $API_KEY" \
  -d '{"eventId":"test","eventType":"test","sourceService":"test","timestamp":"2026-11-26T17:00:00Z","version":"1.0","userId":"550e8400-e29b-41d4-a716-446655440000","userType":"social-user","payload":{}}')
test_endpoint "Event ingest with API key" "202" "$RESPONSE" "POST /api/v1/events/ingest with valid API key should return 202"

# Test 5: User querying another user's events (should fail)
echo "Test 5: User querying another user's events"
RESPONSE=$(curl -s -o /dev/null -w "%{http_code}" -H "Authorization: Bearer $JWT_TOKEN" \
  "$BASE_URL/api/v1/events?userId=550e8400-e29b-41d4-a716-446655440001")
test_endpoint "User cannot query other users' events" "403" "$RESPONSE" "GET /api/v1/events?userId=<other> should return 403 for non-admin"

# Test 6: WebSocket with disallowed origin (should fail)
echo "Test 6: WebSocket with disallowed origin"
RESPONSE=$(curl -s -o /dev/null -w "%{http_code}" \
  -H "Origin: http://evil.com" \
  -H "Connection: Upgrade" \
  -H "Upgrade: websocket" \
  "$BASE_URL/api/v1/notifications/ws?token=$JWT_TOKEN")
test_endpoint "WebSocket rejects disallowed origin" "403" "$RESPONSE" "WebSocket with evil origin should return 403"

# Test 7: WebSocket with allowed origin (should succeed)
echo "Test 7: WebSocket with allowed origin"
RESPONSE=$(curl -s -o /dev/null -w "%{http_code}" \
  -H "Origin: http://localhost:3000" \
  -H "Connection: Upgrade" \
  -H "Upgrade: websocket" \
  "$BASE_URL/api/v1/notifications/ws?token=$JWT_TOKEN")
# Note: WebSocket upgrade returns 101, but curl may not handle it properly
# This test may show 000 or 101 depending on curl version
echo -e "${YELLOW}⚠️  SKIP${NC}: WebSocket upgrade test requires special handling"
echo "   WebSocket connections return 101 Switching Protocols"
echo "   Manual verification required"
((SKIPPED++))
echo ""

# Test 8: API key auth fail-closed (requires manual verification)
echo "Test 8: API key auth fail-closed"
echo -e "${YELLOW}⚠️  SKIP${NC}: Requires unsetting INTER_SERVICE_API_KEY and restarting service"
echo "   Manual verification required"
((SKIPPED++))
echo ""

# Test 9: Preference validation
echo "Test 9: Preference validation"
RESPONSE=$(curl -s -o /dev/null -w "%{http_code}" -X PUT "$BASE_URL/api/v1/preferences" \
  -H "Authorization: Bearer $JWT_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"emailAddress":"not-an-email"}')
test_endpoint "Preference validation rejects invalid email" "400" "$RESPONSE" "PUT /api/v1/preferences with invalid email should return 400"

# Test 10: Device validation
echo "Test 10: Device validation"
RESPONSE=$(curl -s -o /dev/null -w "%{http_code}" -X POST "$BASE_URL/api/v1/devices/register" \
  -H "Authorization: Bearer $JWT_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"deviceId":"device-123"}')
test_endpoint "Device validation requires pushToken" "400" "$RESPONSE" "POST /api/v1/devices/register without pushToken should return 400"

# Summary
echo "=== Test Suite Complete ==="
echo ""
echo "Results:"
echo -e "  ${GREEN}Passed: $PASSED${NC}"
echo -e "  ${RED}Failed: $FAILED${NC}"
echo -e "  ${YELLOW}Skipped: $SKIPPED${NC}"
echo ""

if [ $FAILED -eq 0 ]; then
    echo -e "${GREEN}🎉 All tests passed!${NC}"
    exit 0
else
    echo -e "${RED}❌ Some tests failed. Please review the output above.${NC}"
    exit 1
fi
