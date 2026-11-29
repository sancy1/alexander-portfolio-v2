"""Provider interface (S12) â€” v2.1 Â§4.5 contract."""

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


@dataclass
class ModelCapabilities:
    context_window: int
    supports_streaming: bool = True
    supports_tools: bool = False
    supports_vision: bool = False
    max_output_tokens: int = 4096


@dataclass
class Usage:
    prompt_tokens: int
    completion_tokens: int
    total_tokens: int
    cost_usd: float = 0.0


@runtime_checkable
class Provider(Protocol):
    """LLM provider contract. All adapters implement this."""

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
        prompt: str,
        *,
        max_tokens: int | None = None,
        temperature: float = 0.7,
        api_key: str | None = None,
        **kwargs: Any,
    ) -> AsyncIterator[str]: ...

    def count_tokens(self, text: str, model: str | None = None) -> int: ...

    def get_context_window(self, model: str) -> int: ...

    def get_usage(self, completion: Completion) -> Usage: ...

    async def validate_credentials(self, api_key: str) -> bool: ...

    async def get_model_capabilities(self, model: str) -> ModelCapabilities: ...
