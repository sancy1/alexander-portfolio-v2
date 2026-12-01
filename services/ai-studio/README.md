# AI Studio

**AI generation platform** (Python/FastAPI) — LLM-powered content generation,
assistants, automations, image generation, voice, BYOK (bring-your-own-key),
custom models, prompt management, and usage tracking. Consumed by record-service
(Studio tab) and blog-service (AI writing); emits `ai.*` events to the activity feed.

- **Port:** `5291` (`PORT` env)
- **Stack:** Python 3.12+, FastAPI, SQLAlchemy (async) + PostgreSQL, Pydantic v2,
  httpx, JWT validation via auth-service JWKS
- **Schema:** `ai` (isolated)

---

## 1. Feature Overview

### API surface (`/api/v1/...`)

| Route module | Features |
|---|---|
| `health` | `/health`, `/health/ready` liveness/readiness |
| `outbox` | Outbox polling/ack for downstream consumers (`activity-service`) |
| `byok` | Bring-your-own-key: users supply their own LLM API keys (encrypted at rest) |
| `custom_models` | Register custom model endpoints/configs |
| `usage` | Token/cost usage tracking per user/model |
| `jobs` | Async generation jobs: submit → poll → result (long-running LLM calls) |
| `automations` | Scheduled/recurring AI automations |
| `automation_plans` | Automation plan templates |
| `admin` | Admin-only management endpoints |
| `assist` | Interactive AI assist (chat-style completion) |
| `prompts` | Prompt template CRUD + versioning |
| `settings` | Per-user AI settings |
| `images` | Image generation routes |
| `voice` | Voice/TTS routes |
| `user_settings` | User preferences |
| `plans` | Plan/quota management |

### Agents

`app/agents/` — agent framework with tools (`web_search`, `web_fetch`, `sources`)
built on a shared `base.py`. Used by assist/automation flows for grounded,
tool-augmented generation.

---

## 2. Architecture

```
ai-studio/
├── app/
│   ├── main.py                    FastAPI app factory + router registration
│   ├── api/v1/
│   │   ├── routes/                health, outbox, byok, custom_models, usage,
│   │   │                          jobs, automations, automation_plans, admin,
│   │   │                          assist, prompts, settings, images, voice, …
│   │   └── dependencies/          auth (JWT/JWKS), features (entitlement checks)
│   ├── agents/                    agent framework + tools (web_search, web_fetch)
│   ├── application/               use-case services
│   ├── core/                      config, security, logging
│   ├── domain/                    entities/value objects
│   ├── infrastructure/            DB (SQLAlchemy), outbox, external LLM clients
│   └── schemas/                   Pydantic request/response models
├── requirements.txt
└── .env                           secrets (gitignored)
```

### Generation flow

```
client (record-service Studio / blog-service / frontend)
  → POST /api/v1/jobs (JWT)
  → job queued → worker calls LLM provider (platform key or user BYOK key)
  → result persisted + usage recorded
  → ai.generation.completed outbox event (same transaction)
  → activity-service polls outbox → user feed
```

---

## 3. Security Model

- **JWT auth** — validated via auth-service JWKS (`JWKS_URL`); `dependencies/auth.py`.
- **BYOK encryption** — user-supplied provider keys encrypted at rest; never logged
  (scrubbed by structured logging).
- **Feature gates** — `dependencies/features.py` entitlement checks per plan.
- **Rate limiting** — per-user on generation endpoints (token cost control).
- **Outbox** — transactional outbox for `ai.*` events; per-consumer API-key auth
  (`INTER_SERVICE_API_KEY_AI` on the consumer side).

---

## 4. Events

Outbound (`ai.*`, `source_service='ai-studio'`):

| Event | Emitted on | Activity classification |
|---|---|---|
| `ai.generation.completed` | generation job finishes | ai / ai_generation |
| `ai.automation.completed` | automation run finishes | ai / ai_automation |
| `ai.automation.failed` | automation run fails | ai / ai_job_failed |

Consumed by: **activity-service** (outbox poller, consumer `activity-service`).

---

## 5. Configuration

See `.env` (gitignored). Key variables:

| Variable | Purpose |
|---|---|
| `PORT` | `5291` |
| `DATABASE_URL` | Neon Postgres (shared DB, `ai` schema) |
| `JWT_AUDIENCE` / `JWKS_URL` | JWT validation via auth-service |
| `BLOG_SERVICE_URL` / `RISK_SERVICE_URL` | Inter-service calls |
| LLM provider keys | Platform keys for generation (OpenAI/Anthropic/…) |
| `INTER_SERVICE_API_KEY` | Legacy shared key for outbox consumers |

---

## 6. Local Development

```powershell
cd services\ai-studio
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r requirements.txt
# apply DB migrations (Alembic) if present
uvicorn app.main:app --reload --port 5291
```

Smoke checks: `curl http://localhost:5291/health`,
`curl http://localhost:5291/health/ready`,
`curl http://localhost:5291/openapi.json` (FastAPI auto-docs).

---

## 7. Service Relations

- **auth-service** — JWT issuer (JWKS); user identity for all routes.
- **record-service** — Studio tab: AI-assisted record generation.
- **blog-service** — AI-assisted writing/drafting.
- **activity-service** — polls `ai.*` outbox events into the user feed.
- **risk-service** — abuse/risk checks for generation endpoints (reserved).
