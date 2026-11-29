"""S19 tests: automation schedules + SEO pass."""

from __future__ import annotations

import os
import uuid
from datetime import datetime
from unittest.mock import AsyncMock, MagicMock, patch

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.application.automation_service import AutomationService, MIN_INTERVAL_SECONDS  # noqa: E402
from app.application.job_service import JobError, JobService  # noqa: E402


def _session(first_row=None, all_rows=None, scalar=None):
    session = AsyncMock()
    result = MagicMock()
    result.first.return_value = first_row
    result.mappings.return_value.all.return_value = all_rows or []
    result.mappings.return_value.one.return_value = first_row
    result.scalar_one.return_value = scalar
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


def _sched_row(**kw):
    base = {
        "id": uuid.uuid4(),
        "name": "daily post",
        "prompt": "write about X",
        "role": "primary",
        "interval_seconds": 86400,
        "enabled": True,
        "last_run_at": None,
        "next_run_at": datetime.now(),
        "created_at": datetime.now(),
    }
    base.update(kw)
    return base


@pytest.mark.asyncio
async def test_create_schedule_rejects_tiny_interval():
    svc = AutomationService(_session())
    with pytest.raises(JobError) as ei:
        await svc.create(uuid.uuid4(), "user", "n", "p", interval_seconds=60)
    assert ei.value.status == 422


@pytest.mark.asyncio
async def test_create_schedule_ok():
    svc = AutomationService(_session(first_row=_sched_row()))
    v = await svc.create(uuid.uuid4(), "user", "daily", "write", interval_seconds=3600)
    assert v.name == "daily post"


@pytest.mark.asyncio
async def test_update_rejects_unknown_fields_only():
    svc = AutomationService(_session(first_row=None))
    with pytest.raises(JobError) as ei:
        await svc.update(uuid.uuid4(), uuid.uuid4(), bogus=1)
    assert ei.value.status == 422


@pytest.mark.asyncio
async def test_claim_due_returns_schedules():
    svc = AutomationService(_session(all_rows=[_sched_row()]))
    due = await svc.claim_due()
    assert len(due) == 1
    assert due[0]["prompt"] == "write about X"


@pytest.mark.asyncio
async def test_run_due_enqueues_jobs():
    sched = {
        "id": uuid.uuid4(),
        "user_id": uuid.uuid4(),
        "user_type": "user",
        "name": "n",
        "prompt": "p",
        "role": "primary",
        "interval_seconds": 3600,
    }
    session = _session(all_rows=[sched])
    svc = AutomationService(session)
    with patch.object(JobService, "enqueue", new=AsyncMock()) as mock_enq:
        n = await svc.run_due()
    assert n == 1
    mock_enq.assert_awaited_once()
    assert mock_enq.await_args.kwargs["title"] == "[auto] n"


@pytest.mark.asyncio
async def test_create_blog_schedule_requires_content():
    svc = AutomationService(_session())
    with pytest.raises(JobError) as ei:
        await svc.create(uuid.uuid4(), "user", "n", kind="blog")
    assert ei.value.code == "MISSING_CONTENT"


@pytest.mark.asyncio
async def test_create_ai_schedule_requires_prompt():
    svc = AutomationService(_session())
    with pytest.raises(JobError) as ei:
        await svc.create(uuid.uuid4(), "user", "n", prompt="")
    assert ei.value.code == "MISSING_PROMPT"


@pytest.mark.asyncio
async def test_run_due_blog_kind_publishes_scheduled_post():
    from datetime import UTC

    sched = {
        "id": uuid.uuid4(),
        "user_id": uuid.uuid4(),
        "user_type": "user",
        "name": "launch post",
        "kind": "blog",
        "prompt": "",
        "role": "primary",
        "interval_seconds": 3600,
        "title": "Hello",
        "body_markdown": "# Hi",
        "excerpt": "ex",
        "next_run_at": datetime.now(UTC),
    }
    session = _session(all_rows=[sched])
    svc = AutomationService(session)
    fake_blog = AsyncMock()
    fake_blog.create_draft = AsyncMock(return_value={"post_id": "p1", "status": "scheduled"})
    with patch("app.infrastructure.blog_client.get_blog_client", return_value=fake_blog):
        n = await svc.run_due()
    assert n == 1
    payload = fake_blog.create_draft.await_args.args[0]
    assert payload["origin"] == "manual"
    assert payload["scheduled_at"] is not None
    assert payload["result"]["title"] == "Hello"


@pytest.mark.asyncio
async def test_seo_pass_saves_artifact():
    session = _session(first_row=("Title", "prompt"))
    svc = JobService(session)
    job = {"id": uuid.uuid4(), "prompt": "p", "role": "primary", "user_type": "user"}
    fake_router = AsyncMock()
    fake_router.generate = AsyncMock(
        return_value=(
            MagicMock(text="Meta description: great post", prompt_tokens=1, completion_tokens=1),
            MagicMock(provider_name="fake", model_name="m"),
        )
    )
    with (
        patch(
            "app.application.prompt_service.PromptService.render",
            new=AsyncMock(return_value="rendered"),
        ),
        patch("app.application.model_router.ModelRouter", return_value=fake_router),
        patch("app.application.custom_provider_service.CustomProviderService"),
    ):
        seo = await svc._seo_pass(job, uuid.uuid4(), "# T\nbody")
    assert seo is not None
    assert "great post" in seo["text"]


@pytest.mark.asyncio
async def test_seo_pass_failure_returns_none():
    session = _session()
    svc = JobService(session)
    job = {"id": uuid.uuid4(), "prompt": "p", "role": "primary", "user_type": "user"}
    with patch(
        "app.application.prompt_service.PromptService.render",
        new=AsyncMock(side_effect=Exception("no prompt")),
    ):
        assert await svc._seo_pass(job, uuid.uuid4(), "text") is None
