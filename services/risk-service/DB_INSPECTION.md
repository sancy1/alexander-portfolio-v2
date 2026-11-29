# Blog Service — S02 Database Inspection (Read-Only)

**Date:** 2026-11-28 · **Method:** `psql` SELECT-only queries against Neon · **Condition A compliant:** no DDL/DML executed, no objects created/modified/dropped.

## Connection

- **Host:** `ep-fragrant-bread-aqz5rywh-pooler.c-8.us-east-1.aws.neon.tech` (pooler endpoint)
- **Database:** `neondb` · **User:** `neondb_owner`
- **PostgreSQL:** 17.12 (aarch64) — `gen_random_uuid()` is built-in; **uuid-ossp NOT required** (condition B satisfied)

## Schemas present

| Schema | Tables | Owner service |
|---|---|---|
| `public` | 6 (`Admins`, `EventRoutes`, `OutboxMessages`, `SocialUsers`, `__EFMigrationsHistory`, `v_EventRouteSummary`) | auth-service (PascalCase convention) |
| `landing_page` | 23 | landing-page-service |
| `notification` | 18 | notification-service |
| `blog` | **does not exist** | — ready for M01+ migrations |

System schemas: `pg_catalog`, `information_schema`, `pg_toast`.

## Extensions

| Extension | Version | Needed by blog? |
|---|---|---|
| `plpgsql` | 1.0 | built-in, always present |
| `pg_trgm` | **NOT installed** | only if trigram search indexes are kept — defer decision; installing is a shared-infra change requiring approval |
| `uuid-ossp` | not installed | **not needed** — `gen_random_uuid()` built-in on PG17 |

## Roles & privileges

- `neondb_owner`: `rolsuper=f`, `rolcreatedb=t`, `rolcreaterole=t`
- `has_database_privilege(neondb_owner, neondb, CREATE)` = **true** → can `CREATE SCHEMA blog`
- `has_schema_privilege(neondb_owner, public, CREATE)` = **true**
- Full DML grants confirmed on `landing_page` tables (INSERT/SELECT/UPDATE/DELETE/TRUNCATE)

## Outbox contract — verified against live DB (condition C)

**Table names confirmed:** `landing_page.outbox_messages` + `landing_page.outbox_message_consumers`.
The name `outbox_consumers` in early docs was **wrong** — actual is `outbox_message_consumers`.
(`notification.outbox_consumer_offset_tracking` is a different thing: notification's own Kafka-style offset table.)

### `outbox_messages` — 23 columns (live-verified)

`id uuid PK default gen_random_uuid()` · `event_id uuid NOT NULL` (UNIQUE `ux_outbox_event_id`) · `event_type varchar NOT NULL` · `routing_key varchar NOT NULL` · `broker varchar NOT NULL default 'api'` · `source_service varchar NOT NULL default 'landing-page-service'` · `correlation_id uuid NULL` · `causation_id uuid NULL` · `payload jsonb NOT NULL` · `payload_size_bytes bigint NULL` · `is_processed bool NOT NULL default false` · `processed_at/published_at/next_retry_at timestamptz NULL` · `retry_count int NOT NULL default 0` · `max_retries int NOT NULL default 5` · `last_error text NULL` · `error_details jsonb NULL` · `headers jsonb NOT NULL default '{}'` · `delivery_guarantee varchar NOT NULL default 'at_least_once'` · `version int NOT NULL default 1` · `created_at/updated_at timestamptz NOT NULL default now()`

### CHECK constraints (8) — blog copy must adapt `source_service`

1. `chk_outbox_broker`: `broker = 'api'`
2. `chk_outbox_delivery_guarantee`: IN (`at_least_once`,`at_most_once`,`exactly_once`)
3. `chk_outbox_max_retries`: `max_retries >= 0`
4. `chk_outbox_payload_size`: NULL or `>= 0`
5. `chk_outbox_processed_consistency`: `(is_processed=false AND processed_at IS NULL) OR (is_processed=true AND processed_at IS NOT NULL)`
6. `chk_outbox_retry_ceiling`: `retry_count <= max_retries + 5`
7. `chk_outbox_retry_count`: `retry_count >= 0`
8. `chk_outbox_source_service`: `source_service = 'landing-page-service'` → **blog's table must use `'blog-service'`**

### Indexes — 8 on outbox_messages + 4 on consumers

Pending partial (`is_processed=false`), retry partial, failed partial, `created_at DESC`, `event_type+created_at`, correlation/causation partials; consumers: PK, UNIQUE(`outbox_message_id`,`consumer_id`), 2 btree indexes.

### HTTP contract (verified in `OutboxController.cs` + Go ingestor `landing_outbox_ingestor.go`)

- `GET /api/v1/outbox/pending?consumer=X&limit=N` — header `X-Api-Key`; returns `{messages:[{id:eventId, eventType, routingKey, payload:<JSON string>, createdAt}], count}` — **exactly 5 fields, payload is a JSON-encoded string**
- `POST /api/v1/outbox/ack` — body `{consumer:"notification-service", messageIds:[eventId...]}` → `{acknowledged:N}`; ack targets `event_id`, upserts consumer row
- `GET /api/v1/outbox/status?consumer=X`
- Pending semantics: `!is_processed` AND no consumer row with `processed_at != null` for that consumer; ordered `created_at ASC`; limit clamped 1–100
- Auth: constant-time `X-Api-Key` compare vs `INTER_SERVICE_API_KEY`; **no fallback — rejects all if unset**
- Consumer id used by notification-service: **`notification-service`**
- Events without `userId` in envelope are SKIP-marked processed by the ingestor → blog events MUST carry `userId`

## Implications for blog migrations

- M01 creates `blog.outbox_messages` + `blog.outbox_message_consumers` mirroring the above, with `source_service` CHECK = `'blog-service'` and index names prefixed `idx_blog_outbox_*`
- No extension installation needed for M01–M02; `pg_trgm` decision deferred to search sprint
- `blog` schema creation + all migrations remain **blocked pending review** (condition D)
