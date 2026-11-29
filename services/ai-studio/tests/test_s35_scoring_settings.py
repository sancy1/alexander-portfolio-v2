"""S35 tests: scoring, user settings, generation rules, style learning, BYOK fallback."""

from __future__ import annotations

import os
import uuid
from unittest.mock import AsyncMock, MagicMock, patch

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.application.scoring_service import (  # noqa: E402
    ScoringService,
    StyleProfileService,
    score_content,
)
from app.application.user_settings_service import (  # noqa: E402
    UserSettingsError,
    UserSettingsService,
)


def _session(first=None, rows=None, scalar=None):
    session = AsyncMock()
    result = MagicMock()
    result.mappings.return_value.all.return_value = rows or []
    result.mappings.return_value.first.return_value = first
    result.first.return_value = first
    result.scalar.return_value = scalar
    result.rowcount = 1
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


GOOD_POST = """# Understanding Vector Databases

## What they are

Vector databases store embeddings for similarity search. They power
recommendation systems and RAG pipelines.

## Why they matter

How do they work? They index high-dimensional vectors using approximate
nearest neighbour algorithms like HNSW.

- Fast similarity queries
- Scalable to billions of vectors
- Integrates with Postgres via pgvector

For instance, a blog can find related posts instantly.

## Conclusion

Vector databases are essential infrastructure for AI applications.
"""


# ---- scoring ----


def test_score_content_ranges():
    dims = score_content("Understanding Vector Databases and pgvector", GOOD_POST)
    for k in ("overall", "seo", "readability", "engagement", "structure"):
        assert 0 <= dims[k] <= 100, k
    assert dims["details"]["wordCount"] > 50


def test_score_thin_content_lower():
    dims = score_content("Hi", "short.")
    assert dims["overall"] < 60


@pytest.mark.asyncio
async def test_score_job_inserts():
    session = _session(first=(uuid.uuid4(),))
    result = await ScoringService(session).score_job(uuid.uuid4(), uuid.uuid4(), "Title", GOOD_POST)
    assert "scoreId" in result
    assert 0 <= result["overall"] <= 100
    session.execute.assert_awaited()


@pytest.mark.asyncio
async def test_score_feedback():
    session = _session()
    await ScoringService(session).feedback(1, uuid.uuid4(), 5, "great")
    session.execute.assert_awaited()


# ---- user settings ----


@pytest.mark.asyncio
async def test_settings_defaults():
    svc = UserSettingsService(_session(first=None))
    s = await svc.get(uuid.uuid4())
    assert s["auto_publish"] is False
    assert s["allow_platform_fallback"] is False
    assert s["duplicate_prevention"] is True


@pytest.mark.asyncio
async def test_settings_update_validates():
    svc = UserSettingsService(_session())
    with pytest.raises(UserSettingsError):
        await svc.update(uuid.uuid4(), {"auto_publish": "yes"})
    with pytest.raises(UserSettingsError):
        await svc.update(uuid.uuid4(), {"unknown_field": 1})
    with pytest.raises(UserSettingsError):
        await svc.update(uuid.uuid4(), {"fallback_policy": "bogus"})


@pytest.mark.asyncio
async def test_settings_update_ok():
    session = _session(first=None)
    svc = UserSettingsService(session)
    await svc.update(uuid.uuid4(), {"auto_publish": True, "retention_days": 90})
    session.execute.assert_awaited()


@pytest.mark.asyncio
async def test_rule_upsert_bad_type():
    svc = UserSettingsService(_session())
    with pytest.raises(UserSettingsError):
        await svc.upsert_rule(uuid.uuid4(), "r1", "bogus", {})


@pytest.mark.asyncio
async def test_platform_fallback_default_false():
    svc = UserSettingsService(_session(first=None))
    assert await svc.platform_fallback_allowed(uuid.uuid4()) is False


@pytest.mark.asyncio
async def test_platform_fallback_opt_in():
    svc = UserSettingsService(_session(first=(True,)))
    assert await svc.platform_fallback_allowed(uuid.uuid4()) is True


# ---- style learning ----


@pytest.mark.asyncio
async def test_style_opt_out_blocks_update():
    session = _session(first=(True,))  # opted_out = True
    svc = StyleProfileService(session)
    assert await svc.is_opted_out(uuid.uuid4()) is True
    await svc.update_from_published(uuid.uuid4(), GOOD_POST)
    # two SELECTs (opt-out check x2), no INSERT/UPDATE
    assert session.execute.await_count == 2


@pytest.mark.asyncio
async def test_style_update_runs_when_not_opted_out():
    session = _session(first=(False,), rows=[])
    svc = StyleProfileService(session)
    await svc.update_from_published(uuid.uuid4(), GOOD_POST)
    # SELECT opted_out + SELECT continuous_learning + INSERT/UPDATE
    assert session.execute.await_count >= 2


@pytest.mark.asyncio
async def test_style_reset():
    session = _session()
    await StyleProfileService(session).reset(uuid.uuid4())
    session.execute.assert_awaited()


# ---- BYOK fallback in router ----


@pytest.mark.asyncio
async def test_router_excludes_platform_for_byok_user():
    """User with BYOK models + no opt-in → platform candidates excluded."""
    from app.application.model_router import ModelRouter

    session = AsyncMock()
    # _user_candidates returns one entry; _platform_fallback_allowed → False
    router = ModelRouter(session, user_id=uuid.uuid4(), custom_service=MagicMock())
    with (
        patch.object(
            router, "_user_candidates", new=AsyncMock(return_value=[MagicMock(priority=1)])
        ),
        patch.object(
            router, "_platform_candidates", new=AsyncMock(return_value=[MagicMock(priority=0)])
        ),
        patch.object(router, "_platform_fallback_allowed", new=AsyncMock(return_value=False)),
    ):
        candidates = await router._candidates("primary")
    assert len(candidates) == 1  # only the BYOK entry


@pytest.mark.asyncio
async def test_router_includes_platform_when_opted_in():
    from app.application.model_router import ModelRouter

    session = AsyncMock()
    router = ModelRouter(session, user_id=uuid.uuid4(), custom_service=MagicMock())
    platform_entry = MagicMock(priority=0)
    user_entry = MagicMock(priority=1)
    with (
        patch.object(router, "_user_candidates", new=AsyncMock(return_value=[user_entry])),
        patch.object(router, "_platform_candidates", new=AsyncMock(return_value=[platform_entry])),
        patch.object(router, "_platform_fallback_allowed", new=AsyncMock(return_value=True)),
    ):
        candidates = await router._candidates("primary")
    assert len(candidates) == 2
