"""S15 tests: job enqueue/cancel/claim/execute paths (mocked session)."""
from __future__ import annotations

import os
import uuid
from datetime import datetime
from unittest.mock import AsyncMock, MagicMock, patch

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"
os.environ["FREE_DAILY_JOBS"] = "50"

from app.application.job_service import JobError, JobService  # noqa: E402
from app.application.usage_service import UsageLimitExceeded  # noqa: E402


def _session(returning_row=None):
    session = AsyncMock()
    result = MagicMock()
    result.mappings.return_value.one.return_value = returning_row
    result.mappings.return_value.first.return_value = returning_row
    result.mappings.return_value.all.return_value = []
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


def _job_row(**over):
    base = {
        "id": uuid.uuid4(), "status": "queued", "prompt": "write a post",
        "role": "primary", "result_text": None, "error_code": None,
        "error_message": None, "provider": None, "model": None,
        "prompt_tokens": 0, "completion_tokens": 0,
        "created_at": datetime.now(), "finished_at": None,
    }
    base.update(over)
    return base


@pytest.mark.asyncio
async def test_enqueue_reserves_slot_and_inserts():
    svc = JobService(_session(_job_row()))
    with patch("app.application.job_service.UsageService") as MockUsage:
        MockUsage.return_value.reserve_job_slot = AsyncMock()
        MockUsage.return_value.check_allowance = AsyncMock()
        view = await svc.enqueue(uuid.uuid4(), "hello")
    assert view.status == "queued"
    MockUsage.return_value.reserve_job_slot.assert_awaited_once()


@pytest.mark.asyncio
async def test_enqueue_propagates_limit():
    svc = JobService(_session())
    with patch("app.application.job_service.UsageService") as MockUsage:
        MockUsage.return_value.reserve_job_slot = AsyncMock(
            side_effect=UsageLimitExceeded("DAILY_JOB_LIMIT", "limit"))
        with pytest.raises(UsageLimitExceeded):
            await svc.enqueue(uuid.uuid4(), "hello")


@pytest.mark.asyncio
async def test_get_not_found():
    svc = JobService(_session(None))
    with pytest.raises(JobError) as ei:
        await svc.get(uuid.uuid4(), uuid.uuid4())
    assert ei.value.status == 404


@pytest.mark.asyncio
async def test_cancel_only_queued():
    svc = JobService(_session(None))  # UPDATE ... WHERE status='queued' returns nothing
    with pytest.raises(JobError) as ei:
        await svc.cancel(uuid.uuid4(), uuid.uuid4())
    assert ei.value.status == 409


@pytest.mark.asyncio
async def test_claim_next_returns_none_when_empty():
    svc = JobService(_session(None))
    assert await svc.claim_next() is None


@pytest.mark.asyncio
async def test_execute_job_success_records_usage_and_outbox():
    session = _session()
    svc = JobService(session)
    job = {
        "id": uuid.uuid4(), "user_id": uuid.uuid4(), "prompt": "hi",
        "role": "primary", "max_tokens": None, "temperature": 0.7,
        "attempts": 1, "max_attempts": 3, "correlation_id": None,
    }

    fake_completion = MagicMock(prompt_tokens=10, completion_tokens=20, text="done")
    fake_entry = MagicMock(provider_name="fake", model_name="m", custom=False)

    with patch("app.application.job_service.ModelRouter") as MockRouter, \
         patch("app.application.job_service.UsageService") as MockUsage, \
         patch("app.application.job_service.CustomProviderService"):
        MockRouter.return_value.generate = AsyncMock(return_value=(fake_completion, fake_entry))
        MockUsage.return_value.record_usage = AsyncMock()
        await svc.execute_job(job)

    MockUsage.return_value.record_usage.assert_awaited_once()
    # finish + outbox emit = 2 more executes beyond router internals
    assert session.execute.await_count >= 2
