"""Provider fakes — tests never call paid models (S03/S12)."""
from __future__ import annotations

from collections.abc import AsyncIterator
from dataclasses import dataclass
from typing import Any

from app.domain.providers.base import Completion, ModelCapabilities, Usage


@dataclass
class FakeCompletion(Completion):
    pass


class FakeProvider:
    """Deterministic provider for tests and local development."""

    name = "fake"

    def __init__(self, response_text: str = "fake completion") -> None:
        self._response = response_text
        self.calls: list[dict[str, Any]] = []

    async def generate(
        self, model: str, prompt: str, *,
        max_tokens: int | None = None, temperature: float = 0.7,
        api_key: str | None = None, **kwargs: Any,
    ) -> Completion:
        self.calls.append({"model": model, "prompt": prompt, **kwargs})
        return Completion(
            text=self._response,
            model=model,
            prompt_tokens=self.count_tokens(prompt, model),
            completion_tokens=self.count_tokens(self._response, model),
        )

    async def stream(
        self, model: str, prompt: str, *,
        max_tokens: int | None = None, temperature: float = 0.7,
        api_key: str | None = None, **kwargs: Any,
    ) -> AsyncIterator[str]:
        result = await self.generate(model, prompt, max_tokens=max_tokens,
                                     temperature=temperature, api_key=api_key, **kwargs)
        for word in result.text.split():
            yield word + " "

    def count_tokens(self, text: str, model: str | None = None) -> int:
        return max(1, len(text) // 4)

    def get_context_window(self, model: str) -> int:
        return 8192

    def get_usage(self, completion: Completion) -> Usage:
        return Usage(
            prompt_tokens=completion.prompt_tokens,
            completion_tokens=completion.completion_tokens,
            total_tokens=completion.prompt_tokens + completion.completion_tokens,
        )

    async def validate_credentials(self, api_key: str) -> bool:
        return bool(api_key)

    async def get_model_capabilities(self, model: str) -> ModelCapabilities:
        return ModelCapabilities(context_window=self.get_context_window(model))


class FakeProviderRegistry:
    """Returns the fake provider regardless of requested model."""

    def __init__(self) -> None:
        self.provider = FakeProvider()

    def get(self, model: str | None = None) -> FakeProvider:
        return self.provider
