# AI Search Service

Modular AI search + agent platform: hybrid (keyword + vector) search, grounded
chat with citations, a capability registry, an execution gateway for
human-approved actions, integrations, and analytics.

## Stack

- FastAPI + SQLAlchemy async + Alembic
- PostgreSQL + pgvector + pg_trgm
- LangGraph agent workflow (`app/agents/graph.py`)
- SSE streaming chat widget (`/widget.js`)

## Run

```bash
cp .env.example .env          # fill DATABASE_URL, JWT_SECRET, provider keys
alembic upgrade head          # migrations/versions/0001..0005
uvicorn app.main:app --port 8000
```

In-process indexer runs when `AI_RUN_WORKERS=true` (default); set false and run
`workers/indexer.py` separately in production.

## API surface (all under /api/v1)

| Area | Endpoints |
|---|---|
| Search | `POST /search/query`, `GET /search/suggestions`, `/trending`, `/facets`, `POST /search/click`, `GET /search/related` |
| Agent | `POST /agent/chat` (SSE), `GET/POST/PATCH/DELETE /agent/conversations*`, `POST /agent/conversations/{id}/share`, `GET /agent/shared/{token}`, `POST/GET /agent/handoff`, `POST/GET/PUT /agent/preferences`, `POST /agent/feedback`, `POST /agent/reset` |
| Actions | `POST /actions`, `POST /actions/{id}/confirm|reject`, `POST /actions/{id}/preview` (dry-run) |
| Registry | `GET/POST/PATCH/DELETE /registry/capabilities*`, `POST /registry/discover` (OpenAPI → capabilities) |
| Integrations | `/integrations`, `/integrations/{id}/services`, `/integrations/{id}/sync` |
| Events | `POST /events/business` (HMAC-signed, deduplicated) |
| Knowledge | `/knowledge/*` (curated answers, eval questions) |
| Analytics | `GET /analytics/search`, `/analytics/alerts`, `POST /analytics/alerts`, `POST /analytics/alerts/evaluate`, `GET /analytics/feedback/export` |
| Admin | `/search/admin/*` — providers, models, credentials, sources, curated, synonyms, eval, usage, unanswered, audit, governance-rules, ranking-rules, skills |
| MCP | `/mcp` — MCP server endpoint exposing active read capabilities |

Public widget: `GET /widget.js`; admin console: `GET /admin`.

## Feature map (blueprint)

- **Ingestion**: blog/json_feed/sitemap/crawl/file connectors, JSON-LD
  extraction, chunking, embeddings, idempotent upsert, governance
  include/exclude rules, injection/secret scanning, language detection,
  freshness flags.
- **Retrieval**: hybrid FTS+vector search, trigram suggestions, reranking
  (rules + optional model), ranking rules (boost/bury), language filter,
  sort, explanations, impressions/clicks, related items.
- **Conversation**: persisted state, rolling summary, guardrails, skills,
  answer cache (permission-keyed), citation verification, read-tool
  execution, page context, share links, human handoff, preferences.
- **Actions**: delegated identity, dry-run preview, confirmation flow,
  idempotency keys, audit log, rate limits.
- **Platform**: capability lifecycle (proposed→active/deprecated/disabled),
  health-aware selection, shadow mode, signed events, usage metering,
  retention, alert rules.

## Tests

```bash
python -m pytest tests -q
```
