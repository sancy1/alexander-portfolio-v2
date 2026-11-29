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
    prompt: str
    role: str
    interval_seconds: int
    enabled: bool
    last_run_at: datetime | None
    next_run_at: datetime
    created_at: datetime


def _row_to_view(r) -> ScheduleView:
    return ScheduleView(
        id=r["id"], name=r["name"], prompt=r["prompt"], role=r["role"],
        interval_seconds=r["interval_seconds"], enabled=r["enabled"],
        last_run_at=r["last_run_at"], next_run_at=r["next_run_at"],
        created_at=r["created_at"],
    )


_COLS = "id, name, prompt, role, interval_seconds, enabled, last_run_at, next_run_at, created_at"


class AutomationService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def create(self, user_id: uuid.UUID, user_type: str, name: str,
                     prompt: str, role: str = "primary",
                     interval_seconds: int = 86400) -> ScheduleView:
        if interval_seconds < MIN_INTERVAL_SECONDS:
            raise JobError("INTERVAL_TOO_SMALL",
                           f"interval must be >= {MIN_INTERVAL_SECONDS}s", 422)
        now = datetime.now(UTC)
        row = (
            await self._session.execute(
                text(
                    f"""
                    INSERT INTO ai_studio.automation_schedules
                        (user_id, user_type, name, prompt, role, interval_seconds, next_run_at)
                    VALUES (:uid, :utype, :name, :prompt, :role, :interval, :next)
                    RETURNING {_COLS}
                    """
                ),
                {
                    "uid": user_id, "utype": user_type, "name": name, "prompt": prompt,
                    "role": role, "interval": interval_seconds,
                    "next": now + timedelta(seconds=interval_seconds),
                },
            )
        ).mappings().one()
        await self._session.commit()
        return _row_to_view(row)

    async def list_schedules(self, user_id: uuid.UUID) -> list[ScheduleView]:
        rows = (
            await self._session.execute(
                text(
                    f"""
                    SELECT {_COLS} FROM ai_studio.automation_schedules
                    WHERE user_id = :uid ORDER BY created_at DESC
                    """
                ),
                {"uid": user_id},
            )
        ).mappings().all()
        return [_row_to_view(r) for r in rows]

    async def update(self, user_id: uuid.UUID, schedule_id: uuid.UUID,
                     **fields) -> ScheduleView:
        allowed = {"name", "prompt", "role", "interval_seconds", "enabled"}
        sets, params = [], {"id": schedule_id, "uid": user_id}
        for k, v in fields.items():
            if k in allowed and v is not None:
                if k == "interval_seconds" and v < MIN_INTERVAL_SECONDS:
                    raise JobError("INTERVAL_TOO_SMALL",
                                   f"interval must be >= {MIN_INTERVAL_SECONDS}s", 422)
                sets.append(f"{k} = :{k}")
                params[k] = v
        if not sets:
            raise JobError("NOTHING_TO_UPDATE", "no valid fields", 422)
        sets.append("updated_at = now()")
        row = (
            await self._session.execute(
                text(
                    f"""
                    UPDATE ai_studio.automation_schedules SET {', '.join(sets)}
                    WHERE id = :id AND user_id = :uid
                    RETURNING {_COLS}
                    """
                ),
                params,
            )
        ).mappings().first()
        if not row:
            raise JobError("SCHEDULE_NOT_FOUND", "schedule not found", 404)
        await self._session.commit()
        return _row_to_view(row)

    async def delete(self, user_id: uuid.UUID, schedule_id: uuid.UUID) -> None:
        result = await self._session.execute(
            text(
                "DELETE FROM ai_studio.automation_schedules WHERE id = :id AND user_id = :uid"
            ),
            {"id": schedule_id, "uid": user_id},
        )
        await self._session.commit()
        if result.rowcount == 0:
            raise JobError("SCHEDULE_NOT_FOUND", "schedule not found", 404)

    # ---- worker side ----

    async def claim_due(self, limit: int = 5) -> list[dict]:
        """Claim due schedules atomically; advance next_run_at."""
        rows = (
            await self._session.execute(
                text(
                    """
                    UPDATE ai_studio.automation_schedules
                    SET last_run_at = now(),
                        next_run_at = now() + (interval_seconds || ' seconds')::interval,
                        updated_at = now()
                    WHERE id IN (
                        SELECT id FROM ai_studio.automation_schedules
                        WHERE enabled AND next_run_at <= now()
                        ORDER BY next_run_at
                        LIMIT :lim
                        FOR UPDATE SKIP LOCKED
                    )
                    RETURNING id, user_id, user_type, name, prompt, role, interval_seconds
                    """
                ),
                {"lim": limit},
            )
        ).mappings().all()
        await self._session.commit()
        return [dict(r) for r in rows]

    async def run_due(self) -> int:
        """Enqueue jobs for all due schedules; returns count enqueued."""
        due = await self.claim_due()
        jobs = JobService(self._session)
        enqueued = 0
        for sched in due:
            try:
                await jobs.enqueue(
                    sched["user_id"], sched["prompt"], sched["role"],
                    user_type=sched["user_type"],
                    title=f"[auto] {sched['name']}",
                )
                enqueued += 1
            except UsageLimitExceeded:
                # User out of allowance — skip this run, schedule stays advanced
                continue
        return enqueued
