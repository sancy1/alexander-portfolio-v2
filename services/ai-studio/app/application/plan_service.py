"""Automation plans (S39) — RRULE-driven recurring generation with audit runs."""

from __future__ import annotations

import json
import uuid
from dataclasses import dataclass
from datetime import UTC, datetime, timedelta

from dateutil import rrule
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.application.job_service import JobError, JobService
from app.application.usage_service import UsageLimitExceeded
from app.core.logging import get_logger

logger = get_logger("app.automation_plans")

MAX_PLANS_PER_USER = 20
MAX_RUNS_PER_DAY_DEFAULT = 10
MAX_CONSECUTIVE_FAILURES = 5  # auto-pause after this many

_PUBLISH_POLICIES = ("review", "schedule")
_PLAN_STATUSES = ("active", "paused", "cancelled")
_CONFIG_KEYS = {
    "prompt", "role", "max_tokens", "temperature",
    "image_mode", "image_prompt", "title",
}


@dataclass
class PlanView:
    id: uuid.UUID
    name: str
    status: str
    rrule: str
    dtstart: datetime
    config: dict
    publish_policy: str
    next_run_at: datetime
    last_run_at: datetime | None
    max_runs_per_day: int
    consecutive_failures: int
    created_at: datetime


def _row_to_view(r) -> PlanView:
    cfg = r["config"]
    if isinstance(cfg, str):
        cfg = json.loads(cfg)
    return PlanView(
        id=r["id"], name=r["name"], status=r["status"], rrule=r["rrule"],
        dtstart=r["dtstart"], config=cfg or {},
        publish_policy=r["publish_policy"], next_run_at=r["next_run_at"],
        last_run_at=r["last_run_at"], max_runs_per_day=r["max_runs_per_day"],
        consecutive_failures=r["consecutive_failures"], created_at=r["created_at"],
    )


_COLS = (
    "id, name, status, rrule, dtstart, config, publish_policy, next_run_at, "
    "last_run_at, max_runs_per_day, consecutive_failures, created_at"
)


def _parse_rrule(rrule_str: str, dtstart: datetime) -> rrule.rrule:
    """Parse an RRULE string; raises JobError on invalid input."""
    try:
        return rrule.rrulestr(rrule_str, dtstart=dtstart)
    except (ValueError, TypeError) as exc:
        raise JobError("INVALID_RRULE", f"invalid RRULE: {exc}", 422) from exc


def _next_after(rule: rrule.rrule, after: datetime) -> datetime:
    nxt = rule.after(after, inc=False)
    if nxt is None:
        raise JobError("RRULE_EXHAUSTED", "RRULE has no further occurrences", 422)
    return nxt if nxt.tzinfo else nxt.replace(tzinfo=UTC)


class PlanService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    # ---- CRUD ----

    async def create(
        self,
        user_id: uuid.UUID,
        user_type: str,
        name: str,
        rrule_str: str,
        dtstart: datetime | None = None,
        config: dict | None = None,
        publish_policy: str = "review",
        max_runs_per_day: int = MAX_RUNS_PER_DAY_DEFAULT,
    ) -> PlanView:
        if publish_policy not in _PUBLISH_POLICIES:
            raise JobError("INVALID_POLICY", f"publish_policy must be one of {_PUBLISH_POLICIES}", 422)
        cfg = {k: v for k, v in (config or {}).items() if k in _CONFIG_KEYS and v is not None}
        if not cfg.get("prompt"):
            raise JobError("MISSING_PROMPT", "config.prompt is required", 422)
        start = dtstart or datetime.now(UTC)
        if start.tzinfo is None:
            start = start.replace(tzinfo=UTC)
        rule = _parse_rrule(rrule_str, start)
        next_run = _next_after(rule, datetime.now(UTC) - timedelta(seconds=1))

        count = (
            await self._session.execute(
                text("SELECT count(*) FROM ai_studio.automation_plans WHERE user_id = :uid"),
                {"uid": user_id},
            )
        ).scalar() or 0
        if count >= MAX_PLANS_PER_USER:
            raise JobError("PLAN_LIMIT", f"max {MAX_PLANS_PER_USER} plans per user", 429)

        row = (
            (
                await self._session.execute(
                    text(
                        f"""
                    INSERT INTO ai_studio.automation_plans
                        (user_id, user_type, name, rrule, dtstart, config,
                         publish_policy, next_run_at, max_runs_per_day)
                    VALUES (:uid, :utype, :name, :rrule, :dtstart, CAST(:cfg AS jsonb),
                            :policy, :next_run, :max_runs)
                    RETURNING {_COLS}
                    """
                    ),
                    {
                        "uid": user_id, "utype": user_type, "name": name,
                        "rrule": rrule_str, "dtstart": start,
                        "cfg": json.dumps(cfg), "policy": publish_policy,
                        "next_run": next_run, "max_runs": max_runs_per_day,
                    },
                )
            )
            .mappings()
            .one()
        )
        await self._session.commit()
        return _row_to_view(row)

    async def list_plans(self, user_id: uuid.UUID) -> list[PlanView]:
        rows = (
            (
                await self._session.execute(
                    text(
                        f"""
                    SELECT {_COLS} FROM ai_studio.automation_plans
                    WHERE user_id = :uid ORDER BY created_at DESC
                    """
                    ),
                    {"uid": user_id},
                )
            )
            .mappings()
            .all()
        )
        return [_row_to_view(r) for r in rows]

    async def get(self, user_id: uuid.UUID, plan_id: uuid.UUID) -> PlanView:
        row = (
            (
                await self._session.execute(
                    text(
                        f"""
                    SELECT {_COLS} FROM ai_studio.automation_plans
                    WHERE id = :id AND user_id = :uid
                    """
                    ),
                    {"id": plan_id, "uid": user_id},
                )
            )
            .mappings()
            .first()
        )
        if not row:
            raise JobError("PLAN_NOT_FOUND", "plan not found", 404)
        return _row_to_view(row)

    async def update(
        self, user_id: uuid.UUID, plan_id: uuid.UUID, **fields
    ) -> PlanView:
        allowed = {"name", "rrule", "dtstart", "config", "publish_policy",
                   "max_runs_per_day", "status"}
        sets, params = [], {"id": plan_id, "uid": user_id}
        for k, v in fields.items():
            if k in allowed and v is not None:
                if k == "status" and v not in _PLAN_STATUSES:
                    raise JobError("INVALID_STATUS", f"status must be one of {_PLAN_STATUSES}", 422)
                if k == "publish_policy" and v not in _PUBLISH_POLICIES:
                    raise JobError("INVALID_POLICY", f"publish_policy must be one of {_PUBLISH_POLICIES}", 422)
                if k == "config":
                    v = json.dumps({kk: vv for kk, vv in v.items() if kk in _CONFIG_KEYS and vv is not None})
                    sets.append("config = CAST(:config AS jsonb)")
                else:
                    sets.append(f"{k} = :{k}")
                params[k] = v
        if not sets:
            raise JobError("NOTHING_TO_UPDATE", "no valid fields", 422)
        sets.append("updated_at = now()")
        # Recompute next_run_at when rrule/dtstart/status changes.
        if "rrule" in params or "dtstart" in params or "status" in params:
            row = (
                (
                    await self._session.execute(
                        text(
                            f"""
                        UPDATE ai_studio.automation_plans SET {", ".join(sets)}
                        WHERE id = :id AND user_id = :uid
                        RETURNING {_COLS}
                        """
                        ),
                        params,
                    )
                )
                .mappings()
                .first()
            )
            if not row:
                raise JobError("PLAN_NOT_FOUND", "plan not found", 404)
            view = _row_to_view(row)
            # Recompute next occurrence from the (possibly new) rule.
            rule = _parse_rrule(view.rrule, view.dtstart)
            nxt = _next_after(rule, datetime.now(UTC) - timedelta(seconds=1))
            await self._session.execute(
                text(
                    "UPDATE ai_studio.automation_plans SET next_run_at = :n, "
                    "consecutive_failures = 0, updated_at = now() WHERE id = :id"
                ),
                {"n": nxt, "id": plan_id},
            )
        else:
            row = (
                (
                    await self._session.execute(
                        text(
                            f"""
                        UPDATE ai_studio.automation_plans SET {", ".join(sets)}
                        WHERE id = :id AND user_id = :uid
                        RETURNING {_COLS}
                        """
                        ),
                        params,
                    )
                )
                .mappings()
                .first()
            )
            if not row:
                raise JobError("PLAN_NOT_FOUND", "plan not found", 404)
        await self._session.commit()
        return await self.get(user_id, plan_id)

    async def delete(self, user_id: uuid.UUID, plan_id: uuid.UUID) -> None:
        result = await self._session.execute(
            text("DELETE FROM ai_studio.automation_plans WHERE id = :id AND user_id = :uid"),
            {"id": plan_id, "uid": user_id},
        )
        await self._session.commit()
        if result.rowcount == 0:
            raise JobError("PLAN_NOT_FOUND", "plan not found", 404)

    async def list_runs(self, user_id: uuid.UUID, plan_id: uuid.UUID, limit: int = 50) -> list[dict]:
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                    SELECT r.id, r.plan_id, r.status, r.job_id, r.post_id,
                           r.scheduled_at, r.attempt, r.error, r.created_at, r.finished_at
                    FROM ai_studio.automation_runs r
                    JOIN ai_studio.automation_plans p ON p.id = r.plan_id
                    WHERE r.plan_id = :pid AND p.user_id = :uid
                    ORDER BY r.created_at DESC LIMIT :lim
                    """
                    ),
                    {"pid": plan_id, "uid": user_id, "lim": min(limit, 200)},
                )
            )
            .mappings()
            .all()
        )
        return [dict(r) for r in rows]

    # ---- worker side ----

    async def claim_due(self, limit: int = 5) -> list[dict]:
        """Claim due active plans atomically; advance next_run_at via RRULE."""
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                    WITH due AS (
                        SELECT id, next_run_at AS due_at, rrule, dtstart
                        FROM ai_studio.automation_plans
                        WHERE status = 'active' AND next_run_at <= now()
                        ORDER BY next_run_at
                        LIMIT :lim
                        FOR UPDATE SKIP LOCKED
                    )
                    UPDATE ai_studio.automation_plans p
                    SET last_run_at = now(), updated_at = now()
                    FROM due
                    WHERE p.id = due.id
                    RETURNING p.id, p.user_id, p.user_type, p.name, p.config,
                              p.publish_policy, p.max_runs_per_day,
                              due.due_at AS scheduled_for
                    """
                    ),
                    {"lim": limit},
                )
            )
            .mappings()
            .all()
        )
        await self._session.commit()
        claimed = [dict(r) for r in rows]
        # Advance next_run_at per plan using its RRULE (done post-claim so the
        # claim itself stays a single statement).
        for plan in claimed:
            full = (
                await self._session.execute(
                    text(
                        "SELECT rrule, dtstart, next_run_at FROM ai_studio.automation_plans WHERE id = :id"
                    ),
                    {"id": plan["id"]},
                )
            ).mappings().first()
            if not full:
                continue
            try:
                rule = _parse_rrule(full["rrule"], full["dtstart"])
                nxt = _next_after(rule, datetime.now(UTC))
            except JobError:
                nxt = datetime.now(UTC) + timedelta(days=1)  # back off a day on bad rule
            await self._session.execute(
                text("UPDATE ai_studio.automation_plans SET next_run_at = :n WHERE id = :id"),
                {"n": nxt, "id": plan["id"]},
            )
        await self._session.commit()
        return claimed

    async def _runs_today(self, plan_id: uuid.UUID) -> int:
        return (
            await self._session.execute(
                text(
                    """
                    SELECT count(*) FROM ai_studio.automation_runs
                    WHERE plan_id = :pid AND created_at >= date_trunc('day', now())
                    """
                ),
                {"pid": plan_id},
            )
        ).scalar() or 0

    async def run_due(self) -> int:
        """Enqueue generation jobs for due plans; returns count started."""
        due = await self.claim_due()
        jobs = JobService(self._session)
        started = 0
        for plan in due:
            try:
                # Daily cap per plan.
                if await self._runs_today(plan["id"]) >= plan["max_runs_per_day"]:
                    logger.info("plan daily cap reached", plan_id=str(plan["id"]))
                    continue
                cfg = plan["config"]
                if isinstance(cfg, str):
                    cfg = json.loads(cfg)
                run_id = uuid.uuid4()
                await self._session.execute(
                    text(
                        """
                        INSERT INTO ai_studio.automation_runs
                            (id, plan_id, user_id, status, scheduled_at)
                        VALUES (:id, :pid, :uid, 'running', :sched)
                        """
                    ),
                    {"id": run_id, "pid": plan["id"], "uid": plan["user_id"],
                     "sched": plan.get("scheduled_for")},
                )
                job = await jobs.enqueue(
                    plan["user_id"],
                    cfg["prompt"],
                    cfg.get("role", "primary"),
                    max_tokens=cfg.get("max_tokens"),
                    temperature=cfg.get("temperature", 0.7),
                    user_type=plan["user_type"],
                    title=cfg.get("title") or f"[plan] {plan['name']}",
                    image_mode=cfg.get("image_mode"),
                    image_prompt=cfg.get("image_prompt"),
                )
                await self._session.execute(
                    text(
                        "UPDATE ai_studio.automation_runs SET job_id = :jid, status = 'queued' WHERE id = :id"
                    ),
                    {"jid": job.id, "id": run_id},
                )
                await jobs.emit_event(job.id, "ai.automation.started", {
                    "planId": str(plan["id"]), "runId": str(run_id),
                    "planName": plan["name"],
                })
                await self._session.execute(
                    text(
                        "UPDATE ai_studio.automation_plans SET consecutive_failures = 0, updated_at = now() WHERE id = :id"
                    ),
                    {"id": plan["id"]},
                )
                started += 1
            except UsageLimitExceeded:
                await self._session.execute(
                    text(
                        """
                        INSERT INTO ai_studio.automation_runs (plan_id, user_id, status, error)
                        VALUES (:pid, :uid, 'skipped', 'usage_limit')
                        """
                    ),
                    {"pid": plan["id"], "uid": plan["user_id"]},
                )
                continue
            except Exception as exc:
                logger.exception("plan run failed", plan_id=str(plan["id"]))
                await self._session.execute(
                    text(
                        """
                        INSERT INTO ai_studio.automation_runs (plan_id, user_id, status, error)
                        VALUES (:pid, :uid, 'failed', :err)
                        """
                    ),
                    {"pid": plan["id"], "uid": plan["user_id"], "err": str(exc)[:1000]},
                )
                await self._session.execute(
                    text(
                        """
                        UPDATE ai_studio.automation_plans
                        SET consecutive_failures = consecutive_failures + 1,
                            status = CASE WHEN consecutive_failures + 1 >= :maxf THEN 'paused' ELSE status END,
                            updated_at = now()
                        WHERE id = :id
                        """
                    ),
                    {"id": plan["id"], "maxf": MAX_CONSECUTIVE_FAILURES},
                )
        await self._session.commit()
        return started

    async def reconcile_runs(self) -> int:
        """Sync run status with job status; apply publish_policy=schedule."""
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                        SELECT r.id AS run_id, r.job_id, r.plan_id, r.user_id,
                               p.publish_policy, p.next_run_at AS plan_next_run
                        FROM ai_studio.automation_runs r
                        JOIN ai_studio.automation_plans p ON p.id = r.plan_id
                        WHERE r.status IN ('queued', 'running') AND r.job_id IS NOT NULL
                        LIMIT 100
                        """
                    )
                )
            )
            .mappings()
            .all()
        )
        if not rows:
            return 0
        synced = 0
        for r in rows:
            job = (
                await self._session.execute(
                    text(
                        "SELECT status, blog_post_id, error_message FROM ai_studio.generation_jobs WHERE id = :id"
                    ),
                    {"id": r["job_id"]},
                )
            ).mappings().first()
            if not job:
                continue
            if job["status"] == "completed":
                post_id = job["blog_post_id"]
                scheduled_at = None
                if r["publish_policy"] == "schedule" and post_id:
                    scheduled_at = await self._schedule_post(r["user_id"], post_id, r["plan_next_run"])
                await self._session.execute(
                    text(
                        """
                        UPDATE ai_studio.automation_runs
                        SET status = 'completed', post_id = :pid, scheduled_at = :sat,
                            finished_at = now()
                        WHERE id = :id
                        """
                    ),
                    {"id": r["run_id"], "pid": post_id, "sat": scheduled_at},
                )
                await self._emit_on_job(r["job_id"], "ai.automation.completed",
                                        {"planId": str(r["plan_id"]), "runId": str(r["run_id"])})
                synced += 1
            elif job["status"] in ("failed", "cancelled"):
                await self._session.execute(
                    text(
                        """
                        UPDATE ai_studio.automation_runs
                        SET status = 'failed', error = :err, finished_at = now()
                        WHERE id = :id
                        """
                    ),
                    {"id": r["run_id"], "err": (job["error_message"] or job["status"])[:1000]},
                )
                await self._session.execute(
                    text(
                        "UPDATE ai_studio.automation_plans SET consecutive_failures = consecutive_failures + 1, "
                        "status = CASE WHEN consecutive_failures + 1 >= :maxf THEN 'paused' ELSE status END, "
                        "updated_at = now() WHERE id = :id"
                    ),
                    {"id": r["plan_id"], "maxf": MAX_CONSECUTIVE_FAILURES},
                )
                await self._emit_on_job(r["job_id"], "ai.automation.failed",
                                        {"planId": str(r["plan_id"]), "runId": str(r["run_id"]),
                                         "error": job["error_message"]})
                synced += 1
        await self._session.commit()
        return synced

    async def _schedule_post(self, user_id: uuid.UUID, post_id, scheduled_for) -> datetime | None:
        """publish_policy=schedule → ask Blog to schedule the draft. Blog enforces policy."""
        from app.infrastructure.blog_client import get_blog_client

        when = scheduled_for or datetime.now(UTC) + timedelta(hours=1)
        try:
            await get_blog_client().schedule_post(str(post_id), when)
            return when
        except Exception as exc:  # noqa: BLE001 — scheduling failure shouldn't fail the run
            logger.warning("auto-schedule failed", post_id=str(post_id), error=str(exc))
            return None

    async def _emit_on_job(self, job_id, event_type: str, data: dict) -> None:
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.ai_job_events (job_id, seq, event_type, data)
                SELECT :jid, COALESCE(MAX(seq), 0) + 1, :etype, CAST(:data AS jsonb)
                FROM ai_studio.ai_job_events WHERE job_id = :jid
                """
            ),
            {"jid": job_id, "etype": event_type, "data": json.dumps(data)},
        )
