# Launch SLAs, On-Call & Dashboards (S45)

## Service levels (public launch)

| Service | Availability target | p95 reads | Notes |
|---|---|---|---|
| blog-service | 99.9% | < 200ms | public content; scheduled publishing must not slip > 5 min |
| ai-studio API | 99.5% | generation start < 5s @ 100 VUs | provider outages degrade gracefully (fail-closed decisions) |
| ai-studio workers | — | job pickup < 10s | `FOR UPDATE SKIP LOCKED`; lease reclaim on crash |
| risk-service | 99.9% | decision < 50ms | fail-open/closed per `risk_rules` config |
| auth-service | 99.9% | login < 500ms | JWKS endpoint cached 1h by consumers |

## On-call

- **Primary:** platform owner; **Secondary:** rotating dev.
- **Alert sources:** Render service health, Neon connection saturation, Redis memory, `security_incidents` (open > 15 min), outbox lag > 10k messages, provider circuit-breaker open.
- **Escalation:** page → 15 min no ack → secondary → 30 min → incident bridge.

## Dashboards (minimum viable)

1. **Ops:** request rate/latency/errors per service (Render metrics + structlog → log drain).
2. **AI Studio:** `GET /api/v1/ai/admin/usage` — jobs/day, tokens, cost, error rate, provider health.
3. **Blog:** `GET /api/v1/blog/admin/stats` — posts, views, engagement.
4. **Risk:** open `security_incidents` / `review_cases` counts; suspension rate.
5. **Infra:** Neon CPU/connections, Redis memory/evictions, outbox consumer lag.

## Runbooks (published)

- `docs/RUNBOOK_AUTOMATION_VOICE.md` — automation plans, scheduled publishing, voice sessions
- `docs/RECOVERY_RUNBOOK.md` — DB restore, worker crash, provider outage, outbox drain
- `docs/OWASP_ASVS_CHECKLIST.md` — security posture + findings log
- `docs/BETA_SMOKE.md` — pre-release verification

## Definition of done (v2.1 §16.2 adapted)

- [x] All sprint deliverables S01–S44 merged; tests green (226 ai-studio, 122 blog)
- [x] Migrations applied; EF/Alembic snapshots current
- [x] JWKS endpoint live; RS256 tokens verify on blog + ai-studio; HS256 fallback intact
- [ ] `JWKS_URL=https://alexander-portfolio-authservice.onrender.com/.well-known/jwks.json` set on **all** JWT consumers: blog-service, landing-page-service, ai-studio, notification-service (Go `jwt.go` + `jwks.go`)
- [x] Feature flags wired for voice/images/automation/assist
- [x] Load scripts + thresholds defined (`tests/load/`)
- [x] Runbooks + SLA doc published
- [ ] Staging soak: 72h beta with `BETA_SMOKE.md` passed
- [ ] Pentest findings from `OWASP_ASVS_CHECKLIST.md` closed or risk-accepted
- [ ] `JWT_RSA_PRIVATE_KEY` set in production; HS256 secret rotation scheduled post-migration
