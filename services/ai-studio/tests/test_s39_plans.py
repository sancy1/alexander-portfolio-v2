"""S39 tests: automation plans — RRULE, validation, worker logic."""
from __future__ import annotations

import os
import uuid
from datetime import UTC, datetime, timedelta
from unittest.mock import AsyncMock, MagicMock

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.application.job_service import JobError  # noqa: E402
from app.application.plan_service import (  # noqa: E402
    MAX_CONSECUTIVE_FAILURES,
    PlanService,
    _next_after,
    _parse_rrule,
)


def _session(scalar=None, first=None, rows=None):
    session = AsyncMock()
    result = MagicMock()
    result.scalar.return_value = scalar
    result.mappings.return_value.first.return_value = first
    result.mappings.return_value.all.return_value = rows or []
    result.first.return_value = first
    result.rowcount = 1
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


# ---- RRULE helpers ----


def test_parse_valid_rrule():
    start = datetime(2026, 1, 1, 9, 0, tzinfo=UTC)
    rule = _parse_rrule("FREQ=DAILY;BYHOUR=9;BYMINUTE=0", start)
    assert rule is not None


def test_parse_invalid_rrule():
    with pytest.raises(JobError) as exc:
        _parse_rrule("NOT_A_RULE", datetime.now(UTC))
    assert exc.value.code == "INVALID_RRULE"


def test_next_after_daily():
    start = datetime(2026, 1, 1, 9, 0, tzinfo=UTC)
    rule = _parse_rrule("FREQ=DAILY", start)
    nxt = _next_after(rule, datetime(2026, 1, 5, 10, 0, tzinfo=UTC))
    assert nxt == datetime(2026, 1, 6, 9, 0, tzinfo=UTC)


def test_next_after_weekly():
    start = datetime(2026, 1, 5, 9, 0, tzinfo=UTC)  # Monday
    rule = _parse_rrule("FREQ=WEEKLY;BYDAY=MO", start)
    nxt = _next_after(rule, datetime(2026, 1, 5, 9, 0, tzinfo=UTC))
    assert nxt == datetime(2026, 1, 12, 9, 0, tzinfo=UTC)


# ---- service validation ----


@pytest.mark.asyncio
async def test_create_requires_prompt():
    svc = PlanService(_session(scalar=0))
    with pytest.raises(JobError) as exc:
        await svc.create(uuid.uuid4(), "user", "p", "FREQ=DAILY", config={})
    assert exc.value.code == "MISSING_PROMPT"


@pytest.mark.asyncio
async def test_create_invalid_policy():
    svc = PlanService(_session(scalar=0))
    with pytest.raises(JobError) as exc:
        await svc.create(
            uuid.uuid4(), "user", "p", "FREQ=DAILY",
            config={"prompt": "x"}, publish_policy="auto",
        )
    assert exc.value.code == "INVALID_POLICY"


@pytest.mark.asyncio
async def test_create_invalid_rrule():
    svc = PlanService(_session(scalar=0))
    with pytest.raises(JobError) as exc:
        await svc.create(
            uuid.uuid4(), "user", "p", "GARBAGE",
            config={"prompt": "x"},
        )
    assert exc.value.code == "INVALID_RRULE"


@pytest.mark.asyncio
async def test_create_plan_limit():
    svc = PlanService(_session(scalar=20))
    with pytest.raises(JobError) as exc:
        await svc.create(
            uuid.uuid4(), "user", "p", "FREQ=DAILY",
            config={"prompt": "x"},
        )
    assert exc.value.code == "PLAN_LIMIT"


@pytest.mark.asyncio
async def test_create_success():
    row = {
        "id": uuid.uuid4(), "name": "daily", "status": "active",
        "rrule": "FREQ=DAILY", "dtstart": datetime.now(UTC),
        "config": {"prompt": "write"}, "publish_policy": "review",
        "next_run_at": datetime.now(UTC) + timedelta(hours=1),
        "last_run_at": None, "max_runs_per_day": 10,
        "consecutive_failures": 0, "created_at": datetime.now(UTC),
    }
    session = _session()
    session.execute = AsyncMock(
        side_effect=[
            MagicMock(scalar=MagicMock(return_value=0)),          # count
            MagicMock(mappings=MagicMock(return_value=MagicMock(one=MagicMock(return_value=row)))),  # insert
        ]
    )
    svc = PlanService(session)
    view = await svc.create(
        uuid.uuid4(), "user", "daily", "FREQ=DAILY", config={"prompt": "write"}
    )
    assert view.name == "daily"
    assert view.publish_policy == "review"
    session.commit.assert_awaited()


@pytest.mark.asyncio
async def test_update_rejects_bad_status():
    svc = PlanService(_session())
    with pytest.raises(JobError) as exc:
        await svc.update(uuid.uuid4(), uuid.uuid4(), status="bogus")
    assert exc.value.code == "INVALID_STATUS"


@pytest.mark.asyncio
async def test_get_not_found():
    svc = PlanService(_session(first=None))
    with pytest.raises(JobError) as exc:
        await svc.get(uuid.uuid4(), uuid.uuid4())
    assert exc.value.code == "PLAN_NOT_FOUND"


# ---- worker ----


@pytest.mark.asyncio
async def test_claim_due_returns_empty():
    svc = PlanService(_session(rows=[]))
    assert await svc.claim_due() == []


@pytest.mark.asyncio
async def test_runs_today_counts():
    svc = PlanService(_session(scalar=3))
    assert await svc._runs_today(uuid.uuid4()) == 3


def test_max_failures_constant():
    assert MAX_CONSECUTIVE_FAILURES == 5
