"""Provider interface — chat completion, streaming, embeddings."""
from __future__ import annotations

from collections.abc import AsyncIterator
from dataclasses import dataclass, field
from typing import Any, Protocol, runtime_checkable


@dataclass
class Completion:
    text: str
    model: str
    prompt_tokens: int = 0
    completion_tokens: int = 0
    finish_reason: str | None = None
    raw: dict[str, Any] = field(default_factory=dict)


@runtime_checkable
class Provider(Protocol):
    """LLM/embedding provider contract. All adapters implement this."""

    name: str

    async def generate(
        self,
        model: str,
        prompt: str,
        *,
        max_tokens: int | None = None,
        temperature: float = 0.7,
        api_key: str | None = None,
        **kwargs: Any,
    ) -> Completion: ...

    async def stream(
        self,
        model: str,
        messages: list[dict[str, str]],
        *,
        max_tokens: int | None = None,
        temperature: float = 0.7,
        api_key: str | None = None,
        **kwargs: Any,
    ) -> AsyncIterator[str]: ...

    async def embed(
        self,
        model: str,
        texts: list[str],
        *,
        api_key: str | None = None,
    ) -> list[list[float]]: ...

    async def validate_credentials(self, api_key: str) -> bool: ...
