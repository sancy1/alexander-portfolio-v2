"""S41 tests: automation release gate — failure/recovery/cost-runaway."""

from __future__ import annotations

import os
import uuid
from datetime import UTC, datetime, timedelta
from types import SimpleNamespace
from unittest.mock import AsyncMock, MagicMock, patch

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.application.job_service import JobError
from app.application.plan_service import (
    PlanService,
    _next_after,
    _parse_rrule,
)
from app.application.usage_service import UsageLimitExceeded


def _session():
    session = AsyncMock()
    session.execute = AsyncMock(return_value=MagicMock())
    session.commit = AsyncMock()
    return session


def _plan(**over):
    base = {
        "id": uuid.uuid4(),
        "user_id": uuid.uuid4(),
        "user_type": "user",
        "name": "daily-post",
        "config": {"prompt": "write about X"},
        "publish_policy": "review",
        "max_runs_per_day": 10,
        "scheduled_for": None,
    }
    base.update(over)
    return base


# ---- runaway loop / cost controls ----


@pytest.mark.asyncio
async def test_daily_cap_blocks_runaway():
    """max_runs_per_day reached → no job enqueued (cost-runaway guard)."""
    svc = PlanService(_session())
    with (
        patch.object(svc, "claim_due", AsyncMock(return_value=[_plan(max_runs_per_day=1)])),
        patch.object(svc, "_runs_today", AsyncMock(return_value=1)),
        patch("app.application.plan_service.JobService") as JS,
    ):
        started = await svc.run_due()
    assert started == 0
    JS.return_value.enqueue.assert_not_called()


@pytest.mark.asyncio
async def test_usage_limit_skips_run_not_plan():
    """User out of allowance → run recorded 'skipped', plan stays active."""
    svc = PlanService(_session())
    with (
        patch.object(svc, "claim_due", AsyncMock(return_value=[_plan()])),
        patch.object(svc, "_runs_today", AsyncMock(return_value=0)),
        patch("app.application.plan_service.JobService") as JS,
    ):
        JS.return_value.enqueue = AsyncMock(side_effect=UsageLimitExceeded("DAILY_JOBS", "limit"))
        started = await svc.run_due()
    assert started == 0
    # skipped-run INSERT happened
    assert svc._session.execute.await_count >= 1


@pytest.mark.asyncio
async def test_successful_run_enqueues_job_and_events():
    svc = PlanService(_session())
    job = SimpleNamespace(id=uuid.uuid4())
    with (
        patch.object(svc, "claim_due", AsyncMock(return_value=[_plan()])),
        patch.object(svc, "_runs_today", AsyncMock(return_value=0)),
        patch("app.application.plan_service.JobService") as JS,
    ):
        JS.return_value.enqueue = AsyncMock(return_value=job)
        JS.return_value.emit_event = AsyncMock()
        started = await svc.run_due()
    assert started == 1
    JS.return_value.enqueue.assert_awaited_once()
    JS.return_value.emit_event.assert_awaited_once()
    args = JS.return_value.emit_event.await_args
    assert args.args[1] == "ai.automation.started"


@pytest.mark.asyncio
async def test_provider_outage_marks_run_failed_and_counts():
    """Job enqueue raises → run 'failed', consecutive_failures++."""
    svc = PlanService(_session())
    with (
        patch.object(svc, "claim_due", AsyncMock(return_value=[_plan()])),
        patch.object(svc, "_runs_today", AsyncMock(return_value=0)),
        patch("app.application.plan_service.JobService") as JS,
    ):
        JS.return_value.enqueue = AsyncMock(side_effect=RuntimeError("provider down"))
        started = await svc.run_due()
    assert started == 0
    # failed-run INSERT + plan failure UPDATE both executed
    assert svc._session.execute.await_count >= 2


@pytest.mark.asyncio
async def test_auto_pause_after_max_failures():
    """consecutive_failures >= MAX → plan status flips to 'paused' in SQL."""
    svc = PlanService(_session())
    with (
        patch.object(svc, "claim_due", AsyncMock(return_value=[_plan()])),
        patch.object(svc, "_runs_today", AsyncMock(return_value=0)),
        patch("app.application.plan_service.JobService") as JS,
    ):
        JS.return_value.enqueue = AsyncMock(side_effect=RuntimeError("boom"))
        await svc.run_due()
    # Find the UPDATE ... consecutive_failures statement
    calls = [str(c.args[0]) for c in svc._session.execute.await_args_list]
    assert any("consecutive_failures" in c and "paused" in c for c in calls)


# ---- reconcile: job failure propagates to run + plan ----


@pytest.mark.asyncio
async def test_reconcile_marks_failed_job():
    run_row = {
        "run_id": uuid.uuid4(),
        "job_id": uuid.uuid4(),
        "plan_id": uuid.uuid4(),
        "user_id": uuid.uuid4(),
        "publish_policy": "review",
        "plan_next_run": None,
    }
    job_row = {"status": "failed", "blog_post_id": None, "error_message": "provider timeout"}

    runs_result = MagicMock()
    runs_result.mappings.return_value.all.return_value = [run_row]
    job_result = MagicMock()
    job_result.mappings.return_value.first.return_value = job_row

    session = AsyncMock()
    session.execute = AsyncMock(
        side_effect=[runs_result, job_result, MagicMock(), MagicMock(), MagicMock()]
    )
    session.commit = AsyncMock()

    svc = PlanService(session)
    synced = await svc.reconcile_runs()
    assert synced == 1
    calls = [str(c.args[0]) for c in session.execute.await_args_list]
    assert any("status = 'failed'" in c for c in calls)
    assert any("consecutive_failures" in c for c in calls)


@pytest.mark.asyncio
async def test_reconcile_completed_with_schedule_policy():
    """publish_policy=schedule → blog schedule_post called with plan next_run."""
    run_row = {
        "run_id": uuid.uuid4(),
        "job_id": uuid.uuid4(),
        "plan_id": uuid.uuid4(),
        "user_id": uuid.uuid4(),
        "publish_policy": "schedule",
        "plan_next_run": datetime.now(UTC) + timedelta(hours=2),
    }
    post_id = uuid.uuid4()
    job_row = {"status": "completed", "blog_post_id": post_id, "error_message": None}

    runs_result = MagicMock()
    runs_result.mappings.return_value.all.return_value = [run_row]
    job_result = MagicMock()
    job_result.mappings.return_value.first.return_value = job_row

    session = AsyncMock()
    session.execute = AsyncMock(side_effect=[runs_result, job_result, MagicMock(), MagicMock()])
    session.commit = AsyncMock()

    svc = PlanService(session)
    with patch(
        "app.infrastructure.blog_client.BlogClient.schedule_post",
        new=AsyncMock(return_value={"status": "scheduled"}),
    ) as sched:
        synced = await svc.reconcile_runs()
    assert synced == 1
    sched.assert_awaited_once()
    assert str(post_id) == sched.await_args.args[0]


# ---- RRULE edge cases ----


def test_rrule_exhausted_raises():
    start = datetime(2026, 1, 1, tzinfo=UTC)
    rule = _parse_rrule("FREQ=DAILY;COUNT=1", start)
    with pytest.raises(JobError) as exc:
        _next_after(rule, datetime(2027, 1, 1, tzinfo=UTC))
    assert exc.value.code == "RRULE_EXHAUSTED"


@pytest.mark.asyncio
async def test_claim_due_empty_is_safe():
    """Queue backlog empty → run_due returns 0 without error."""
    session = _session()
    result = MagicMock()
    result.mappings.return_value.all.return_value = []
    session.execute = AsyncMock(return_value=result)
    svc = PlanService(session)
    assert await svc.run_due() == 0
