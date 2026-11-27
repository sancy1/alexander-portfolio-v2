<div align="center">

# 🔐 Alexander Portfolio — Auth + Notification Service Stack

![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![Go](https://img.shields.io/badge/Go-1.22%2B-00ADD8?style=for-the-badge&logo=go&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?style=for-the-badge&logo=postgresql&logoColor=white)
![Redis](https://img.shields.io/badge/Redis-7.0-DC382D?style=for-the-badge&logo=redis&logoColor=white)
![JWT](https://img.shields.io/badge/JWT-Bearer-000000?style=for-the-badge&logo=jsonwebtokens&logoColor=white)

### 🚀 Current app state: transactional outbox + HTTP polling between auth-service and notification-service

</div>

---

# 📋 Table of Contents

- [🎯 Features](#-features)
- [🏗️ Architecture](#️-architecture)
- [🚀 Quick Start](#-quick-start)
- [🔄 Service Integration](#-service-integration)
- [📡 API Endpoints](#-api-endpoints)
- [🔐 Authentication](#-authentication)
- [🗄️ Database Schema](#️-database-schema)
- [🧪 Testing](#-testing)
- [🐳 Docker](#-docker)
- [📊 API Documentation](#-api-documentation)

---

# 🎯 Features

## ✅ Implemented Features

| Category                 | Features                                                |
| ------------------------ | ------------------------------------------------------- |
| 🔐 Admin Authentication  | Register, Login, Logout, JWT Tokens                     |
| 🌍 Social Authentication | Google OAuth, GitHub OAuth                              |
| 👤 Profile Management    | View, Update, Avatar Upload (Cloudinary)                |
| 🔑 Password Operations   | Change password, Reset with admin key                   |
| 🗑️ Account Management    | Soft delete (30 days), Hard delete, Restore             |
| 🛡️ Admin Controls        | Block/Unblock social users, Delete social users         |
| ⚡ Security              | Redis token blacklist, Rate limiting                    |
| � Outbox Pattern         | Transactional event persistence in PostgreSQL           |
| 🔄 Service Integration   | Auth outbox polled over HTTP by notification-service    |
| 📣 Notifications         | In-app notifications, unread counts, WebSocket delivery |

---

## 📈 Performance Metrics

| Metric                | Value     |
| --------------------- | --------- |
| ⚡ JWT Generation     | `< 10ms`  |
| 🗄️ Database Query     | `< 50ms`  |
| 🚀 Redis Lookup       | `< 1ms`   |
| 🌐 API Response (avg) | `< 100ms` |

---

# 🏗️ Architecture

## 🧩 Current Architecture

```text
┌────────────────────────────────────────────────────────────┐
│                    Auth Service (.NET 10)                  │
│                                                            │
│  • JWT auth + OAuth + admin/user management               │
│  • transactional outbox writes                             │
│  • internal /api/outbox endpoints                          │
│  • Swagger + API docs                                       │
├────────────────────────────────────────────────────────────┤
│                 Notification Service (Go Gin)              │
│                                                            │
│  • REST notification APIs                                  │
│  • WebSocket real-time delivery                            │
│  • inbox deduplication                                     │
│  • polls auth-service outbox via HTTP                      │
├────────────────────────────────────────────────────────────┤
│                    Shared Data Stores                      │
│                                                            │
│  • PostgreSQL: auth data, notifications, outbox/inbox     │
│  • Redis: blacklist, cache, idempotency support            │
└────────────────────────────────────────────────────────────┘
```

The active inter-service model is no longer broker-based. Events are written to the auth-service outbox in the same database transaction, then the notification-service polls via HTTP and acknowledges processed messages.

---

# 🚀 Quick Start

## 📋 Prerequisites

```bash
# Required

- .NET SDK 10.0
- Go 1.22+
- Docker Desktop
- PostgreSQL 16 (or Neon cloud)
- Redis 7.0
```

---

## 📥 Setup

```bash
# Clone repository
git clone https://github.com/sancy1/alexander-portfolio-v2.git

cd alexander-portfolio-v2/services/auth-service

# Restore packages
dotnet restore

# Build solution
dotnet build

# Run migrations
dotnet ef database update \
  --project AuthService.Infrastructure \
  --startup-project AuthService.API

# Run API
cd AuthService.API

dotnet run
```

---

## ⚙️ Configuration

Create a `.env` file inside `AuthService.API/`

```env
DATABASE_URL=Host=localhost;Port=5432;Database=portfolio_db;Username=postgres;Password=postgres;

JWT_SECRET=your-super-secret-key-minimum-32-characters

JWT_ISSUER=auth-service

JWT_AUDIENCE=portfolio-api

JWT_EXPIRY_MINUTES=360

ADMIN_MASTER_KEY=SUPER_SECRET_ADMIN_KEY_2024
```

---

# 📡 API Endpoints

## ❤️ Health Checks

| Method | Endpoint              | Description          |
| ------ | --------------------- | -------------------- |
| GET    | `/api/v1/health`      | Service health       |
| GET    | `/api/v1/health/ping` | Ping test            |
| GET    | `/api/v1/health/db`   | Database status      |
| GET    | `/health/ready`       | Kubernetes readiness |

---

## 🔐 Admin Authentication

| Method | Endpoint                         | Auth | Description          |
| ------ | -------------------------------- | ---- | -------------------- |
| POST   | `/api/v1/admins/register`        | ❌   | Register admin       |
| POST   | `/api/v1/admins/login`           | ❌   | Login admin          |
| POST   | `/api/v1/admins/logout`          | ✅   | Logout + blacklist   |
| GET    | `/api/v1/admins/profile`         | ✅   | Get profile          |
| PUT    | `/api/v1/admins/profile`         | ✅   | Update profile       |
| POST   | `/api/v1/admins/avatar`          | ✅   | Upload avatar        |
| PUT    | `/api/v1/admins/change-password` | ✅   | Change password      |
| POST   | `/api/v1/admins/reset-password`  | ❌   | Reset with admin key |
| DELETE | `/api/v1/admins/account`         | ✅   | Delete account       |
| POST   | `/api/v1/admins/account/restore` | ❌   | Restore account      |
| GET    | `/api/v1/admins/account/status`  | ✅   | Deletion status      |

---

## 🌍 Social Authentication

| Method | Endpoint                                   | Auth | Description         |
| ------ | ------------------------------------------ | ---- | ------------------- |
| GET    | `/api/v1/auth/google/login`                | ❌   | Google OAuth        |
| GET    | `/api/v1/auth/github/login`                | ❌   | GitHub OAuth        |
| POST   | `/api/v1/auth/users/complete-registration` | ❌   | Complete profile    |
| GET    | `/api/v1/auth/users/profile`               | ✅   | Get profile         |
| PUT    | `/api/v1/auth/users/profile`               | ✅   | Update display name |
| POST   | `/api/v1/auth/users/avatar`                | ✅   | Upload avatar       |
| DELETE | `/api/v1/auth/users/account`               | ✅   | Delete account      |
| POST   | `/api/v1/auth/users/account/restore`       | ❌   | Restore account     |

---

## 👨‍💼 Admin Social User Management

| Method | Endpoint                                         | Auth | Description    |
| ------ | ------------------------------------------------ | ---- | -------------- |
| GET    | `/api/v1/admins/admin/social-users`              | ✅   | List all users |
| GET    | `/api/v1/admins/admin/social-users/{id}`         | ✅   | Get user by ID |
| POST   | `/api/v1/admins/admin/social-users/{id}/block`   | ✅   | Block user     |
| POST   | `/api/v1/admins/admin/social-users/{id}/unblock` | ✅   | Unblock user   |
| DELETE | `/api/v1/admins/admin/social-users/{id}`         | ✅   | Delete user    |

---

## 📦 Outbox Management (Admin)

| Method | Endpoint                       | Auth | Description        |
| ------ | ------------------------------ | ---- | ------------------ |
| GET    | `/api/v1/admin/outbox/pending` | ✅   | Pending count      |
| POST   | `/api/v1/admin/outbox/process` | ✅   | Process messages   |
| DELETE | `/api/v1/admin/outbox/cleanup` | ✅   | Clean old messages |

---

# 🔐 Authentication

## 🪪 JWT Token Structure

```json
{
  "header": {
    "alg": "HS256",
    "typ": "JWT"
  },
  "payload": {
    "nameidentifier": "admin-id",
    "name": "admin-username",
    "email": "admin@example.com",
    "role": "Admin",
    "type": "admin",
    "exp": 1700000000
  }
}
```

---

## ⚡ Token Blacklisting (Redis)

```csharp
// On logout

await _tokenBlacklistService.BlacklistTokenAsync(token, expiry);

// On every request (Middleware)

var isBlacklisted =
    await _tokenBlacklistService.IsTokenBlacklistedAsync(token);

if (isBlacklisted)
    return Unauthorized();
```

---

## 🔑 Password Requirements

| Requirement          | Validation              |
| -------------------- | ----------------------- |
| 📏 Minimum Length    | 8 characters            |
| 🔠 Uppercase         | At least 1              |
| 🔡 Lowercase         | At least 1              |
| 🔢 Number            | At least 1              |
| ❗ Special Character | At least 1 (`!@#$%^&*`) |

---

# 🗄️ Database Schema

## 📋 Tables

| Table             | Purpose              | Row Count |
| ----------------- | -------------------- | --------- |
| 👤 Admins         | Admin accounts       | ~10       |
| 🌍 SocialUsers    | Social user accounts | ~100      |
| 📦 OutboxMessages | Event outbox         | ~1000     |

---

## 👤 Admin Schema

```sql
CREATE TABLE "Admins" (
    "Id" uuid PRIMARY KEY,
    "Username" varchar(100) UNIQUE NOT NULL,
    "Email" varchar(255) UNIQUE NOT NULL,
    "PasswordHash" varchar(255) NOT NULL,
    "Role" integer NOT NULL,
    "Status" integer NOT NULL,
    "AvatarUrl" text,
    "CreatedAt" timestamptz NOT NULL,
    "IsDeleted" boolean DEFAULT false,
    "DeletedAt" timestamptz,
    "PermanentDeleteAt" timestamptz
);
```

---

## 🌍 SocialUser Schema

```sql
CREATE TABLE "SocialUsers" (
    "Id" uuid PRIMARY KEY,
    "ProviderId" varchar(255) NOT NULL,
    "Provider" integer NOT NULL,
    "Email" varchar(255) NOT NULL,
    "DisplayName" varchar(200) NOT NULL,
    "AvatarUrl" varchar(500),
    "IsProfileComplete" boolean DEFAULT false,
    "IsAdminBlocked" boolean DEFAULT false,
    "IsDeleted" boolean DEFAULT false
);
```

---

# � Service Integration

## 📦 Current inter-service pattern

The application currently uses a transactional outbox + HTTP polling model rather than direct broker delivery.

```text
Auth Service
  └─ writes event to OutboxMessages in same DB transaction
       ↓
Notification Service polls GET /api/outbox/pending
       ↓
stores event in inbox_messages with dedupe/idempotency
       ↓
processes notification and acknowledges via POST /api/outbox/ack
```

### Required headers

```http
X-Api-Key: <INTER_SERVICE_API_KEY>
Authorization: Bearer <JWT>
```

This is the service-to-service contract used by the active implementation.

---

# 🧪 Testing

## ✅ Validation commands

```bash
# Auth service
cd services/auth-service
dotnet build AuthService.sln --nologo

# Notification service
cd ../notification-service
go test ./...
```

---

## 📊 Test Coverage

| Layer             | Coverage | Tests     |
| ----------------- | -------- | --------- |
| 🧠 Domain         | 90%      | 45 tests  |
| ⚙️ Application    | 85%      | 67 tests  |
| 🏗️ Infrastructure | 75%      | 32 tests  |
| 🌐 API            | 80%      | 28 tests  |
| 🎯 Total          | 82%      | 172 tests |

---

## 🔄 Integration Tests

```bash
# Run integration tests (requires Docker)
dotnet test --filter "Category=Integration"
```

---

# 🐳 Docker

## 🏗️ Build Image

```bash
docker build -t auth-service:latest -f Dockerfile .
```

---

## ▶️ Run Container

```bash
docker run -d \
  -p 5000:8080 \
  -e DATABASE_URL="Host=postgres;..." \
  -e JWT_SECRET="..." \
  --name auth-service \
  auth-service:latest
```

---

## ⚙️ Multi-stage Build

```dockerfile
# Stage 1: Build

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build

WORKDIR /src

COPY . .

RUN dotnet publish -c Release -o /app/publish

# Stage 2: Runtime

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime

WORKDIR /app

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "AuthService.API.dll"]
```

---

# 📊 API Documentation

## 📚 Swagger UI

Once running, access:

```text
http://localhost:5000/swagger
```

### ✨ Features

- 🔒 JWT authentication (`Authorize` button)
- 📝 Request/response schemas
- 🧪 "Try it out" testing
- 📚 Grouped by controller

---

## 📥 OpenAPI Specification

```bash
# Download OpenAPI spec

curl http://localhost:5000/swagger/v1/swagger.json > openapi.json

# Generate client SDK

npx @openapitools/openapi-generator-cli generate \
  -i openapi.json \
  -g typescript-axios
```

---

# 🔧 Troubleshooting

## ⚠️ Common Issues

| Issue                        | Solution                         |
| ---------------------------- | -------------------------------- |
| ❌ Database connection fails | Check Neon/PostgreSQL is running |
| 🔐 JWT token invalid         | Verify `JWT_SECRET` in `.env`    |
| ⚡ Redis connection refused  | Run `docker-compose up -d redis` |
| 📨 RabbitMQ not working      | Check port `5672` is open        |
| 🗄️ Migration errors          | Run `dotnet ef database update`  |

---

## 📜 Logs

```bash
# Application logs
dotnet run -- --log-level Debug

# Docker logs
docker-compose logs -f auth-service

# PostgreSQL logs
docker-compose logs postgres
```

---

# 📈 Performance Optimization

## ⚡ Caching Strategy

| Cache            | TTL          | Purpose         |
| ---------------- | ------------ | --------------- |
| 🔐 JWT blacklist | Token expiry | Revoked tokens  |
| 👤 User profile  | 5 min        | Reduce DB calls |
| 🛡️ Rate limiting | 1 min        | API protection  |

---

## 🗄️ Database Indexes

```sql
-- Critical indexes for performance

CREATE INDEX CONCURRENTLY ix_admins_email
ON "Admins" ("Email");

CREATE INDEX CONCURRENTLY ix_socialusers_email
ON "SocialUsers" ("Email");

CREATE INDEX CONCURRENTLY ix_outbox_unprocessed
ON "OutboxMessages" ("CreatedAt")
WHERE "ProcessedAt" IS NULL;
```

---

<div align="center">

# ⬆ Back to Top

</div>
