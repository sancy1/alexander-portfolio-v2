"""S12 tests: provider interface compliance + router fallback order."""
from __future__ import annotations

import os
from typing import Any
from unittest.mock import AsyncMock, MagicMock

import pytest

os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.application.model_router import AllModelsRateLimitedError, ModelRouter  # noqa: E402
from app.domain.providers.base import Completion, ModelCapabilities, Provider, Usage  # noqa: E402
from app.infrastructure.providers.fake import FakeProvider  # noqa: E402
from app.infrastructure.providers.openai_compat import OpenAICompatProvider  # noqa: E402
from app.infrastructure.providers.anthropic import AnthropicProvider  # noqa: E402


# ---- Interface compliance ----

@pytest.mark.parametrize("provider", [
    FakeProvider(),
    OpenAICompatProvider(api_key="sk-test"),
    AnthropicProvider(api_key="sk-ant-test"),
])
def test_provider_implements_protocol(provider):
    assert isinstance(provider, Provider)
    assert provider.name


@pytest.mark.asyncio
async def test_fake_provider_generate():
    p = FakeProvider(response_text="hello world")
    c = await p.generate("fake-model", "test prompt")
    assert c.text == "hello world"
    assert c.prompt_tokens > 0
    assert len(p.calls) == 1


@pytest.mark.asyncio
async def test_fake_provider_stream():
    p = FakeProvider(response_text="hello world")
    chunks = [c async for c in p.stream("fake-model", "hi")]
    assert "".join(chunks).strip() == "hello world"


@pytest.mark.asyncio
async def test_fake_validate_credentials():
    p = FakeProvider()
    assert await p.validate_credentials("any-key") is True
    assert await p.validate_credentials("") is False


# ---- Router fallback ----

def _mock_session(rows: list[dict[str, Any]]):
    """Session mock returning canned model rows; commit/execute are no-ops."""
    session = AsyncMock()
    result = MagicMock()
    result.mappings.return_value.all.return_value = rows
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


@pytest.mark.asyncio
async def test_router_uses_priority_order():
    rows = [
        {"provider_name": "fake-a", "model_name": "m1", "role": "primary",
         "context_window": 8192, "priority": 1, "adapter": "fake", "base_url": None},
        {"provider_name": "fake-b", "model_name": "m2", "role": "primary",
         "context_window": 8192, "priority": 2, "adapter": "fake", "base_url": None},
    ]
    router = ModelRouter(session=_mock_session(rows))
    completion, entry = await router.generate("hello", role="primary")
    assert entry.model_name == "m1"
    assert completion.text == "fake completion"


@pytest.mark.asyncio
async def test_router_falls_back_on_failure():
    """First provider raises -> second succeeds."""
    rows = [
        {"provider_name": "fake-a", "model_name": "m1", "role": "primary",
         "context_window": 8192, "priority": 1, "adapter": "fake", "base_url": None},
        {"provider_name": "fake-b", "model_name": "m2", "role": "primary",
         "context_window": 8192, "priority": 2, "adapter": "fake", "base_url": None},
    ]
    router = ModelRouter(session=_mock_session(rows))

    # Poison first provider's generate
    first = router._get_provider.__self__  # noqa: SLF001 â€” test introspection
    # Instead: pre-seed providers dict with a failing fake for m1
    class FailingProvider(FakeProvider):
        async def generate(self, *a, **kw):
            raise Exception("429 rate limit")

    router._providers["fake-a:m1"] = FailingProvider()  # noqa: SLF001
    completion, entry = await router.generate("hello", role="primary")
    assert entry.model_name == "m2"


@pytest.mark.asyncio
async def test_router_raises_when_no_models():
    router = ModelRouter(session=_mock_session([]))
    with pytest.raises(AllModelsRateLimitedError):
        await router.generate("hello", role="primary")


@pytest.mark.asyncio
async def test_router_raises_when_all_fail():
    rows = [
        {"provider_name": "fake-a", "model_name": "m1", "role": "primary",
         "context_window": 8192, "priority": 1, "adapter": "fake", "base_url": None},
    ]
    router = ModelRouter(session=_mock_session(rows))

    class FailingProvider(FakeProvider):
        async def generate(self, *a, **kw):
            exc = Exception("unavailable"); exc.status_code = 503; raise exc

    router._providers["fake-a:m1"] = FailingProvider()  # noqa: SLF001
    with pytest.raises(AllModelsRateLimitedError):
        await router.generate("hello", role="primary")
