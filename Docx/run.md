# Service Runbook

Quick-start commands for all platform services. Run each from the repo root
(`c:\Users\HP\Desktop\alexander-portfolio-v2`) unless noted otherwise.

Swagger UI credentials (all .NET services): `admin-sancy` / `sweetJESUS`

---

## Auth Service (.NET) — port `5000`

```powershell
cd services\auth-service

# Option A — from service root
dotnet run --project AuthService.API\AuthService.API.csproj

# Option B — from project dir
cd AuthService.API
dotnet run
```

| Check | Command |
|---|---|
| Health (ready) | `curl http://localhost:5000/health/ready` |
| Health (live) | `curl http://localhost:5000/health/live` |
| Swagger UI | http://localhost:5000/swagger (basic auth) |
| Swagger JSON | `curl -u admin-sancy:sweetJESUS http://localhost:5000/swagger/v1/swagger.json` |

Notes:
- Swagger only loads when `ENABLE_SWAGGER=true` (set in `.env`).
- No ApiPilot OpenAPI endpoint — Swashbuckle only.
- OAuth callbacks point at `http://localhost:5000` (`GOOGLE_CALLBACK_URL`, `GITHUB_CALLBACK_URL`).

---

## Landing Page Service (.NET) — port `5287`

```powershell
cd services\landing-page-service

# Option A — from service root
dotnet run --project LandingPageService.API

# Option B — from project dir
cd LandingPageService.API
dotnet run
```

| Check | Command |
|---|---|
| Health | `curl http://localhost:5287/api/v1/health` |
| Ping | `curl http://localhost:5287/api/v1/health/ping` |
| Dependencies (Admin JWT) | `curl http://localhost:5287/api/v1/health/dependencies` |
| DB check (Admin JWT) | `curl http://localhost:5287/api/v1/health/db` |
| Redis check (Admin JWT) | `curl http://localhost:5287/api/v1/health/redis` |
| Swagger UI | http://localhost:5287/swagger (basic auth) |
| Swagger JSON | `curl -u admin-sancy:sweetJESUS http://localhost:5287/swagger/v1/swagger.json` |
| ApiPilot OpenAPI | `curl http://localhost:5287/openapi/v1.json` |

Notes:
- `/dependencies`, `/db`, `/redis` require a valid Admin JWT (not basic auth).
- Outbox endpoints live under `/api/v1/outbox/*` (API-key auth).

---

## Notification Service (Go) — port `8081`

```powershell
cd services\notification-service

# Option A — from service root (uses .env in this dir)
go run cmd/api/main.go
```

| Check | Command |
|---|---|
| Health | `curl http://localhost:8081/health` |
| Readiness | `curl http://localhost:8081/ready` |
| Ping | `curl http://localhost:8081/api/v1/ping` |
| Metrics (API key) | `curl -H "X-Api-Key: <key>" http://localhost:8081/metrics` |
| Swagger UI | http://localhost:8081/swagger/index.html (basic auth) |

Notes:
- **Swagger is disabled when `APP_ENV=production`** (current `.env` value).
  To enable: set `APP_ENV=development` or `ENABLE_SWAGGER=true`, then restart.
- Port override: `SERVER_PORT` env var (default `8081`).
- No ApiPilot OpenAPI — swaggo Swagger only (`/swagger/doc.json` when enabled).

---

## Blog Service (.NET) — port `5290`

```powershell
cd services\blog-service

# Option A — from service root
dotnet run --project BlogService.API

# Option B — from project dir
cd BlogService.API
dotnet run
```

| Check | Command |
|---|---|
| Health | `curl http://localhost:5290/api/v1/health` |
| Ping | `curl http://localhost:5290/api/v1/health/ping` |
| Swagger UI | http://localhost:5290/swagger (basic auth) |
| Swagger JSON | `curl -u admin-sancy:sweetJESUS http://localhost:5290/swagger/v1/swagger.json` |
| ApiPilot OpenAPI | `curl http://localhost:5290/openapi/v1.json` |
| Outbox pending | `curl -H "X-Api-Key: <INTER_SERVICE_API_KEY>" "http://localhost:5290/api/v1/outbox/pending?consumer=notification-service&limit=5"` |

Notes:
- `.env` lives in `BlogService.API/` — `DB_SCHEMA=blog`, port `5290`.
- Outbox endpoints (`/api/v1/outbox/*`) use API-key auth (`X-Api-Key` header).
- EF migrations: `dotnet ef database update --project BlogService.Infrastructure --startup-project BlogService.API`
  (run from `services\blog-service`; `dotnet-ef` is a repo-local tool).

---

## Record Service (.NET) — port `5295`

```powershell
cd services\record-service

# Option A — from service root
dotnet run --project RecordService.API

# Option B — from project dir
cd RecordService.API
dotnet run
```

| Check | Command |
|---|---|
| Health | `curl http://localhost:5295/api/v1/health` |
| Ping | `curl http://localhost:5295/api/v1/health/ping` |
| Swagger UI | http://localhost:5295/swagger (basic auth) |
| ApiPilot OpenAPI | `curl http://localhost:5295/openapi/v1.json` |
| Outbox pending | `curl -H "X-Api-Key: <INTER_SERVICE_API_KEY>" "http://localhost:5295/api/v1/outbox/pending?consumer=activity-service&limit=5"` |

Notes:
- `.env` lives in `RecordService.API/` — `DB_SCHEMA=record` via SearchPath.
- Outbox endpoints (`/api/v1/outbox/*`) use API-key auth; per-consumer keys via `INTER_SERVICE_API_KEY_<SERVICE>`.
- EF migrations: `dotnet ef database update --project RecordService.Infrastructure --startup-project RecordService.API`
  (run from `services\record-service`; `dotnet-ef` is a repo-local tool).

---

## Risk Service (.NET) — port `5292`

```powershell
cd services\risk-service

# Option A — from service root
dotnet run --project RiskService.API

# Option B — from project dir
cd RiskService.API
dotnet run
```

| Check | Command |
|---|---|
| Health | `curl http://localhost:5292/api/v1/health` |
| Ping | `curl http://localhost:5292/api/v1/health/ping` |

Notes:
- `.env` lives in `RiskService.API/`.
- Abuse-report intake for public record/blog actions.

---

## Activity Service (.NET) — port `5293`

```powershell
cd services\activity-service

# Option A — from service root
dotnet run --project ActivityService.API

# Option B — from project dir
cd ActivityService.API
dotnet run
```

| Check | Command |
|---|---|
| Health | `curl http://localhost:5293/api/v1/health` |
| Ping | `curl http://localhost:5293/api/v1/health/ping` |
| Swagger UI | http://localhost:5293/swagger (basic auth, when `ENABLE_SWAGGER=true`) |
| ApiPilot OpenAPI | `curl http://localhost:5293/openapi/v1.json` (only when `ENABLE_SWAGGER=true`) |
| Activity feed (JWT) | `curl -H "Authorization: Bearer <jwt>" "http://localhost:5293/api/v1/activity?limit=20"` |
| Day groups | `curl -H "Authorization: Bearer <jwt>" "http://localhost:5293/api/v1/activity/day-groups?limit=60"` |
| Stats / trend / breakdown | `curl -H "Authorization: Bearer <jwt>" http://localhost:5293/api/v1/activity/stats?period=week` |

Notes:
- `.env` lives in `ActivityService.API/` — schema `activity` via SearchPath. All keys from `.env.example` are required; `.env` is gitignored and excluded from the Docker build context (`.dockerignore`).
- Polls outbox of auth (`/api/outbox`), blog/record/ai-studio (`/api/v1/outbox`) every 5s as consumer `activity-service`.
- Requires `INTER_SERVICE_API_KEY_ACTIVITY` on each producer .env + matching `*_SERVICE_API_KEY` here.
- JWKS: `JWKS_URL` must be HTTPS (http allowed only for `localhost`/`127.0.0.1`/`[::1]`). Keys auto-refresh on unknown `kid` (30s cooldown) — no restart needed on rotation.
- Retention job runs daily: deletes processed inbox rows >7d, nulls `activity_events.payload` >90d, deletes events >180d.
- Rate limits: 120/min feed, 60/min stats/trend/breakdown/day-groups (per-user); 60/min health (per-IP).
- EF migrations: `dotnet ef database update --project ActivityService.Infrastructure --startup-project ActivityService.API`
  (run from `services\activity-service\ActivityService.API`; `dotnet-ef` is a repo-local tool).
- `APIPILOT_FORCE_CSRF=true` enables CSRF checks in Development.

---


## Project Service (.NET) � port `5296`

```powershell
cd services\project-service

# Option A � from service root
dotnet run --project ProjectService.API

# Option B � from project dir
cd ProjectService.API
dotnet run
```

| Check | Command |
|---|---|
| Health | `curl http://localhost:5296/api/v1/health` |
| Ping | `curl http://localhost:5296/api/v1/health/ping` |
| Swagger UI | http://localhost:5296/swagger (basic auth, when `ENABLE_SWAGGER=true`) |
| ApiPilot OpenAPI | `curl http://localhost:5296/openapi/v1.json` (only when `ENABLE_SWAGGER=true`) |
| Public listing | `curl "http://localhost:5296/api/v1/projects?tab=all&sort=latest&page=1&limit=6"` |
| Project detail | `curl http://localhost:5296/api/v1/projects/ai-weather-rag` |
| Categories | `curl http://localhost:5296/api/v1/projects/categories` |
| Admin list (Admin JWT) | `curl -H "Authorization: Bearer <jwt>" http://localhost:5296/api/v1/admin/projects` |
| Outbox pending | `curl -H "X-Api-Key: <INTER_SERVICE_API_KEY_PROJECT>" "http://localhost:5296/api/v1/outbox/pending?consumer=activity-service&limit=5"` |

Notes:
- `.env` lives in `ProjectService.API/` � schema `project` via EF default schema.
- Public reads (`/api/v1/projects*`) are anonymous; all `/api/v1/admin/*` require Admin JWT.
- Demo endpoints (`/api/v1/projects/{slug}/demo/*`) are anonymous, rate-limited, SSRF-guarded.
- Outbox events `project.*` are polled by activity-service every 5s as consumer `activity-service`.
- EF migrations: `dotnet ef database update --project ProjectService.Infrastructure --startup-project ProjectService.API`
  (run from `services\project-service`; `dotnet-ef` is a repo-local tool).

---
## Port Map

| Service | Port | Health Path |
|---|---|---|
| auth-service | 5000 | `/health/ready`, `/health/live` |
| landing-page-service | 5287 | `/api/v1/health`, `/api/v1/health/ping` |
| notification-service | 8081 | `/health`, `/ready`, `/api/v1/ping` |
| blog-service | 5290 | `/api/v1/health`, `/api/v1/health/ping` |
| risk-service | 5292 | `/api/v1/health`, `/api/v1/health/ping` |
| record-service | 5295 | `/api/v1/health`, `/api/v1/health/ping` |
| activity-service | 5293 | `/api/v1/health`, `/api/v1/health/ping` |
| project-service | 5296 | `/api/v1/health`, `/api/v1/health/ping` |