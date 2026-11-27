# Auth Service API Documentation

## Base URL
- **Development**: `http://localhost:5000`
- **Production**: `https://auth-service.yourdomain.com`

## Authentication

### JWT Authentication (Admin endpoints)
Admin endpoints require JWT authentication:
```
Authorization: Bearer <JWT_TOKEN>
```

### API Key Authentication (Inter-service endpoints)
Outbox endpoints require API key authentication:
```
X-Api-Key: <INTER_SERVICE_API_KEY>
```

---

## Table of Contents
1. [Health & Status](#health--status)
2. [Admin Authentication](#admin-authentication)
3. [User Authentication](#user-authentication)
4. [Outbox (Inter-service)](#outbox-inter-service)
5. [Account Management](#account-management)

---

## Health & Status

### GET /api/v1/health
Health check endpoint.

**Request:**
```http
GET /api/v1/health HTTP/1.1
Host: localhost:5000
```

**Response:**
```json
{
  "status": "healthy",
  "timestamp": "2026-11-24T11:45:00Z"
}
```

**Postman:** No authentication required

---

### GET /ping
Simple ping endpoint.

**Request:**
```http
GET /ping HTTP/1.1
Host: localhost:5000
```

**Response:**
```json
{
  "status": "ok"
}
```

**Postman:** No authentication required

---

### GET /db
Database connectivity check.

**Request:**
```http
GET /db HTTP/1.1
Host: localhost:5000
```

**Response:**
```json
{
  "status": "connected",
  "database": "neondb"
}
```

**Postman:** No authentication required

---

## Admin Authentication

### POST /api/v1/admin/register
Register a new admin user.

**Request Body:**
```json
{
  "email": "admin@example.com",
  "password": "SecurePassword123!",
  "displayName": "Admin User"
}
```

**Request:**
```http
POST /api/v1/admin/register HTTP/1.1
Host: localhost:5000
Content-Type: application/json

{
  "email": "admin@example.com",
  "password": "SecurePassword123!",
  "displayName": "Admin User"
}
```

**Response:**
```json
{
  "id": "admin-uuid",
  "email": "admin@example.com",
  "displayName": "Admin User",
  "role": "admin",
  "createdAt": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/admin/register`
- Headers: `Content-Type: application/json`
- Body: raw JSON with registration details

---

### POST /api/v1/admin/login
Admin login endpoint.

**Request Body:**
```json
{
  "email": "admin@example.com",
  "password": "SecurePassword123!"
}
```

**Request:**
```http
POST /api/v1/admin/login HTTP/1.1
Host: localhost:5000
Content-Type: application/json

{
  "email": "admin@example.com",
  "password": "SecurePassword123!"
}
```

**Response:**
```json
{
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "expiresAt": "2026-11-24T12:45:00Z",
  "user": {
    "id": "admin-uuid",
    "email": "admin@example.com",
    "displayName": "Admin User",
    "role": "admin"
  }
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/admin/login`
- Headers: `Content-Type: application/json`
- Body: raw JSON with login credentials

---

### POST /api/v1/admin/logout
Admin logout endpoint.

**Authentication:** JWT Required

**Request:**
```http
POST /api/v1/admin/logout HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Logged out successfully"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/admin/logout`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### GET /api/v1/admin/profile
Get admin profile.

**Authentication:** JWT Required

**Request:**
```http
GET /api/v1/admin/profile HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "id": "admin-uuid",
  "email": "admin@example.com",
  "displayName": "Admin User",
  "role": "admin",
  "avatarUrl": "https://example.com/avatar.jpg",
  "createdAt": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/admin/profile`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### PUT /api/v1/admin/profile
Update admin profile.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "displayName": "Updated Admin Name",
  "avatarUrl": "https://example.com/new-avatar.jpg"
}
```

**Request:**
```http
PUT /api/v1/admin/profile HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "displayName": "Updated Admin Name",
  "avatarUrl": "https://example.com/new-avatar.jpg"
}
```

**Response:**
```json
{
  "id": "admin-uuid",
  "email": "admin@example.com",
  "displayName": "Updated Admin Name",
  "role": "admin",
  "avatarUrl": "https://example.com/new-avatar.jpg"
}
```

**Postman:**
- Method: PUT
- URL: `{{base_url}}/api/v1/admin/profile`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with profile updates

---

### POST /api/v1/admin/avatar
Upload admin avatar.

**Authentication:** JWT Required

**Request:**
```http
POST /api/v1/admin/avatar HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
Content-Type: multipart/form-data

--boundary
Content-Disposition: form-data; name="avatar"; filename="avatar.jpg"
Content-Type: image/jpeg

<binary image data>
--boundary--
```

**Response:**
```json
{
  "avatarUrl": "https://example.com/avatars/admin-uuid.jpg",
  "message": "Avatar uploaded successfully"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/admin/avatar`
- Headers: `Authorization: Bearer {{jwt_token}}`
- Body: form-data with `avatar` file field

---

### POST /api/v1/admin/change-password
Change admin password.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "currentPassword": "OldPassword123!",
  "newPassword": "NewPassword123!"
}
```

**Request:**
```http
POST /api/v1/admin/change-password HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "currentPassword": "OldPassword123!",
  "newPassword": "NewPassword123!"
}
```

**Response:**
```json
{
  "message": "Password changed successfully"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/admin/change-password`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with password fields

---

## User Authentication

### POST /api/v1/auth/register
Register a new user.

**Request Body:**
```json
{
  "email": "user@example.com",
  "password": "UserPassword123!",
  "displayName": "User Name"
}
```

**Request:**
```http
POST /api/v1/auth/register HTTP/1.1
Host: localhost:5000
Content-Type: application/json

{
  "email": "user@example.com",
  "password": "UserPassword123!",
  "displayName": "User Name"
}
```

**Response:**
```json
{
  "id": "user-uuid",
  "email": "user@example.com",
  "displayName": "User Name",
  "role": "user",
  "createdAt": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/auth/register`
- Headers: `Content-Type: application/json`
- Body: raw JSON with registration details

---

### POST /api/v1/auth/login
User login endpoint.

**Request Body:**
```json
{
  "email": "user@example.com",
  "password": "UserPassword123!"
}
```

**Request:**
```http
POST /api/v1/auth/login HTTP/1.1
Host: localhost:5000
Content-Type: application/json

{
  "email": "user@example.com",
  "password": "UserPassword123!"
}
```

**Response:**
```json
{
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "expiresAt": "2026-11-24T12:45:00Z",
  "user": {
    "id": "user-uuid",
    "email": "user@example.com",
    "displayName": "User Name",
    "role": "user"
  }
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/auth/login`
- Headers: `Content-Type: application/json`
- Body: raw JSON with login credentials

---

### POST /api/v1/auth/logout
User logout endpoint.

**Authentication:** JWT Required

**Request:**
```http
POST /api/v1/auth/logout HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Logged out successfully"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/auth/logout`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### GET /api/v1/auth/profile
Get user profile.

**Authentication:** JWT Required

**Request:**
```http
GET /api/v1/auth/profile HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "id": "user-uuid",
  "email": "user@example.com",
  "displayName": "User Name",
  "role": "user",
  "avatarUrl": "https://example.com/avatar.jpg",
  "createdAt": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/auth/profile`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### PUT /api/v1/auth/profile
Update user profile.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "displayName": "Updated User Name",
  "avatarUrl": "https://example.com/new-avatar.jpg"
}
```

**Request:**
```http
PUT /api/v1/auth/profile HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "displayName": "Updated User Name",
  "avatarUrl": "https://example.com/new-avatar.jpg"
}
```

**Response:**
```json
{
  "id": "user-uuid",
  "email": "user@example.com",
  "displayName": "Updated User Name",
  "role": "user",
  "avatarUrl": "https://example.com/new-avatar.jpg"
}
```

**Postman:**
- Method: PUT
- URL: `{{base_url}}/api/v1/auth/profile`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with profile updates

---

### POST /api/v1/auth/change-password
Change user password.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "currentPassword": "OldPassword123!",
  "newPassword": "NewPassword123!"
}
```

**Request:**
```http
POST /api/v1/auth/change-password HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "currentPassword": "OldPassword123!",
  "newPassword": "NewPassword123!"
}
```

**Response:**
```json
{
  "message": "Password changed successfully"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/auth/change-password`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with password fields

---

## Outbox (Inter-service)

### GET /api/outbox/pending
Get pending outbox messages.

**Authentication:** API Key Required

**Query Parameters:**
- `limit` (int, optional, default: 20) - Maximum messages to return

**Request:**
```http
GET /api/outbox/pending?limit=20 HTTP/1.1
Host: localhost:5000
X-Api-Key: <INTER_SERVICE_API_KEY>
```

**Response:**
```json
{
  "messages": [
    {
      "id": "outbox-uuid",
      "eventType": "admin.loggedin",
      "routingKey": "admin.loggedin",
      "payload": "{\"email\": \"admin@example.com\", ...}",
      "createdAt": "2026-11-24T11:45:00Z"
    }
  ],
  "count": 1
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/outbox/pending?limit=20`
- Headers: `X-Api-Key: {{inter_service_api_key}}`

---

### POST /api/outbox/ack
Acknowledge processed outbox messages.

**Authentication:** API Key Required

**Request Body:**
```json
{
  "messageIds": [
    "outbox-uuid-1",
    "outbox-uuid-2"
  ]
}
```

**Request:**
```http
POST /api/outbox/ack HTTP/1.1
Host: localhost:5000
X-Api-Key: <INTER_SERVICE_API_KEY>
Content-Type: application/json

{
  "messageIds": [
    "outbox-uuid-1",
    "outbox-uuid-2"
  ]
}
```

**Response:**
```json
{
  "acknowledged": 2
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/outbox/ack`
- Headers: `X-Api-Key: {{inter_service_api_key}}`, `Content-Type: application/json`
- Body: raw JSON with `messageIds` array

---

### GET /api/outbox/health
Outbox health check.

**Authentication:** API Key Required

**Request:**
```http
GET /api/outbox/health HTTP/1.1
Host: localhost:5000
X-Api-Key: <INTER_SERVICE_API_KEY>
```

**Response:**
```json
{
  "status": "healthy",
  "pending_count": 5,
  "last_processed_at": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/outbox/health`
- Headers: `X-Api-Key: {{inter_service_api_key}}`

---

### GET /api/outbox/status
Outbox status information.

**Authentication:** API Key Required

**Request:**
```http
GET /api/outbox/status HTTP/1.1
Host: localhost:5000
X-Api-Key: <INTER_SERVICE_API_KEY>
```

**Response:**
```json
{
  "total_messages": 100,
  "pending_count": 5,
  "processed_count": 95,
  "failed_count": 0,
  "last_processed_at": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/outbox/status`
- Headers: `X-Api-Key: {{inter_service_api_key}}`

---

## Account Management

### DELETE /api/v1/auth/account
Delete user account (soft delete).

**Authentication:** JWT Required

**Request:**
```http
DELETE /api/v1/auth/account HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Account deleted successfully",
  "deletedAt": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: DELETE
- URL: `{{base_url}}/api/v1/auth/account`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### POST /api/v1/auth/account/restore
Restore deleted account.

**Authentication:** JWT Required

**Request:**
```http
POST /api/v1/auth/account/restore HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Account restored successfully"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/auth/account/restore`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### DELETE /api/v1/auth/account/hard
Permanently delete account (hard delete).

**Authentication:** JWT Required

**Request:**
```http
DELETE /api/v1/auth/account/hard HTTP/1.1
Host: localhost:5000
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Account permanently deleted"
}
```

**Postman:**
- Method: DELETE
- URL: `{{base_url}}/api/v1/auth/account/hard`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

## Environment Variables for Postman

Create these variables in Postman:

```
base_url = http://localhost:5000
jwt_token = <your_jwt_token>
inter_service_api_key = <your_api_key>
admin_id = admin-uuid
user_id = user-uuid
```

---

## Error Responses

All endpoints return consistent error format:

```json
{
  "error": "error_code",
  "message": "Human-readable error message"
}
```

**Common Error Codes:**
- `unauthorized` - Missing or invalid authentication
- `forbidden` - Insufficient permissions
- `not_found` - Resource not found
- `bad_request` - Invalid request parameters
- `internal_error` - Server error
- `missing_api_key` - API key required
- `invalid_api_key` - Invalid API key
- `email_already_exists` - Email already registered
- `invalid_credentials` - Invalid login credentials

---

## Rate Limiting

- **Auth endpoints**: 10 requests per minute per IP
- **Profile endpoints**: 100 requests per minute per user
- **Outbox endpoints**: 1000 requests per minute per consumer
- **Health endpoints**: No rate limiting

---

## Versioning

Current API version: `v1`

Most endpoints are prefixed with `/api/v1/`
Outbox endpoints are prefixed with `/api/outbox/`

---

## Support

For issues or questions, contact the development team.
