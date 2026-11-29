"""S18 tests: blog handoff payload, title derivation, reconciliation."""
from __future__ import annotations

import os
import uuid
from unittest.mock import AsyncMock, MagicMock, patch

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.application.job_service import JobService  # noqa: E402


def _session(first_row=None, all_rows=None):
    session = AsyncMock()
    result = MagicMock()
    result.first.return_value = first_row
    result.mappings.return_value.all.return_value = all_rows or []
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


def test_derive_title_explicit_wins():
    assert JobService._derive_title("prompt", "# Heading", "My Title") == "My Title"


def test_derive_title_from_markdown_heading():
    assert JobService._derive_title("p", "intro\n## Real Title\nbody") == "Real Title"


def test_derive_title_falls_back_to_prompt():
    assert JobService._derive_title("write about AI", "no headings") == "write about AI"


@pytest.mark.asyncio
async def test_handoff_success_stores_post_id():
    session = _session(first_row=(None, "write a post"))
    svc = JobService(session)
    job = {"id": uuid.uuid4(), "prompt": "write a post", "provider": "openai",
           "model": "gpt-4o"}
    fake_blog = AsyncMock()
    fake_blog.create_draft = AsyncMock(return_value={"post_id": "abc", "status": "draft"})
    with patch("app.infrastructure.blog_client.get_blog_client", return_value=fake_blog):
        await svc._hand_off_to_blog(job, uuid.uuid4(), "# Hello\nbody")
    payload = fake_blog.create_draft.await_args.args[0]
    assert payload["job_id"] == str(job["id"])
    assert payload["origin"] == "ai_assisted"
    assert payload["result"]["title"] == "Hello"
    assert payload["result"]["body_markdown"] == "# Hello\nbody"
    # UPDATE + emit_event executes happened
    assert session.execute.await_count >= 2


@pytest.mark.asyncio
async def test_handoff_failure_marks_job_not_failed():
    session = _session(first_row=(None, "p"))
    svc = JobService(session)
    job = {"id": uuid.uuid4(), "prompt": "p", "provider": None, "model": None}
    fake_blog = AsyncMock()
    fake_blog.create_draft = AsyncMock(side_effect=Exception("blog down"))
    with patch("app.infrastructure.blog_client.get_blog_client", return_value=fake_blog):
        await svc._hand_off_to_blog(job, uuid.uuid4(), "text")  # must not raise
    # blog_status='handoff_failed' UPDATE + handoff_failed event
    assert session.execute.await_count >= 2


@pytest.mark.asyncio
async def test_reconcile_finds_orphaned_jobs():
    rows = [{"id": uuid.uuid4(), "user_id": uuid.uuid4(), "prompt": "p",
             "result_text": "done"}]
    svc = JobService(_session(all_rows=rows))
    with patch.object(JobService, "_hand_off_to_blog", new=AsyncMock()) as mock_handoff:
        n = await svc.reconcile_handoffs()
    assert n == 1
    mock_handoff.assert_awaited_once()
