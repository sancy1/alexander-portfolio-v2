# Beta Smoke Checklist (S44)

Run against staging before opening beta to external users.

## Auth & access
- [ ] Login (social + admin) issues token; `/.well-known/jwks.json` returns RSA key when `JWT_RSA_PRIVATE_KEY` set
- [ ] HS256 tokens still validate during migration window
- [ ] Revoked token rejected (logout → blacklist)

## Blog
- [ ] Create/edit/publish post; slug uniqueness; scheduled post publishes at due time
- [ ] Analytics track endpoint increments counters; admin stats endpoint returns data (admin only)
- [ ] Comments/reactions/bookmarks work; API-key external endpoints respect scopes

## AI Studio
- [ ] Generate draft → job completes → blog draft created (S18 handoff)
- [ ] BYOK key save/use; platform models toggle works
- [ ] Images: generate/import/attach (feature flag on/off)
- [ ] Voice: transcribe short audio → edit → to-draft (feature flag on/off)
- [ ] Automation plans: create daily plan → run executes → review/schedule policy honored
- [ ] Usage limits enforced; admin `/api/v1/ai/admin/usage` returns aggregates

## Risk
- [ ] `POST /api/v1/risk/decisions` returns allow/throttle/deny per rules
- [ ] Volume spike opens `security_incidents` + `review_cases`; resolve endpoint closes both

## Flags (S44)
- [ ] `FEATURE_VOICE=false` → voice endpoints 503 `FEATURE_DISABLED`
- [ ] `FEATURE_IMAGES=false`, `FEATURE_AUTOMATION_PLANS=false`, `FEATURE_ASSIST=false` same

## Non-functional
- [ ] p95 reads < 200ms, generation start < 5s @ 100 VUs (k6 scripts in `tests/load/`)
- [ ] No open S43 security findings
- [ ] Runbooks current: `RUNBOOK_AUTOMATION_VOICE.md`, `RECOVERY_RUNBOOK.md`
