"""Deterministic fake provider for local dev and tests — no network, no keys."""

from __future__ import annotations

import hashlib
import math
from collections.abc import AsyncIterator
from typing import Any

from app.core.config import get_settings
from app.infrastructure.providers.base import Completion


def _unit_vector(seed: str, dims: int) -> list[float]:
    """Deterministic pseudo-embedding built from hashed word buckets, unit-normalised."""
    vec = [0.0] * dims
    for token in seed.lower().split():
        h = hashlib.sha256(token.encode()).digest()
        for i in range(min(dims, 64)):
            vec[(h[i] + i) % dims] += (h[i] / 255.0) - 0.5
    norm = math.sqrt(sum(v * v for v in vec)) or 1.0
    return [v / norm for v in vec]


class FakeProvider:
    name = "fake"

    async def generate(
        self,
        model: str,
        prompt: str,
        *,
        max_tokens: int | None = None,
        temperature: float = 0.7,
        api_key: str | None = None,
        **kwargs: Any,
    ) -> Completion:
        text = f"[fake:{model}] {prompt[:200]}"
        return Completion(
            text=text,
            model=model,
            prompt_tokens=len(prompt) // 4,
            completion_tokens=len(text) // 4,
            finish_reason="stop",
        )

    async def stream(
        self,
        model: str,
        messages: list[dict[str, str]],
        *,
        max_tokens: int | None = None,
        temperature: float = 0.7,
        api_key: str | None = None,
        **kwargs: Any,
    ) -> AsyncIterator[str]:
        last = messages[-1]["content"] if messages else ""
        words = f"[fake:{model}] This is a deterministic local answer. Evidence excerpt: {last[:300]}".split(
            " "
        )
        for i, w in enumerate(words):
            yield w + (" " if i < len(words) - 1 else "")

    async def embed(
        self,
        model: str,
        texts: list[str],
        *,
        api_key: str | None = None,
    ) -> list[list[float]]:
        dims = get_settings().embedding_dimensions
        return [_unit_vector(t, dims) for t in texts]

    async def validate_credentials(self, api_key: str) -> bool:
        return True
