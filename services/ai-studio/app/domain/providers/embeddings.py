"""Embedding provider interface + adapters (S32).

Separate from the chat ``Provider`` protocol — embeddings are a different
shape (vector in, vector out) and are only used by the content index.
"""
from __future__ import annotations

import hashlib
import math
import re
from typing import Protocol, runtime_checkable

import httpx
import structlog

logger = structlog.get_logger("embeddings")


@runtime_checkable
class EmbeddingProvider(Protocol):
    """Contract for text-embedding adapters."""

    name: str
    model: str
    dimensions: int

    async def embed(self, texts: list[str]) -> list[list[float]]: ...


class OpenAIEmbeddingProvider:
    """OpenAI-compatible ``/embeddings`` endpoint (OpenAI, Azure, local vLLM...)."""

    def __init__(
        self,
        api_key: str,
        model: str = "text-embedding-3-small",
        dimensions: int = 1536,
        base_url: str = "https://api.openai.com/v1",
        timeout: float = 30.0,
    ) -> None:
        self.name = "openai"
        self.model = model
        self.dimensions = dimensions
        self._client = httpx.AsyncClient(
            base_url=base_url.rstrip("/"),
            timeout=timeout,
            headers={"Authorization": f"Bearer {api_key}"},
        )

    async def embed(self, texts: list[str]) -> list[list[float]]:
        if not texts:
            return []
        resp = await self._client.post(
            "/embeddings",
            json={"model": self.model, "input": texts},
        )
        resp.raise_for_status()
        data = resp.json()["data"]
        data.sort(key=lambda d: d["index"])
        return [d["embedding"] for d in data]

    async def aclose(self) -> None:
        await self._client.aclose()


_TOKEN_RE = re.compile(r"[a-z0-9]+")


class FakeEmbeddingProvider:
    """Deterministic local embedding for dev/tests — hashed bag-of-words.

    Produces unit-normalised vectors so cosine similarity is meaningful for
    texts sharing vocabulary, without any external call.
    """

    def __init__(self, dimensions: int = 1536) -> None:
        self.name = "fake"
        self.model = "fake-hash-embedding"
        self.dimensions = dimensions

    async def embed(self, texts: list[str]) -> list[list[float]]:
        return [self._embed_one(t) for t in texts]

    def _embed_one(self, text: str) -> list[float]:
        vec = [0.0] * self.dimensions
        for token in _TOKEN_RE.findall(text.lower()):
            digest = hashlib.blake2b(token.encode(), digest_size=8).digest()
            idx = int.from_bytes(digest[:4], "little") % self.dimensions
            sign = 1.0 if digest[4] & 1 else -1.0
            vec[idx] += sign
        norm = math.sqrt(sum(v * v for v in vec)) or 1.0
        return [v / norm for v in vec]


def get_embedding_provider() -> EmbeddingProvider:
    """Factory from settings — ``fake`` unless EMBEDDING_PROVIDER=openai."""
    from app.core.config import get_settings

    settings = get_settings()
    if settings.embedding_provider == "openai":
        if not settings.openai_api_key:
            logger.warning("EMBEDDING_PROVIDER=openai but OPENAI_API_KEY empty — falling back to fake")
            return FakeEmbeddingProvider(settings.embedding_dimensions)
        return OpenAIEmbeddingProvider(
            api_key=settings.openai_api_key,
            model=settings.embedding_model,
            dimensions=settings.embedding_dimensions,
        )
    return FakeEmbeddingProvider(settings.embedding_dimensions)
