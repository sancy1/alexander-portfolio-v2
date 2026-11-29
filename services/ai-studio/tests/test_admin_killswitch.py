"""Admin platform-model kill-switch tests."""
from __future__ import annotations

import os
from unittest.mock import AsyncMock, MagicMock

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.application.model_router import AllModelsRateLimitedError, ModelRouter  # noqa: E402


def _session(setting_value, model_rows=None):
    """First execute() = settings query; second = model catalogue."""
    session = AsyncMock()

    settings_result = MagicMock()
    settings_result.first.return_value = (setting_value,) if setting_value is not None else None

    models_result = MagicMock()
    models_result.mappings.return_value.all.return_value = model_rows or []

    session.execute = AsyncMock(side_effect=[settings_result, models_result])
    session.commit = AsyncMock()
    return session


_MODEL_ROW = {
    "provider_name": "openai", "model_name": "gpt-4o-mini", "role": "primary",
    "context_window": 128000, "priority": 1, "adapter": "fake",
    "base_url": None, "model_kwargs": {},
}


@pytest.mark.asyncio
async def test_platform_enabled_by_default():
    router = ModelRouter(session=_session(True, [_MODEL_ROW]))
    _, entry = await router.generate("hi")
    assert entry.model_name == "gpt-4o-mini"


@pytest.mark.asyncio
async def test_platform_disabled_yields_no_candidates():
    router = ModelRouter(session=_session(False, [_MODEL_ROW]))
    with pytest.raises(AllModelsRateLimitedError):
        await router.generate("hi")


@pytest.mark.asyncio
async def test_platform_disabled_string_false():
    router = ModelRouter(session=_session("false", [_MODEL_ROW]))
    with pytest.raises(AllModelsRateLimitedError):
        await router.generate("hi")


@pytest.mark.asyncio
async def test_missing_setting_defaults_enabled():
    router = ModelRouter(session=_session(None, [_MODEL_ROW]))
    _, entry = await router.generate("hi")
    assert entry.provider_name == "openai"
