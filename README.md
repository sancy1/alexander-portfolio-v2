<div align="center">

# 🔐 Alexander Portfolio — Full Microservices Stack

![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![Go](https://img.shields.io/badge/Go-1.22%2B-00ADD8?style=for-the-badge&logo=go&logoColor=white)
![Python](https://img.shields.io/badge/Python-3.11-3776AB?style=for-the-badge&logo=python&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?style=for-the-badge&logo=postgresql&logoColor=white)
![Redis](https://img.shields.io/badge/Redis-7.0-DC382D?style=for-the-badge&logo=redis&logoColor=white)
![JWT](https://img.shields.io/badge/JWT-RS256%2FHS256-000000?style=for-the-badge&logo=jsonwebtokens&logoColor=white)

### 🚀 Services: auth-service · landing-page-service · blog-service · project-service · record-service · activity-service · ai-studio (+workers) · ai-search-service (+workers) · risk-service · notification-service · search-service · professional-network-service · api-gateway

</div>

---

# 📋 Table of Contents

- [🎯 Features](#-features)
- [🏗️ Architecture](#️-architecture)
- [🚀 Quick Start](#-quick-start)
- [🔄 Service Integration](#-service-integration)
- [🧰 Shared .NET Libraries](#️-shared-net-libraries)
- [📡 API Endpoints](#-api-endpoints)
- [🔐 Authentication](#-authentication)
- [🗄️ Database Schema](#️-database-schema)
- [🧪 Testing](#-testing)
- [🐳 Docker](#-docker)
- [📊 API Documentation](#-api-documentation)
- [🔒 Security Hardening](#-security-hardening)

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
│              Landing Page Service (.NET 10)                │
│                                                            │
│  • Public portfolio content (intro, projects, blog, etc.)  │
│  • Admin-gated content management                          │
│  • ImageKit media uploads + validation                     │
│  • ApiPilot OpenAPI + gated Swagger UI                     │
│  • transactional outbox writes                             │
│  • internal /api/v1/outbox endpoints (X-Api-Key)           │
├────────────────────────────────────────────────────────────┤
│              Blog Service (.NET 10)                        │
│                                                            │
│  • Blog posts, scheduling, drafts, SEO                      │
│  • JWT + role policies (Admin/Author/OwnerOnly)            │
│  • Security headers middleware, per-IP+path rate limits    │
│  • transactional outbox writes                             │
├────────────────────────────────────────────────────────────┤
│            Project Service (.NET 10)                       │
│                                                            │
│  • Admin-curated projects showcase + demo pages            │
│  • Filterable/paginated public grid, JWT admin writes      │
│  • Publishes index events to search-service                │
├────────────────────────────────────────────────────────────┤
│             Record Service (.NET 10)                       │
│                                                            │
│  • User-owned portfolio record sections                    │
│  • Projects/experience/education/skills per user           │
│  • Publishes record.* events to activity feed              │
├────────────────────────────────────────────────────────────┤
│            Activity Service (.NET 10)                      │
│                                                            │
│  • Aggregates outbox events from every service             │
│  • Per-user activity feed, stats, trends, breakdowns       │
├────────────────────────────────────────────────────────────┤
│              AI Studio (Python/FastAPI) + Workers          │
│                                                            │
│  • LLM generation jobs, BYOK (AES-256-GCM envelope)        │
│  • Model router w/ circuit breakers + cooldowns            │
│  • SSRF-guarded custom providers, per-user rate limits     │
│  • background workers run as a separate service            │
├────────────────────────────────────────────────────────────┤
│           AI Search Service (Python/FastAPI)               │
│                                                            │
│  • Hybrid keyword + vector (pgvector) search               │
│  • Grounded chat with citations, SSE widget                │
│  • Capability registry, execution gateway, analytics       │
├────────────────────────────────────────────────────────────┤
│              Risk Service (.NET 10)                        │
│                                                            │
│  • Internal abuse/risk decisions, review cases, incidents  │
│  • X-Api-Key only (per-consumer keys, fail-closed)         │
├────────────────────────────────────────────────────────────┤
│           Professional Network Service (.NET 10)           │
│                                                            │
│  • Career matrix: skills, experience, certifications       │
│  • Recommendations/testimonials                            │
│  • Publishes index events to search-service outbox         │
├────────────────────────────────────────────────────────────┤
│                Search Service (.NET 10)                    │
│                                                            │
│  • PostgreSQL FTS (tsvector) + pg_trgm fuzzy matching      │
│  • Transactional outbox indexing pipeline + workers        │
│  • Dynamic content-type registration, facets, analytics    │
│  • JWT auth + Admin/Service roles + X-Api-Key ingestion    │
├────────────────────────────────────────────────────────────┤
│                 Notification Service (Go Gin)              │
│                                                            │
│  • REST notification APIs                                  │
│  • WebSocket real-time delivery                            │
│  • inbox deduplication                                     │
│  • polls auth + landing-page outboxes via HTTP             │
├────────────────────────────────────────────────────────────┤
│                 API Gateway (nginx)                        │
│                                                            │
│  • Reverse proxy, X-Gateway-Secret injection, XFF passthrough│
├────────────────────────────────────────────────────────────┤
│                    Shared Data Stores                      │
│                                                            │
│  • PostgreSQL: ONE shared Neon `neondb` database — every   │
│    service owns an isolated schema (public/auth,           │
│    landing_page, blog, project, record, activity, risk,    │
│    notification, ai_studio, ai_search)                     │
│  • NO cross-service foreign keys — inter-service refs are  │
│    logical UUIDs resolved via HTTP APIs                    │
│  • Events flow via transactional outbox + HTTP polling     │
│  • Redis: blacklist, cache, rate limiting, idempotency     │
└────────────────────────────────────────────────────────────┘
```

The active inter-service model is no longer broker-based. Events are written to each producer's outbox in the same database transaction, then consumers (notification-service, activity-service, search-service workers) poll via HTTP (authenticated with `X-Api-Key`) and acknowledge processed messages. All services share one PostgreSQL database (`neondb` on Neon) with per-service schema isolation — there are no cross-service foreign keys; references between services are logical UUIDs resolved through APIs.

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

Each service has its own `.env` file (gitignored). Copy the template values from the table below into the service's `.env`.

```bash
# Clone repository
git clone https://github.com/sancy1/alexander-portfolio-v2.git
cd alexander-portfolio-v2

# --- Auth Service (.NET 10) ---
cd services/auth-service
dotnet restore
dotnet build
dotnet ef database update \
  --project AuthService.Infrastructure \
  --startup-project AuthService.API
cd AuthService.API && dotnet run   # http://localhost:5000

# --- Landing Page Service (.NET 10) ---
cd ../../landing-page-service
dotnet restore
dotnet build
dotnet run --project LandingPageService.API   # http://localhost:5287

# --- Notification Service (Go) ---
cd ../notification-service
go mod download
go run ./cmd/api                              # http://localhost:8081

# --- Blog Service (.NET 10) ---
cd ../blog-service
dotnet restore
cd BlogService.API && dotnet run               # http://localhost:5293

# --- Project Service (.NET 10) ---
cd ../../project-service
dotnet restore
cd ProjectService.API && dotnet run            # http://localhost:5296

# --- Record Service (.NET 10) ---
cd ../../record-service
dotnet restore
cd RecordService.API && dotnet run             # http://localhost:5295

# --- Activity Service (.NET 10) ---
cd ../../activity-service
dotnet restore
cd ActivityService.API && dotnet run           # http://localhost:5293

# --- Risk Service (.NET 10) ---
cd ../../risk-service
dotnet restore
cd RiskService.API && dotnet run               # http://localhost:5292

# --- AI Studio (Python) ---
cd ../../ai-studio
python -m venv .venv && .venv\Scripts\activate   # or: source .venv/bin/activate
pip install -r requirements.txt
alembic upgrade head
uvicorn app.main:app --port 5291               # http://localhost:5291
# Workers (separate process/service):
python -m workers.run_all

# --- AI Search Service (Python) ---
cd ../ai-search-service
python -m venv .venv && .venv\Scripts\activate   # or: source .venv/bin/activate
pip install -r requirements.txt
alembic upgrade head                             # requires pgvector on Postgres
uvicorn app.main:app --port 5293                 # http://localhost:5293
# Indexer worker (separate process/service):
python -m workers.indexer
# Smoke check:
python scripts/smoke.py --base http://localhost:5293

# --- Search Service (.NET 10) ---
cd ../search-service
dotnet restore
dotnet ef database update \
  --project SearchService.Infrastructure \
  --startup-project SearchService.API
cd SearchService.API && dotnet run               # http://localhost:5298

# --- Professional Network Service (.NET 10) ---
cd ../../professional-network-service
dotnet restore
dotnet ef database update \
  --project ProfessionalNetworkService.Infrastructure \
  --startup-project ProfessionalNetworkService.API
cd ProfessionalNetworkService.API && dotnet run   # http://localhost:5297
```

---

## ⚙️ Configuration

Each service reads its own `.env` (loaded at startup). The `.env` files share `JWT_SECRET`, `JWT_ISSUER`, `JWT_AUDIENCE`, `DATABASE_URL`, `REDIS_*`, `INTER_SERVICE_API_KEY` and `JWKS_URL` — keep them in sync.

> 📋 **Full per-service env checklist:** see [`docs/REQUIRED_ENV.md`](docs/REQUIRED_ENV.md) — every required/optional variable, including the new `JWKS_URL`, `JWT_ALLOW_HS256`, `JWT_RSA_PRIVATE_KEY`, `AI_RUN_WORKERS`, `GOOGLE_CALLBACK_URL`/`GITHUB_CALLBACK_URL` (required in production), and gateway vars.
>
> 📌 **AI Blog & Newsletter status:** see [`docs/AI_BLOG_NEWSLETTER_STATUS.md`](docs/AI_BLOG_NEWSLETTER_STATUS.md) — backend complete; remaining work is env keys (AWS SES), one EF migration, and frontend UI.

| Service | `.env` location | Port |
| ------- | --------------- | ---- |
| Auth | `services/auth-service/AuthService.API/.env` | 5000 |
| Landing Page | `services/landing-page-service/LandingPageService.API/.env` | 5287 |
| Blog | `services/blog-service/BlogService.API/.env` | 5290 |
| Project | `services/project-service/ProjectService.API/.env` | 5296 |
| Record | `services/record-service/RecordService.API/.env` | 5295 |
| Activity | `services/activity-service/ActivityService.API/.env` | 5293 |
| Risk | `services/risk-service/RiskService.API/.env` | 5292 |
| AI Studio | `services/ai-studio/.env` | 5291 |
| AI Search | `services/ai-search-service/.env` | 5293 |
| Search | `services/search-service/.env` (or `SearchService.API/.env`) | 5298 |
| Professional Network | `services/professional-network-service/.env` | 5297 |
| Notification | `services/notification-service/.env` | 8081 |

Key variables (all services):

```env
DATABASE_URL=postgresql://user:pass@host:5432/db?sslmode=require
JWT_SECRET=<64-char hex secret, shared>
JWT_ISSUER=auth-service
JWT_AUDIENCE=portfolio-api
JWKS_URL=https://<auth-service-host>/.well-known/jwks.json   # RS256 verification
# JWT_ALLOW_HS256=false   # sunset HS256 once all tokens are RS256
REDIS_HOST=...
REDIS_PORT=...
REDIS_USER=default
REDIS_PASSWORD=...
INTER_SERVICE_API_KEY=<shared secret for X-Api-Key>
NOTIFICATION_SERVICE_URL=http://localhost:8081
AUTH_SERVICE_URL=http://localhost:5000
```

Auth-service-only additions:

```env
JWT_RSA_PRIVATE_KEY=<PEM or base64-PEM RSA key>   # enables RS256 signing + JWKS
GOOGLE_CALLBACK_URL=https://<host>/api/v1/auth/google/callback   # REQUIRED in prod
GITHUB_CALLBACK_URL=https://<host>/api/v1/auth/github/callback   # REQUIRED in prod
GATEWAY_SECRET=<shared secret for X-Gateway-Secret>
```

AI Studio additions:

```env
AI_RUN_WORKERS=false        # web service; true on the dedicated worker service
BYOK_MASTER_KEY=<64-hex chars>   # openssl rand -hex 32
OPENAI_API_KEY= / ANTHROPIC_API_KEY= / GROQ_API_KEY=
```

AI Search additions:

```env
PROVIDER_KEY_MASTER_KEY=<fernet key>   # python -c "from cryptography.fernet import Fernet; print(Fernet.generate_key().decode())"
EMBEDDING_DIMENSIONS=1536              # must match the enabled embedding model
OPENAI_API_KEY= / GROQ_API_KEY= / OPENROUTER_API_KEY=   # env-fallback provider keys
BLOG_SERVICE_URL=http://localhost:5290
RISK_SERVICE_URL=http://localhost:5292
NOTIFICATION_SERVICE_URL=http://localhost:8081
SITE_BASE_URL=http://localhost:5287
CORS_ALLOWED_ORIGINS=http://localhost:5287
```

### 🔎 Embedding the search/chat widget

Drop this into any page (no build step, vanilla JS):

```html
<script src="https://<ai-search-host>/widget.js"
        data-api="https://<ai-search-host>"
        data-mode="both"></script>
```

`data-mode`: `search` (results only), `chat` (grounded Q&A with history), or `both`. Optional: `data-placeholder`, `data-position="bottom-left"`. Admin console: `https://<ai-search-host>/admin` (paste an admin JWT).

Landing-page-specific:

```env
ASPNETCORE_URLS=http://localhost:5287
CORS_ALLOWED_ORIGINS=http://localhost:3000,http://localhost:5287
ENABLE_SWAGGER=true
SWAGGER_ADMIN_USER=admin-sancy
SWAGGER_ADMIN_PASSWORD=<strong password>
IMAGEKIT_ID=...
IMAGEKIT_URL_ENDPOINT=...
IMAGEKIT_PUBLIC_KEY=...
IMAGEKIT_PRIVATE_KEY=...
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

## 🌐 Landing Page Service (port 5287)

Public content endpoints (no auth) and admin-gated management endpoints (JWT + `Admin` role). Inter-service outbox endpoints use `X-Api-Key`.

| Method | Endpoint                              | Auth        | Description              |
| ------ | ------------------------------------- | ----------- | ------------------------ |
| GET    | `/api/v1/content/intro`               | ❌          | Get intro content        |
| POST   | `/api/v1/content/intro`               | ✅ Admin    | Update intro content     |
| GET    | `/api/v1/content/projects`            | ❌          | List projects            |
| POST   | `/api/v1/content/projects`            | ✅ Admin    | Create project           |
| GET    | `/api/v1/media`                       | ❌          | List media assets        |
| POST   | `/api/v1/media`                       | ✅ Admin    | Upload media (ImageKit)  |
| GET    | `/api/v1/outbox/pending`              | 🔑 X-Api-Key| Poll pending outbox msgs |
| POST   | `/api/v1/outbox/ack`                  | � X-Api-Key| Acknowledge processed    |

> Full endpoint list: Swagger UI at `/swagger` (gated by `ENABLE_SWAGGER` + basic auth) or ApiPilot OpenAPI at `/openapi/v1.json`.

---

## 🔎 Search Service (port 5298)

Site-wide search across all services. Public search endpoints, JWT-protected user history, Admin-gated analytics/reindex, and `X-Api-Key`-gated indexing ingestion.

| Method | Endpoint                              | Auth        | Description                    |
| ------ | ------------------------------------- | ----------- | ------------------------------ |
| GET    | `/api/v1/search`                      | ❌          | Full-text + fuzzy search       |
| GET    | `/api/v1/search/suggestions`          | ❌          | Query suggestions              |
| GET    | `/api/v1/search/popular`              | ❌          | Popular searches               |
| GET    | `/api/v1/search/facets`               | ❌          | Category/tag facets            |
| GET    | `/api/v1/search/recent`               | ✅ JWT      | Recent searches (per user)     |
| GET    | `/api/v1/search/history/viewed`       | ❌/✅       | Recently viewed (user/session) |
| POST   | `/api/v1/search/events`               | ❌          | Record search/click events     |
| POST   | `/api/v1/search/history/view`         | ❌          | Record page view               |
| DELETE | `/api/v1/search/history`              | ✅ JWT      | Clear search history           |
| GET    | `/api/v1/search/content-types`        | ❌          | List registered content types  |
| POST   | `/api/v1/search/content-types`        | ✅ Admin/Service | Register content type      |
| PUT    | `/api/v1/search/content-types/{id}`   | ✅ Admin/Service | Update content type        |
| DELETE | `/api/v1/search/content-types/{id}`   | ✅ Admin    | Delete content type            |
| POST   | `/api/v1/index/events`                | 🔑 X-Api-Key| Ingest index event (outbox)    |
| GET    | `/api/v1/outbox/pending`              | 🔑 X-Api-Key| Pending outbox messages        |
| POST   | `/api/v1/outbox/ack`                  | 🔑 X-Api-Key| Acknowledge outbox messages    |
| GET    | `/api/v1/admin/search/health`         | ✅ Admin    | Indexing health                |
| POST   | `/api/v1/admin/search/reindex`        | ✅ Admin    | Trigger reindex                |
| GET    | `/api/v1/admin/search/analytics`      | ✅ Admin    | Search analytics (≤365 days)   |
| GET    | `/api/v1/admin/search/zero-results`   | ✅ Admin    | Zero-result queries            |
| GET    | `/health/live` `/health/ready`        | ❌          | Liveness / readiness probes    |

Producers (project, blog, professional-network services) publish `create`/`update`/`delete` events to `POST /api/v1/index/events` with the `X-Api-Key` header; the outbox worker indexes them asynchronously.

---

## 💼 Professional Network Service (port 5297)

Career-matrix content: skills, experience, certifications, recommendations. JWT-authenticated reads, Admin-gated writes, publishes index events to search-service.

| Method | Endpoint                                   | Auth     | Description              |
| ------ | ------------------------------------------ | -------- | ------------------------ |
| GET    | `/api/v1/skills` `/experience` `/certifications` | ❌/✅ | Career matrix content    |
| GET    | `/api/v1/recommendations`                  | ❌       | Public recommendations   |
| POST   | `/api/v1/recommendations`                  | ✅ JWT   | Submit recommendation    |
| GET/POST/PUT/DELETE | `/api/v1/admin/...`              | ✅ Admin | Content management       |

> Full endpoint list: `services/professional-network-service/RUN.MD`.

---

# � Authentication

## 🪪 JWT Token Structure

```json
{
  "header": {
    "alg": "RS256",
    "typ": "JWT",
    "kid": "auth-rsa-1"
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

Tokens are issued as **RS256** when `JWT_RSA_PRIVATE_KEY` is configured on auth-service (public keys served at `/.well-known/jwks.json`); consumers verify via `JWKS_URL`. **HS256** (shared `JWT_SECRET`) remains as a migration fallback until `JWT_ALLOW_HS256=false` is set everywhere.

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
� Shared .NET Libraries

Every .NET service in the stack is built on two in-house libraries that provide the resilience and API-platform plumbing — referenced by 22 projects across the repo. This is what keeps the services consistent, observable, and hardened without copy-pasted middleware.

## 🛡️ Portfolio.Resilience (`Portfolio.Resilience` v0.9.x)

A custom resilience toolkit ( Polly-style policies, purpose-built for this platform) registered via `AddPortfolioResilience(...)` in each service's `Program.cs`.

| Capability | What it provides |
| ---------- | ---------------- |
| 🔁 **Retry** | Configurable attempts, base delay, exponential backoff per policy |
| 🔌 **Circuit breaker** | Closed → Open → HalfOpen state machine; failure threshold, open duration, success probes; optional transient-only counting |
| ⏱️ **Timeout** | Per-attempt/per-pipeline timeout budgets |
| 🚧 **Bulkhead** | Concurrency isolation so one slow dependency can't exhaust threads |
| 🚦 **Rate limiter** | Outbound throttling with configurable strategies |
| 🏹 **Hedging** | Parallel hedged requests with stagger delays, cancellation of losers, won/lost events |
| 🧠 **Error classification** | Transient vs permanent mapping — HTTP status codes, PostgreSQL SQLSTATE codes, exception type names; caller-cancellation aware |
| 🔗 **Correlation** | `AsyncLocal` correlation context propagated across async flows and into outbound HTTP calls |
| 🆔 **Idempotency** | Ambient idempotency keys on outbound requests (`Idempotency-Key` header, Stripe/Adyen convention) via `ResilientHttpMessageHandler` |
| 🧹 **PII/PCI scrubbing** | `ScrubSensitiveData` + `DefaultPciScrubber` — sensitive fields stripped from logs/events before they leave the process |
| 📊 **Observability** | `ILogSink`/`IMetricSink` (console, file, in-memory, composite), latency tracker, circuit-breaker monitor, structured `ResilienceEvent`s |

**Named policies in use** (e.g. search-service): `neon-database` (5 retries, 2s base delay, 15s timeout, circuit opens after 5 failures) and `content-service-api` (3 retries, 10s timeout) — plus `EnableRetryOnFailure` on the Npgsql connection itself.

## 🚀 ApiPilot (`ApiPilot.*` v1.0.7)

An API-platform layer (`ApiPilot.Core`, `ApiPilot.AspNetCore`, `ApiPilot.Security`) that standardizes every service's HTTP surface.

| Capability | What it provides |
| ---------- | ---------------- |
| 📦 **Error envelope** | `ErrorResponse` — stable machine-readable codes + safe human messages; `IApiErrorMapper` maps exceptions without leaking stack traces |
| 🔍 **Correlation IDs** | Incoming `X-Correlation-Id` validated against a regex; invalid IDs replaced (never trusted); echoed in every response `meta` block |
| 🛡️ **CSRF protection** | `AddApiPilotCsrf` + `UseApiPilotCsrfProtection` — token-based CSRF for cookie-authenticated flows |
| 🌐 **Origin policy** | `AddApiPilotOriginPolicy` — exact-match allowlist of `CORS_ALLOWED_ORIGINS`, `CSRF_ORIGIN_REJECTED` on mismatch, same-origin allowed, missing-origin policy configurable |
| 🍪 **Secure cookies** | `AddApiPilotCookies` + Data Protection for cookie encryption/signing |
| 📄 **Fetch metadata** | `UseApiPilotFetchMetadata` — `Sec-Fetch-*` header enforcement for modern browsers |
| 📑 **Pagination** | `AddApiPilotPagination` — consistent page/pageSize request & envelope handling |
| 🧾 **OpenAPI** | `AddApiPilotOpenApi` — auto-generated, titled per-service API documents |
| 🔀 **Content negotiation** | `UseApiPilotContentNegotiation` + `AddApiPilotJson` — consistent JSON serialization (incl. dictionary key casing) |
| ⚠️ **Exception middleware** | `AddApiPilotExceptions` / `UseApiPilotExceptions` — unhandled exceptions become safe error envelopes, never raw 500s |

**Typical registration** (identical across services):

```csharp
builder.Services.AddControllers().AddApiPilotJson();
builder.Services.AddApiPilotCorrelation();
builder.Services.AddApiPilotExceptions();
builder.Services.AddApiPilotPagination();
builder.Services.AddApiPilotCsrf();
builder.Services.AddApiPilotCookies();
builder.Services.AddApiPilotOriginPolicy(o => { /* CORS_ALLOWED_ORIGINS allowlist */ });
builder.Services.AddApiPilotFetchMetadata();
builder.Services.AddApiPilotOpenApi(o => o.DocumentTitle = "...");

app.UseApiPilotCorrelation();
app.UseApiPilotExceptions();
app.UseApiPilotCsrfProtection();
app.UseApiPilotOriginPolicy();
app.UseApiPilotFetchMetadata();
app.UseApiPilotContentNegotiation();
```

> **Why it matters:** Portfolio.Resilience makes inter-service calls and DB access survive partial outages (retry → circuit → fallback), while ApiPilot makes every public API behave identically — same error shape, same correlation tracing, same CSRF/origin defenses. Together they are the platform's "senior engineer" baseline: no service hand-rolls its own retry logic or error middleware.

---

# �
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

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY . .

RUN dotnet publish -c Release -o /app/publish

# Stage 2: Runtime

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

WORKDIR /app

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "AuthService.API.dll"]
```

---

# 📊 API Documentation

## 📚 Swagger UI

Once running, access:

| Service | Swagger URL | Auth |
| ------- | ----------- | ---- |
| Auth | `http://localhost:5000/swagger` | JWT (`Authorize` button) |
| Landing Page | `http://localhost:5287/swagger` | Basic auth (`SWAGGER_ADMIN_USER`/`SWAGGER_ADMIN_PASSWORD`) |
| Notification | `http://localhost:8081/swagger/index.html` | Basic auth (when `ENABLE_SWAGGER=true`) |

Landing-page ApiPilot OpenAPI spec: `http://localhost:5287/openapi/v1.json`

### ✨ Features

- 🔒 JWT / basic authentication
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

# 🔒 Security Hardening

The stack was audited and hardened. Key controls now in place:

| Control | Where | Notes |
| ------- | ----- | ----- |
| JWT fail-fast | All .NET services | `JWT_SECRET` >= 32 chars required at startup |
| Asymmetric JWT (RS256) | All services | JWKS verification; HS256 sunset via `JWT_ALLOW_HS256=false` |
| OAuth redirect fail-closed | auth-service | `GOOGLE/GITHUB_CALLBACK_URL` required in prod — no Host-header fallback |
| 🤖 Conversational brief | ai-studio | `POST /api/v1/ai/assist/blog-brief` — free-text idea → structured brief → optional direct job + cover image |
| 🖼️ Image model routing | ai-studio | `role="image"` on custom/platform models; resolution: user image model → BYOK OpenAI key → platform image model → env |
| 📬 Newsletter events | blog-service | subscribe/confirm/unsubscribe/campaign emit outbox events for notification-service email channel |
| Per-user rate limiting | ai-studio | JWT-sub keyed sliding window (`AI_RATE_LIMIT_PER_MIN`) |
| SSRF guard | ai-studio | DNS resolution + per-request re-validation; port 443 only |
| Security headers + HSTS | All services | nosniff, DENY, no-referrer, CSP `default-src 'none'`, HSTS |
| Non-root containers | All Dockerfiles | `USER` set; `.dockerignore` excludes `.env*`/secrets from build context |
| Worker isolation | ai-studio | `AI_RUN_WORKERS=false` on web; dedicated worker service |
| Admin-gated OpenAPI | ai-studio | `/openapi/v1.json` requires admin role |
| Forwarded headers | .NET services | `UseForwardedHeaders` so rate limits/audit see real client IP |
| CORS allowlists | All services | No wildcard ACAO at gateway; per-service `CORS_ALLOWED_ORIGINS` |
| Admin policy | Landing page | `[Authorize(Policy="Admin")]` on content mutations |
| Redis TLS | Landing page | Certificate validation enforced for Aiven Redis |
| Rate limiting | Landing page | Sliding-window per-IP middleware |
| Constant-time API key | Outbox endpoints | `X-Api-Key` compared with `CryptographicOperations.FixedTimeEquals` |
| Swagger gating | Landing page + Notification | `ENABLE_SWAGGER` flag + HTTP basic auth; no fallback creds |
| File upload validation | Landing page | Type allowlist, size cap, filename sanitization |
| CSRF / Origin policy | Landing page | ApiPilot origin policy; `AllowMissingOrigin=true` for non-browser clients (Postman/curl/mobile) — JWT uses `Authorization` header, not cookies, so no ambient-authority CSRF risk |
| Analytics/health restriction | Landing page | Sensitive endpoints restricted |
| `.env` hygiene | All services | `.env` gitignored; no secrets committed; UTF-8 (no BOM) |

> **Production checklist:** rotate `INTER_SERVICE_API_KEY` and `SWAGGER_ADMIN_PASSWORD`, set `ENABLE_SWAGGER=false` (or strong creds), update `CORS_ALLOWED_ORIGINS` to the real frontend domain, and ensure `ASPNETCORE_ENVIRONMENT=Production`.

---

# 🔧 Troubleshooting

## ⚠️ Common Issues

| Issue                        | Solution                         |
| ---------------------------- | -------------------------------- |
| ❌ Database connection fails | Check Neon/PostgreSQL is running |
| 🔐 JWT token invalid         | Verify `JWT_SECRET` in `.env`    |
| ⚡ Redis connection refused  | Run `docker-compose up -d redis` |
| 📨 Outbox not delivering     | Check `INTER_SERVICE_API_KEY` matches across services; notification-service polls `/api/v1/outbox/pending` |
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
