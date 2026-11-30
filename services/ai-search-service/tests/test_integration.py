"""Integration tests — require a real Postgres with pgvector.

Set TEST_DATABASE_URL to a scratch database:
    TEST_DATABASE_URL=postgresql+asyncpg://user:pass@localhost:5432/ai_search_test
    python -m pytest services/ai-search-service/tests/test_integration.py -q

Runs the real Alembic migrations (schema `ai_search`) then exercises the
application layer end-to-end with the seeded fake provider. Skipped
automatically when the env var is unset.
"""

from __future__ import annotations

import asyncio
import os
import uuid
from pathlib import Path

import pytest
import pytest_asyncio
from alembic import command
from alembic.config import Config
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession, async_sessionmaker, create_async_engine

pytestmark = pytest.mark.skipif(
    not os.environ.get("TEST_DATABASE_URL"), reason="TEST_DATABASE_URL not set"
)

SERVICE_ROOT = Path(__file__).resolve().parents[1]


@pytest_asyncio.fixture(scope="module")
async def engine():
    url = os.environ["TEST_DATABASE_URL"]
    # Fake provider needs a key to be eligible as a router candidate.
    os.environ.setdefault("FAKE_API_KEY", "test-fake-key")
    os.environ.setdefault("EMBEDDING_DIMENSIONS", "1536")
    eng = create_async_engine(url)
    async with eng.begin() as conn:
        await conn.execute(text("DROP SCHEMA IF EXISTS ai_search CASCADE"))
    # Run real migrations against the test DB.
    os.environ["DATABASE_URL"] = url
    os.environ.setdefault("JWT_SECRET", "x" * 40)
    cfg = Config(str(SERVICE_ROOT / "alembic.ini"))
    cfg.set_main_option("script_location", str(SERVICE_ROOT / "migrations"))
    await asyncio.to_thread(command.upgrade, cfg, "head")
    yield eng
    async with eng.begin() as conn:
        await conn.execute(text("DROP SCHEMA IF EXISTS ai_search CASCADE"))
    await eng.dispose()


@pytest_asyncio.fixture
async def session(engine):
    factory = async_sessionmaker(engine, class_=AsyncSession, expire_on_commit=False)
    async with factory() as s:
        # Clean rows between tests (keep schema + seed data).
        for table in ("messages", "conversations", "chunks", "documents", "search_queries"):
            await s.execute(text(f"DELETE FROM ai_search.{table}"))
        await s.commit()
        yield s


async def test_ingest_and_keyword_search(session: AsyncSession):
    from app.application.ingestion import upsert_document
    from app.application.model_router import ModelRouter
    from app.application.search import keyword_search

    router = ModelRouter(session)
    result = await upsert_document(
        session,
        router,
        tenant="default",
        source="test",
        external_id="post-1",
        url="https://example.com/start",
        title="Getting Started Guide",
        content_type="article",
        text_value="Learn how to deploy the portfolio service with Docker and Render.",
    )
    assert result == "indexed"

    results = await keyword_search(session, tenant="default", query="deploy portfolio", top_k=5)
    assert results
    assert results[0]["title"] == "Getting Started Guide"
    assert results[0]["url"] == "https://example.com/start"


async def test_upsert_is_idempotent(session: AsyncSession):
    from app.application.ingestion import upsert_document
    from app.application.model_router import ModelRouter

    router = ModelRouter(session)
    kwargs = {
        "tenant": "default",
        "source": "test",
        "external_id": "post-2",
        "url": "https://example.com/doc",
        "title": "Doc",
        "content_type": "article",
        "text_value": "same content",
    }
    assert await upsert_document(session, router, **kwargs) == "indexed"
    assert await upsert_document(session, router, **kwargs) == "unchanged"

    count = (
        await session.execute(
            text("SELECT count(*) FROM ai_search.documents WHERE external_id='post-2'")
        )
    ).scalar()
    assert count == 1


async def test_conversation_crud(session: AsyncSession):
    conv_id = uuid.uuid4()
    await session.execute(
        text(
            "INSERT INTO ai_search.conversations (id, tenant_id, subject, title) "
            "VALUES (:id, 'default', 'anon:test', 'My Chat')"
        ),
        {"id": conv_id},
    )
    await session.execute(
        text(
            "INSERT INTO ai_search.messages (conversation_id, role, content) "
            "VALUES (:c, 'user', 'hello')"
        ),
        {"c": conv_id},
    )
    await session.commit()

    msgs = (
        await session.execute(
            text(
                "SELECT role, content FROM ai_search.messages WHERE conversation_id = :c ORDER BY id"
            ),
            {"c": conv_id},
        )
    ).all()
    assert msgs == [("user", "hello")]

    await session.execute(text("DELETE FROM ai_search.conversations WHERE id = :c"), {"c": conv_id})
    await session.commit()
    remaining = (
        await session.execute(
            text("SELECT count(*) FROM ai_search.messages WHERE conversation_id = :c"),
            {"c": conv_id},
        )
    ).scalar()
    assert remaining == 0  # cascade delete
