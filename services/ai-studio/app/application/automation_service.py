"""Automation schedule service (S19) — recurring generation jobs."""

from __future__ import annotations

import uuid
from dataclasses import dataclass
from datetime import UTC, datetime, timedelta

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.application.job_service import JobError, JobService
from app.application.usage_service import UsageLimitExceeded

MIN_INTERVAL_SECONDS = 300  # 5 min floor — abuse guard


@dataclass
class ScheduleView:
    id: uuid.UUID
    name: str
    kind: str
    prompt: str
    role: str
    interval_seconds: int
    enabled: bool
    title: str | None
    body_markdown: str | None
    excerpt: str | None
    last_run_at: datetime | None
    next_run_at: datetime
    created_at: datetime


def _row_to_view(r) -> ScheduleView:
    return ScheduleView(
        id=r["id"],
        name=r["name"],
        kind=r.get("kind", "ai"),
        prompt=r["prompt"],
        role=r["role"],
        interval_seconds=r["interval_seconds"],
        enabled=r["enabled"],
        title=r.get("title"),
        body_markdown=r.get("body_markdown"),
        excerpt=r.get("excerpt"),
        last_run_at=r["last_run_at"],
        next_run_at=r["next_run_at"],
        created_at=r["created_at"],
    )


_COLS = "id, name, kind, prompt, role, interval_seconds, enabled, title, body_markdown, excerpt, last_run_at, next_run_at, created_at"


class AutomationService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def create(
        self,
        user_id: uuid.UUID,
        user_type: str,
        name: str,
        prompt: str = "",
        role: str = "primary",
        interval_seconds: int = 86400,
        kind: str = "ai",
        title: str | None = None,
        body_markdown: str | None = None,
        excerpt: str | None = None,
    ) -> ScheduleView:
        if kind not in ("ai", "blog"):
            raise JobError("INVALID_KIND", "kind must be 'ai' or 'blog'", 422)
        if kind == "blog" and not (title and body_markdown):
            raise JobError("MISSING_CONTENT", "blog schedules require title and body_markdown", 422)
        if kind == "ai" and not prompt:
            raise JobError("MISSING_PROMPT", "ai schedules require a prompt", 422)
        if interval_seconds < MIN_INTERVAL_SECONDS:
            raise JobError(
                "INTERVAL_TOO_SMALL", f"interval must be >= {MIN_INTERVAL_SECONDS}s", 422
            )
        now = datetime.now(UTC)
        row = (
            (
                await self._session.execute(
                    text(
                        f"""
                    INSERT INTO ai_studio.automation_schedules
                        (user_id, user_type, name, kind, prompt, role, interval_seconds,
                         title, body_markdown, excerpt, next_run_at)
                    VALUES (:uid, :utype, :name, :kind, :prompt, :role, :interval,
                            :title, :body, :excerpt, :next)
                    RETURNING {_COLS}
                    """
                    ),
                    {
                        "uid": user_id,
                        "utype": user_type,
                        "name": name,
                        "kind": kind,
                        "prompt": prompt,
                        "role": role,
                        "interval": interval_seconds,
                        "title": title,
                        "body": body_markdown,
                        "excerpt": excerpt,
                        "next": now + timedelta(seconds=interval_seconds),
                    },
                )
            )
            .mappings()
            .one()
        )
        await self._session.commit()
        return _row_to_view(row)

    async def list_schedules(self, user_id: uuid.UUID) -> list[ScheduleView]:
        rows = (
            (
                await self._session.execute(
                    text(
                        f"""
                    SELECT {_COLS} FROM ai_studio.automation_schedules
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

    async def update(self, user_id: uuid.UUID, schedule_id: uuid.UUID, **fields) -> ScheduleView:
        allowed = {
            "name",
            "prompt",
            "role",
            "interval_seconds",
            "enabled",
            "title",
            "body_markdown",
            "excerpt",
        }
        sets, params = [], {"id": schedule_id, "uid": user_id}
        for k, v in fields.items():
            if k in allowed and v is not None:
                if k == "interval_seconds" and v < MIN_INTERVAL_SECONDS:
                    raise JobError(
                        "INTERVAL_TOO_SMALL", f"interval must be >= {MIN_INTERVAL_SECONDS}s", 422
                    )
                sets.append(f"{k} = :{k}")
                params[k] = v
        if not sets:
            raise JobError("NOTHING_TO_UPDATE", "no valid fields", 422)
        sets.append("updated_at = now()")
        row = (
            (
                await self._session.execute(
                    text(
                        f"""
                    UPDATE ai_studio.automation_schedules SET {", ".join(sets)}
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
            raise JobError("SCHEDULE_NOT_FOUND", "schedule not found", 404)
        await self._session.commit()
        return _row_to_view(row)

    async def delete(self, user_id: uuid.UUID, schedule_id: uuid.UUID) -> None:
        result = await self._session.execute(
            text("DELETE FROM ai_studio.automation_schedules WHERE id = :id AND user_id = :uid"),
            {"id": schedule_id, "uid": user_id},
        )
        await self._session.commit()
        if result.rowcount == 0:
            raise JobError("SCHEDULE_NOT_FOUND", "schedule not found", 404)

    # ---- worker side ----

    async def claim_due(self, limit: int = 5) -> list[dict]:
        """Claim due schedules atomically; advance next_run_at."""
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                    WITH due AS (
                        SELECT id, next_run_at AS due_at FROM ai_studio.automation_schedules
                        WHERE enabled AND next_run_at <= now()
                        ORDER BY next_run_at
                        LIMIT :lim
                        FOR UPDATE SKIP LOCKED
                    )
                    UPDATE ai_studio.automation_schedules s
                    SET last_run_at = now(),
                        next_run_at = now() + (s.interval_seconds || ' seconds')::interval,
                        updated_at = now()
                    FROM due
                    WHERE s.id = due.id
                    RETURNING s.id, s.user_id, s.user_type, s.name, s.kind, s.prompt, s.role,
                              s.interval_seconds, s.title, s.body_markdown, s.excerpt,
                              due.due_at AS next_run_at
                    """
                    ),
                    {"lim": limit},
                )
            )
            .mappings()
            .all()
        )
        await self._session.commit()
        return [dict(r) for r in rows]

    async def run_due(self) -> int:
        """Enqueue jobs for all due schedules; returns count enqueued."""
        due = await self.claim_due()
        jobs = JobService(self._session)
        enqueued = 0
        for sched in due:
            try:
                if sched.get("kind") == "blog":
                    await self._publish_scheduled_post(sched)
                    enqueued += 1
                    continue
                await jobs.enqueue(
                    sched["user_id"],
                    sched["prompt"],
                    sched["role"],
                    user_type=sched["user_type"],
                    title=f"[auto] {sched['name']}",
                )
                enqueued += 1
            except UsageLimitExceeded:
                # User out of allowance — skip this run, schedule stays advanced
                continue
        return enqueued

    async def _publish_scheduled_post(self, sched: dict) -> None:
        """Hands-free path: create a Blog post scheduled at next_run_at (one-shot)."""
        from app.infrastructure.blog_client import get_blog_client

        # next_run_at was already advanced by claim_due — the *original* run time
        # is last_run_at (set to now() at claim). Use it as the publish time.
        publish_at = sched.get("next_run_at") or sched.get("last_run_at")
        payload = {
            "job_id": str(uuid.uuid4()),  # unique per run; blog idempotency n/a here
            "user_id": str(sched["user_id"]),
            "origin": "manual",
            "scheduled_at": publish_at.isoformat() if publish_at else None,
            "result": {
                "title": sched["title"],
                "body_markdown": sched["body_markdown"],
                "excerpt": sched.get("excerpt"),
            },
        }
        await get_blog_client().create_draft(payload)
        # One-shot: disable after successful scheduling
        await self._session.execute(
            text(
                "UPDATE ai_studio.automation_schedules SET enabled = false, updated_at = now() WHERE id = :id"
            ),
            {"id": sched["id"]},
        )
        await self._session.commit()
