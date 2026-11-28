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

## Port Map

| Service | Port | Health Path |
|---|---|---|
| auth-service | 5000 | `/health/ready`, `/health/live` |
| landing-page-service | 5287 | `/api/v1/health`, `/api/v1/health/ping` |
| notification-service | 8081 | `/health`, `/ready`, `/api/v1/ping` |
| blog-service | 5290 | `/api/v1/health`, `/api/v1/health/ping` |