"""Cooldown model rotation — platform providers/models/credentials from DB.

Generalizes the ai-studio ModelRouter pattern: candidates are
(provider, model, credential) triples ordered by priority. A candidate that
returns a retryable error (429/503/404 or rate-limit message) enters a cooldown;
the router prefers the earliest-priority candidate whose cooldown expired.
Multiple API keys per provider = multiple credentials = true key rotation.
"""

from __future__ import annotations

import os
import time
from collections.abc import AsyncIterator
from dataclasses import dataclass, field
from typing import Any

import pybreaker
import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.core import crypto
from app.infrastructure.providers.base import Completion
from app.infrastructure.providers.fake import FakeProvider
from app.infrastructure.providers.openai_compat import OpenAICompatProvider

logger = structlog.get_logger("model_router")

_RETRYABLE_STATUSES = {429, 503, 404}


def is_retryable_provider_error(exc: BaseException) -> bool:
    status = getattr(exc, "status_code", None)
    if status is None:
        status = getattr(getattr(exc, "response", None), "status_code", None)
    if status in _RETRYABLE_STATUSES:
        return True
    msg = str(exc).lower()
    return "429" in msg or "rate limit" in msg or "rate_limit" in msg


class AllModelsRateLimitedError(Exception):
    """Every candidate is cooling down or none configured."""


@dataclass
class ModelEntry:
    provider_name: str
    model_name: str
    role: str
    adapter: str
    base_url: str | None
    priority: int
    credential_id: str | None = None  # DB credential id, or None for env key
    api_key: str | None = field(default=None, repr=False)

    @property
    def key(self) -> str:
        return f"{self.provider_name}:{self.model_name}:{self.credential_id or 'env'}"


class ModelRouter:
    """Routes chat/embedding calls across configured models with cooldown rotation."""

    def __init__(
        self,
        session: AsyncSession,
        cooldown_seconds: float | None = None,
    ) -> None:
        self._session = session
        self._cooldown_secs = (
            cooldown_seconds
            if cooldown_seconds is not None
            else float(os.environ.get("MODEL_COOLDOWN_SECONDS", "60"))
        )
        self._breakers: dict[str, pybreaker.CircuitBreaker] = {}
        self._providers: dict[str, Any] = {}
        self._cooldowns: dict[str, float] = {}

    # ---- internals ----

    def _get_breaker(self, provider_name: str) -> pybreaker.CircuitBreaker:
        if provider_name not in self._breakers:
            self._breakers[provider_name] = pybreaker.CircuitBreaker(
                fail_max=3, reset_timeout=60, name=f"provider:{provider_name}"
            )
        return self._breakers[provider_name]

    def _get_provider(self, entry: ModelEntry) -> Any:
        cache_key = f"{entry.provider_name}:{entry.base_url or ''}"
        if cache_key not in self._providers:
            if entry.adapter == "fake":
                self._providers[cache_key] = FakeProvider()
            else:
                self._providers[cache_key] = OpenAICompatProvider(
                    base_url=entry.base_url or "https://api.openai.com/v1",
                )
        return self._providers[cache_key]

    @staticmethod
    def _env_key(provider_name: str) -> str | None:
        """Env fallback: provider 'openai' -> OPENAI_API_KEY."""
        var = f"{provider_name.upper().replace('-', '_')}_API_KEY"
        return os.environ.get(var) or None

    async def _candidates(self, role: str) -> list[ModelEntry]:
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                    SELECT p.name AS provider_name, p.adapter, p.base_url,
                           m.model_name, m.role, m.priority,
                           c.id AS credential_id, c.ciphertext
                    FROM ai_search.ai_models m
                    JOIN ai_search.ai_providers p ON p.id = m.provider_id
                    LEFT JOIN ai_search.provider_credentials c
                           ON c.provider_id = p.id AND c.status = 'active'
                    WHERE m.enabled AND p.enabled AND m.role = :role
                    ORDER BY m.priority, c.priority NULLS LAST
                    """
                    ),
                    {"role": role},
                )
            )
            .mappings()
            .all()
        )
        entries: list[ModelEntry] = []
        for r in rows:
            api_key: str | None = None
            if r["ciphertext"]:
                try:
                    api_key = crypto.decrypt_secret(r["ciphertext"])
                except RuntimeError:
                    logger.warning("credential decrypt failed", provider=r["provider_name"])
                    continue
            else:
                api_key = self._env_key(r["provider_name"])
            if not api_key:
                continue  # no usable key for this candidate
            entries.append(
                ModelEntry(
                    provider_name=r["provider_name"],
                    model_name=r["model_name"],
                    role=r["role"],
                    adapter=r["adapter"],
                    base_url=r["base_url"],
                    priority=r["priority"],
                    credential_id=str(r["credential_id"]) if r["credential_id"] else None,
                    api_key=api_key,
                )
            )
        return entries

    def _eligible(self, entry: ModelEntry, now: float) -> bool:
        if self._cooldowns.get(entry.key, 0.0) > now:
            return False
        return self._get_breaker(entry.provider_name).current_state == "closed"

    def _prefer_best(self, candidates: list[ModelEntry]) -> ModelEntry | None:
        now = time.time()
        for entry in candidates:
            if self._eligible(entry, now):
                return entry
        return None

    def _cool_down(self, entry: ModelEntry) -> None:
        self._cooldowns[entry.key] = time.time() + self._cooldown_secs
        logger.warning(
            "model entered cooldown", model=entry.key, cooldown_seconds=self._cooldown_secs
        )

    async def _record_health(
        self, entry: ModelEntry, event_type: str, latency_ms: int | None, error: str | None
    ) -> None:
        try:
            await self._session.execute(
                text(
                    """
                    INSERT INTO ai_search.provider_health_events
                        (provider_id, model_name, event_type, latency_ms, error_message)
                    SELECT id, :model_name, :event_type, :latency_ms, :error
                    FROM ai_search.ai_providers WHERE name = :provider_name
                    """
                ),
                {
                    "provider_name": entry.provider_name,
                    "model_name": entry.model_name,
                    "event_type": event_type,
                    "latency_ms": latency_ms,
                    "error": error,
                },
            )
            await self._session.commit()
        except Exception:  # noqa: BLE001 - best-effort boundary
            logger.warning("failed to record provider health event")

    # ---- public API ----

    async def generate(
        self,
        prompt: str,
        *,
        role: str = "chat",
        max_tokens: int | None = None,
        temperature: float = 0.7,
        **kwargs: Any,
    ) -> tuple[Completion, ModelEntry]:
        candidates = await self._candidates(role)
        if not candidates:
            raise AllModelsRateLimitedError(f"no enabled models/credentials for role '{role}'")

        attempted: set[str] = set()
        while True:
            entry = self._prefer_best(candidates)
            if entry is None or entry.key in attempted:
                raise AllModelsRateLimitedError(
                    "All AI models are rate-limited right now. Please try again in about a minute."
                )
            attempted.add(entry.key)

            provider = self._get_provider(entry)
            breaker = self._get_breaker(entry.provider_name)
            start = time.monotonic()
            try:
                completion = await breaker.call(
                    provider.generate,
                    entry.model_name,
                    prompt,
                    max_tokens=max_tokens,
                    temperature=temperature,
                    api_key=entry.api_key,
                    **kwargs,
                )
            except pybreaker.CircuitBreakerError:
                logger.warning("provider circuit open", provider=entry.provider_name)
                self._cool_down(entry)
                continue
            except Exception as exc:
                latency_ms = int((time.monotonic() - start) * 1000)
                await self._record_health(entry, "failure", latency_ms, str(exc)[:500])
                if is_retryable_provider_error(exc):
                    self._cool_down(entry)
                    continue
                raise

            latency_ms = int((time.monotonic() - start) * 1000)
            await self._record_health(entry, "success", latency_ms, None)
            return completion, entry

    async def stream_chat(
        self,
        messages: list[dict[str, str]],
        *,
        role: str = "chat",
        max_tokens: int | None = None,
        temperature: float = 0.7,
        **kwargs: Any,
    ) -> AsyncIterator[str]:
        """Stream tokens; rotates to the next candidate if the stream fails
        before producing any output."""
        candidates = await self._candidates(role)
        if not candidates:
            raise AllModelsRateLimitedError(f"no enabled models/credentials for role '{role}'")

        attempted: set[str] = set()
        last_exc: Exception | None = None
        while True:
            entry = self._prefer_best(candidates)
            if entry is None or entry.key in attempted:
                if last_exc:
                    raise last_exc
                raise AllModelsRateLimitedError(
                    "All AI models are rate-limited right now. Please try again in about a minute."
                )
            attempted.add(entry.key)

            provider = self._get_provider(entry)
            produced = False
            start = time.monotonic()
            try:
                agen = provider.stream(
                    entry.model_name,
                    messages,
                    max_tokens=max_tokens,
                    temperature=temperature,
                    api_key=entry.api_key,
                    **kwargs,
                )
                async for token in agen:
                    produced = True
                    yield token
                latency_ms = int((time.monotonic() - start) * 1000)
                await self._record_health(entry, "success", latency_ms, None)
                return
            except Exception as exc:
                latency_ms = int((time.monotonic() - start) * 1000)
                await self._record_health(entry, "failure", latency_ms, str(exc)[:500])
                last_exc = exc
                if produced:
                    raise  # mid-stream failure: cannot safely retry
                if is_retryable_provider_error(exc) or isinstance(
                    exc, pybreaker.CircuitBreakerError
                ):
                    self._cool_down(entry)
                    continue
                raise

    async def embed(
        self,
        texts: list[str],
        *,
        role: str = "embedding",
        batch_size: int = 64,
    ) -> list[list[float]]:
        """Embed texts with rotation across embedding-role candidates."""
        candidates = await self._candidates(role)
        if not candidates:
            raise AllModelsRateLimitedError(f"no enabled embedding models for role '{role}'")

        results: list[list[float]] = []
        for i in range(0, len(texts), batch_size):
            batch = texts[i : i + batch_size]
            results.extend(await self._embed_batch(batch, candidates))
        return results

    async def _embed_batch(
        self, batch: list[str], candidates: list[ModelEntry]
    ) -> list[list[float]]:
        attempted: set[str] = set()
        while True:
            entry = self._prefer_best(candidates)
            if entry is None or entry.key in attempted:
                raise AllModelsRateLimitedError("All embedding models are unavailable")
            attempted.add(entry.key)
            provider = self._get_provider(entry)
            try:
                return await provider.embed(entry.model_name, batch, api_key=entry.api_key)
            except Exception as exc:
                if is_retryable_provider_error(exc):
                    self._cool_down(entry)
                    continue
                raise
