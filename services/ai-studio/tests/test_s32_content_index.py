"""S32 tests: embeddings, content index, duplicate detection, blog outbox consumer."""

from __future__ import annotations

import json
import os
import uuid
from unittest.mock import AsyncMock, MagicMock, patch

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"
os.environ["EMBEDDING_PROVIDER"] = "fake"

from app.application.blog_index_service import BlogIndexService
from app.application.content_index_service import (
    ContentIndexService,
    _keywords,
    _ngrams,
)
from app.domain.providers.embeddings import FakeEmbeddingProvider


def _session(rows=None):
    session = AsyncMock()
    result = MagicMock()
    result.mappings.return_value.all.return_value = rows or []
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


# ---- embeddings ----


@pytest.mark.asyncio
async def test_fake_embedding_deterministic_and_normalized():
    p = FakeEmbeddingProvider(dimensions=64)
    v1 = (await p.embed(["hello world"]))[0]
    v2 = (await p.embed(["hello world"]))[0]
    assert v1 == v2
    norm = sum(x * x for x in v1) ** 0.5
    assert abs(norm - 1.0) < 1e-6


@pytest.mark.asyncio
async def test_fake_embedding_similar_texts_score_higher():
    p = FakeEmbeddingProvider(dimensions=256)
    a = (await p.embed(["python async programming guide"]))[0]
    b = (await p.embed(["python async programming tips"]))[0]
    c = (await p.embed(["cooking pasta carbonara recipe"]))[0]

    def cos(x, y):
        return sum(i * j for i, j in zip(x, y))

    assert cos(a, b) > cos(a, c)


# ---- text helpers ----


def test_ngrams_overlap():
    a = _ngrams("the quick brown fox jumps")
    b = _ngrams("the quick brown fox runs")
    assert a & b  # shared trigrams


def test_keywords_ignore_short_tokens():
    kws = _keywords("ai ml go rust python")
    assert "go" not in kws  # len <= 3 filtered
    assert "python" in kws


# ---- duplicate detection ----


@pytest.mark.asyncio
async def test_check_duplicates_flags_near_identical_post():
    session = _session(
        rows=[
            {
                "post_id": uuid.uuid4(),
                "title": "Getting started with async python",
                "excerpt": "",
                "body_text": "async python guide for beginners",
                "cosine": 0.95,
            }
        ]
    )
    svc = ContentIndexService(session, provider=FakeEmbeddingProvider(1536))
    report = await svc.check_duplicates(
        "Getting started with async python",
        "async python guide for beginners",
    )
    assert report.checked
    assert report.is_duplicate
    assert report.matches[0].cosine == pytest.approx(0.95)


@pytest.mark.asyncio
async def test_check_duplicates_no_match_below_threshold():
    session = _session(
        rows=[
            {
                "post_id": uuid.uuid4(),
                "title": "unrelated",
                "excerpt": "",
                "body_text": "",
                "cosine": 0.4,
            }
        ]
    )
    svc = ContentIndexService(session, provider=FakeEmbeddingProvider(1536))
    report = await svc.check_duplicates("completely different topic", "nothing shared here")
    assert report.checked
    assert not report.is_duplicate


@pytest.mark.asyncio
async def test_check_duplicates_empty_index_returns_clean():
    svc = ContentIndexService(_session(rows=[]), provider=FakeEmbeddingProvider(1536))
    report = await svc.check_duplicates("some title", "some body")
    assert report.checked
    assert not report.is_duplicate


@pytest.mark.asyncio
async def test_check_duplicates_empty_input_not_checked():
    svc = ContentIndexService(_session(), provider=FakeEmbeddingProvider(1536))
    report = await svc.check_duplicates("", "")
    assert not report.checked
    assert report.reason == "empty_input"


@pytest.mark.asyncio
async def test_record_job_check_writes_warning_and_event():
    session = _session()
    svc = ContentIndexService(session, provider=FakeEmbeddingProvider(1536))
    report = await svc.check_duplicates("t", "b")
    await svc.record_job_check(uuid.uuid4(), "pre_generation", report)
    # similarity SELECT + UPDATE generation_jobs + INSERT ai_job_events
    assert session.execute.await_count >= 3
    session.commit.assert_awaited()


# ---- blog outbox consumer ----


def _msg(event_type: str, post_id: uuid.UUID, **extra):
    payload = {"postId": str(post_id), "title": "T", **extra}
    return {
        "id": str(uuid.uuid4()),
        "eventType": event_type,
        "payload": json.dumps(payload),
    }


@pytest.mark.asyncio
async def test_poll_once_indexes_published_event_and_acks():
    post_id = uuid.uuid4()
    fake_client = AsyncMock()
    fake_client.get_outbox_pending = AsyncMock(return_value=[_msg("blog.post.published", post_id)])
    fake_client.get_content = AsyncMock(
        return_value={
            "title": "Hello",
            "excerpt": "ex",
            "body_markdown": "body text",
            "status": "published",
            "updated_at": "2026-11-29T10:00:00Z",
        }
    )
    fake_client.ack_outbox = AsyncMock()

    session = _session()
    with (
        patch("app.application.blog_index_service.get_blog_client", return_value=fake_client),
        patch(
            "app.application.content_index_service.get_embedding_provider",
            return_value=FakeEmbeddingProvider(1536),
        ),
    ):
        svc = BlogIndexService(session)
        n = await svc.poll_once()

    assert n == 1
    fake_client.get_content.assert_awaited_once_with(str(post_id))
    fake_client.ack_outbox.assert_awaited_once()
    # index_post ran its INSERT ... ON CONFLICT
    assert session.execute.await_count >= 1


@pytest.mark.asyncio
async def test_poll_once_removes_deleted_post():
    post_id = uuid.uuid4()
    fake_client = AsyncMock()
    fake_client.get_outbox_pending = AsyncMock(return_value=[_msg("blog.post.deleted", post_id)])
    fake_client.ack_outbox = AsyncMock()

    session = _session()
    with (
        patch("app.application.blog_index_service.get_blog_client", return_value=fake_client),
        patch(
            "app.application.content_index_service.get_embedding_provider",
            return_value=FakeEmbeddingProvider(1536),
        ),
    ):
        svc = BlogIndexService(session)
        n = await svc.poll_once()

    assert n == 1
    # DELETE FROM content_embeddings executed
    calls = [str(c.args[0]) for c in session.execute.await_args_list]
    assert any("DELETE FROM ai_studio.content_embeddings" in c for c in calls)


@pytest.mark.asyncio
async def test_poll_once_empty_batch_no_ack():
    fake_client = AsyncMock()
    fake_client.get_outbox_pending = AsyncMock(return_value=[])
    fake_client.ack_outbox = AsyncMock()
    with patch("app.application.blog_index_service.get_blog_client", return_value=fake_client):
        svc = BlogIndexService(_session())
        n = await svc.poll_once()
    assert n == 0
    fake_client.ack_outbox.assert_not_awaited()


@pytest.mark.asyncio
async def test_poll_once_failed_event_not_acked():
    post_id = uuid.uuid4()
    msg = _msg("blog.post.published", post_id)
    fake_client = AsyncMock()
    fake_client.get_outbox_pending = AsyncMock(return_value=[msg])
    fake_client.get_content = AsyncMock(side_effect=Exception("blog down"))
    fake_client.ack_outbox = AsyncMock()

    with patch("app.application.blog_index_service.get_blog_client", return_value=fake_client):
        svc = BlogIndexService(_session())
        n = await svc.poll_once()

    assert n == 0
    fake_client.ack_outbox.assert_not_awaited()
