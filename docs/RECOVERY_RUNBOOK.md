# Recovery Runbook (S43)

## Database restore (Neon)
1. Identify restore point: Neon console → project → **Branches** → restore to timestamp or create branch from snapshot.
2. Point `DATABASE_URL` at restored branch; run pending migrations: `dotnet ef database update` (blog/risk/auth) / `alembic upgrade head` (ai-studio).
3. Verify: `SELECT count(*) FROM blog.posts`, `ai_studio.generation_jobs`, `risk.risk_events`.
4. Outbox: unprocessed `outbox_messages` replay automatically via consumers; check `outbox_message_consumers` lag.

## Worker crash
- **ai-studio workers** (`generation_worker`, `automation_worker`): stateless loops; restart service → resumes from DB state (`FOR UPDATE SKIP LOCKED` claims). Jobs stuck `running` > lease timeout are reclaimed.
- **blog `ScheduledPostPublisherJob`**: 5-min lease on `next_attempt_at`; crashed claims expire and are retried with backoff.
- **blog `AuthInboxPollerJob`**: cursor-based; restart resumes from last cursor.

## Provider outage (OpenAI/Anthropic down)
1. `provider_health_events` shows failures; circuit breaker opens after threshold.
2. Generation jobs fail → `generation_jobs.status='failed'`, users notified via outbox.
3. Automation plans: `consecutive_failures++` → auto-pause at 5 (S39).
4. Recovery: restore provider → `PATCH /api/v1/ai/automation-plans/{id} {"status":"active"}`; failed jobs retryable via `POST /api/v1/ai/jobs/{id}/retry`.

## Outbox backlog drain
1. Check lag: `SELECT count(*) FROM blog.outbox_messages WHERE processed_at IS NULL` (per consumer in `outbox_message_consumers`).
2. Consumers poll every few seconds; backlog drains automatically. If a consumer is stuck: check its `last_processed_at`, restart service.
3. Manual replay: `POST /api/v1/blog/internal/outbox/replay` (internal API key) for a specific event type window.

## Redis down
- Fail-open for caching; rate-limit/blacklist checks degrade — monitor `RedisStartupVerifier` logs. Restart Redis; no data loss (ephemeral).

## Rehearsal checklist (quarterly)
- [ ] Neon point-in-time restore to staging branch
- [ ] Kill `generation_worker` mid-job → verify reclaim + exactly-once blog handoff
- [ ] Block OpenAI egress → verify fail-closed decisions + plan auto-pause
- [ ] Fill outbox (bulk insert 10k) → verify drain rate < 5 min
