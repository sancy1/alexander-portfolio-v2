"""Provider fakes — tests never call paid models (S03)."""

from __future__ import annotations

from dataclasses import dataclass


@dataclass
class FakeCompletion:
    text: str
    model: str = "fake-model"
    prompt_tokens: int = 0
    completion_tokens: int = 0


class FakeProvider:
    """Deterministic provider for tests and local development."""

    name = "fake"

    def __init__(self, response_text: str = "fake completion") -> None:
        self._response = response_text
        self.calls: list[dict] = []

    async def generate(self, prompt: str, **kwargs) -> FakeCompletion:
        self.calls.append({"prompt": prompt, **kwargs})
        return FakeCompletion(text=self._response)

    async def stream(self, prompt: str, **kwargs):
        result = await self.generate(prompt, **kwargs)
        yield result.text

    def count_tokens(self, text: str) -> int:
        return max(1, len(text) // 4)

    def get_context_window(self) -> int:
        return 8192


class FakeProviderRegistry:
    """Returns the fake provider regardless of requested model."""

    def __init__(self) -> None:
        self.provider = FakeProvider()

    def get(self, model: str | None = None) -> FakeProvider:
        return self.provider
