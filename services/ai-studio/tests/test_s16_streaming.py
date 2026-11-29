"""S16 tests: job events, retry, SSE stream helpers."""
from __future__ import annotations

import os
import uuid
from datetime import datetime
from unittest.mock import AsyncMock, MagicMock

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.application.job_service import JobError, JobService  # noqa: E402


def _session(first_row=None, all_rows=None):
    session = AsyncMock()
    result = MagicMock()
    result.mappings.return_value.first.return_value = first_row
    result.mappings.return_value.one.return_value = first_row
    result.mappings.return_value.all.return_value = all_rows or []
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


def _job_row(status="failed"):
    return {
        "id": uuid.uuid4(), "status": status, "prompt": "p", "role": "primary",
        "result_text": None, "error_code": "X", "error_message": "e",
        "provider": None, "model": None, "prompt_tokens": 0,
        "completion_tokens": 0, "created_at": datetime.now(), "finished_at": None,
    }


@pytest.mark.asyncio
async def test_emit_event_inserts_with_seq():
    svc = JobService(_session())
    await svc.emit_event(uuid.uuid4(), "queued", {"role": "primary"})
    svc._session.execute.assert_awaited_once()


@pytest.mark.asyncio
async def test_get_events_maps_rows():
    rows = [
        {"seq": 1, "event_type": "queued", "data": {"role": "primary"},
         "created_at": datetime.now()},
        {"seq": 2, "event_type": "succeeded", "data": {}, "created_at": datetime.now()},
    ]
    svc = JobService(_session(all_rows=rows))
    events = await svc.get_events(uuid.uuid4())
    assert [e["seq"] for e in events] == [1, 2]
    assert events[0]["type"] == "queued"


@pytest.mark.asyncio
async def test_retry_requeues_failed_job():
    svc = JobService(_session(first_row=_job_row("queued")))
    view = await svc.retry(uuid.uuid4(), uuid.uuid4())
    assert view.status == "queued"


@pytest.mark.asyncio
async def test_retry_rejects_running_job():
    svc = JobService(_session(first_row=None))
    with pytest.raises(JobError) as ei:
        await svc.retry(uuid.uuid4(), uuid.uuid4())
    assert ei.value.status == 409


@pytest.mark.asyncio
async def test_claim_emits_running_event():
    job = {"id": uuid.uuid4(), "user_id": uuid.uuid4(), "user_type": "user",
           "prompt": "p", "role": "primary", "max_tokens": None,
           "temperature": 0.7, "attempts": 1, "max_attempts": 3,
           "correlation_id": None}
    svc = JobService(_session(first_row=job))
    claimed = await svc.claim_next()
    assert claimed is not None
    # claim UPDATE + emit_event INSERT = 2 executes
    assert svc._session.execute.await_count == 2
