# Runbook — AI Automation Plans & Scheduled Publishing (S38/S39/S41)

## Components

| Piece | Location | Role |
|---|---|---|
| `automation_plans` / `automation_runs` | ai-studio Postgres (`ai_studio` schema) | RRULE-driven recurring generation |
| `automation_worker` | `services/ai-studio/workers/automation_worker.py` | 30s tick: claim due plans, enqueue jobs, reconcile runs, purge expired voice sessions |
| `scheduled_publications` | blog-service Postgres (`blog` schema) | Publish queue with lease + backoff |
| `ScheduledPostPublisherJob` | `services/blog-service/.../BackgroundServices/` | 30s tick: claim due rows `FOR UPDATE SKIP LOCKED`, publish via `PostService.TransitionAsync` |

## Failure modes & responses

### Provider outage during automation
- `JobService.enqueue` or model call fails → `automation_runs.status='failed'`, `error` recorded.
- `consecutive_failures` increments; at **5** the plan auto-pauses (`status='paused'`).
- **Response:** check provider health (`/api/v1/ai/metrics`, `provider_health_events`), resume plan via `PATCH /api/v1/ai/automation-plans/{id}` `{"status":"active"}` after fix.

### User out of allowance
- `UsageLimitExceeded` → run recorded `skipped` (`error='usage_limit'`); plan stays active and advances to next RRULE occurrence. No retry storm.

### Cost runaway
- `max_runs_per_day` (default 10, max 100) caps runs per plan per UTC day — enforced before enqueue.
- `MAX_PLANS_PER_USER = 20` caps plan count.
- `MIN_INTERVAL` equivalent: RRULE validated; exhausted rules → `RRULE_EXHAUSTED`.

### Queue backlog
- `claim_due(limit=5)` per tick per worker; `FOR UPDATE SKIP LOCKED` makes multi-instance safe.
- Blog publisher: batch 20/tick, 5-min lease on `next_attempt_at` prevents double-claim.

### Scheduled post publish failure
- `attempts++`, `next_attempt_at = now + 2^attempts min` (cap 6h); `status='failed'` after `max_attempts` (5).
- Exactly-once: `PostStatusMachine` same-status transition is a no-op; queue row flips to `published` inside the same transaction as the post update.

## Recovery procedures

1. **Stuck plan** (`next_run_at` far past, status active): check worker logs `automation plans tick`; verify `automation_worker` process is running.
2. **Stuck schedule** (post scheduled but not published): query `blog.scheduled_publications WHERE status='scheduled' AND scheduled_at < now()`; if `next_attempt_at` is null past due, worker will claim next tick. Manually reset: `UPDATE blog.scheduled_publications SET next_attempt_at = now() WHERE id = '...'`.
3. **Orphaned run** (run `queued` but job gone): `reconcile_runs` marks failed when job status is `failed`/`cancelled`; jobs missing entirely are skipped — safe to delete the run row.

## Voice sessions (S40)

- Retention: `VOICE_RETENTION_DAYS` (default 30); `cleanup_expired()` runs each worker tick.
- Quota: `VOICE_DAILY_LIMIT` (default 20 transcriptions/user/day).
- Limits: 25MB / 10min enforced at upload; magic-byte sniffing rejects non-audio.

## Staging smoke checklist (S41 gate)
1. Create plan `FREQ=MINUTELY;INTERVAL=5` with `max_runs_per_day=2` → verify only 2 runs/day, jobs enqueued, `ai.automation.started` events emitted.
2. Point `OPENAI_API_KEY` to invalid → runs fail → after 5 consecutive, plan `paused`.
3. Schedule post via `POST /api/v1/blog/posts/{id}/schedule` → verify `scheduled_publications` row → worker publishes at due time → `blog.post.published` outbox event.
4. Upload 30MB audio → `AUDIO_TOO_LARGE`; upload `.exe` → `UNSUPPORTED_AUDIO`.
