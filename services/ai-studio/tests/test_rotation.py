"""Cooldown rotation tests — provider-agnostic 429/503/404 queue."""
from __future__ import annotations

import os
import time
from typing import Any
from unittest.mock import AsyncMock, MagicMock

import pytest

os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.application.model_router import (  # noqa: E402
    AllModelsRateLimitedError,
    ModelRouter,
    is_retryable_provider_error,
)
from app.infrastructure.providers.fake import FakeProvider  # noqa: E402


def _rows(*specs: dict[str, Any]) -> list[dict[str, Any]]:
    base = {"role": "primary", "context_window": 8192, "adapter": "fake",
            "base_url": None, "model_kwargs": {}}
    return [{**base, **s} for s in specs]


def _session(rows):
    session = AsyncMock()
    result = MagicMock()
    result.mappings.return_value.all.return_value = rows
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


class RateLimitedError(Exception):
    status_code = 429


class ServerError(Exception):
    status_code = 503


class BadRequestError(Exception):
    status_code = 400


class FailingProvider(FakeProvider):
    def __init__(self, exc: Exception):
        super().__init__()
        self._exc = exc

    async def generate(self, *a, **kw):
        raise self._exc


@pytest.mark.parametrize("exc,expected", [
    (RateLimitedError("429"), True),
    (ServerError("503"), True),
    (BadRequestError("400"), False),
    (Exception("rate limit exceeded"), True),
    (Exception("connection reset"), False),
])
def test_retryable_classification(exc, expected):
    assert is_retryable_provider_error(exc) is expected


@pytest.mark.asyncio
async def test_429_rotates_to_next_model():
    rows = _rows(
        {"provider_name": "p1", "model_name": "m1", "priority": 1},
        {"provider_name": "p2", "model_name": "m2", "priority": 2},
    )
    router = ModelRouter(session=_session(rows), cooldown_seconds=60)
    router._providers["p1:m1"] = FailingProvider(RateLimitedError("429"))  # noqa: SLF001
    completion, entry = await router.generate("hi")
    assert entry.model_name == "m2"
    assert "p1:m1" in router._cooldowns  # noqa: SLF001


@pytest.mark.asyncio
async def test_primary_reclaimed_after_cooldown():
    rows = _rows(
        {"provider_name": "p1", "model_name": "m1", "priority": 1},
        {"provider_name": "p2", "model_name": "m2", "priority": 2},
    )
    router = ModelRouter(session=_session(rows), cooldown_seconds=0.05)
    router._providers["p1:m1"] = FailingProvider(RateLimitedError("429"))  # noqa: SLF001

    _, entry = await router.generate("hi")
    assert entry.model_name == "m2"

    # Cooldown expires -> primary eligible again
    time.sleep(0.06)
    router._providers["p1:m1"] = FakeProvider(response_text="back")  # noqa: SLF001
    _, entry = await router.generate("hi again")
    assert entry.model_name == "m1"


@pytest.mark.asyncio
async def test_all_cooling_raises_friendly_error():
    rows = _rows(
        {"provider_name": "p1", "model_name": "m1", "priority": 1},
        {"provider_name": "p2", "model_name": "m2", "priority": 2},
    )
    router = ModelRouter(session=_session(rows), cooldown_seconds=60)
    router._providers["p1:m1"] = FailingProvider(RateLimitedError("429"))  # noqa: SLF001
    router._providers["p2:m2"] = FailingProvider(ServerError("503"))  # noqa: SLF001
    with pytest.raises(AllModelsRateLimitedError, match="rate-limited"):
        await router.generate("hi")


@pytest.mark.asyncio
async def test_non_retryable_fails_fast():
    rows = _rows(
        {"provider_name": "p1", "model_name": "m1", "priority": 1},
        {"provider_name": "p2", "model_name": "m2", "priority": 2},
    )
    router = ModelRouter(session=_session(rows))
    router._providers["p1:m1"] = FailingProvider(BadRequestError("400"))  # noqa: SLF001
    with pytest.raises(BadRequestError):
        await router.generate("hi")
    # m2 never attempted
    assert "p2:m2" not in router._providers  # noqa: SLF001


@pytest.mark.asyncio
async def test_model_kwargs_passed_to_provider():
    rows = _rows(
        {"provider_name": "p1", "model_name": "m1", "priority": 1,
         "model_kwargs": {"reasoning_effort": "low"}},
    )
    router = ModelRouter(session=_session(rows))
    _, entry = await router.generate("hi")
    provider = router._providers["p1:m1"]  # noqa: SLF001
    assert provider.calls[0]["reasoning_effort"] == "low"
