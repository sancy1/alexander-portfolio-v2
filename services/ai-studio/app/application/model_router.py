"""Model router (S12) — primary→secondary→fallback per role, circuit breaker per provider."""
from __future__ import annotations

import time
from dataclasses import dataclass
from typing import Any

import pybreaker
import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.domain.providers.base import Completion, Provider
from app.infrastructure.providers.anthropic import AnthropicProvider
from app.infrastructure.providers.fake import FakeProvider
from app.infrastructure.providers.openai_compat import OpenAICompatProvider

logger = structlog.get_logger("model_router")


class AllProvidersFailedError(Exception):
    """Every candidate model failed — caller maps to 503."""


@dataclass
class ModelEntry:
    provider_name: str
    model_name: str
    role: str
    context_window: int
    priority: int
    adapter: str
    base_url: str | None


class ModelRouter:
    """Routes generation requests across the ai_models catalogue."""

    def __init__(self, session: AsyncSession, api_keys: dict[str, str] | None = None) -> None:
        self._session = session
        self._api_keys = api_keys or {}
        self._breakers: dict[str, pybreaker.CircuitBreaker] = {}
        self._providers: dict[str, Provider] = {}

    def _get_breaker(self, provider_name: str) -> pybreaker.CircuitBreaker:
        if provider_name not in self._breakers:
            self._breakers[provider_name] = pybreaker.CircuitBreaker(
                fail_max=3, reset_timeout=60, name=f"provider:{provider_name}"
            )
        return self._breakers[provider_name]

    def _get_provider(self, entry: ModelEntry) -> Provider:
        key = f"{entry.provider_name}:{entry.model_name}"
        if key not in self._providers:
            api_key = self._api_keys.get(entry.provider_name)
            if entry.adapter == "anthropic":
                self._providers[key] = AnthropicProvider(api_key=api_key)
            elif entry.adapter == "fake":
                self._providers[key] = FakeProvider()
            else:
                self._providers[key] = OpenAICompatProvider(
                    base_url=entry.base_url or "https://api.openai.com/v1",
                    api_key=api_key,
                )
        return self._providers[key]

    async def _candidates(self, role: str = "primary") -> list[ModelEntry]:
        rows = (
            await self._session.execute(
                text(
                    """
                    SELECT p.name AS provider_name, m.model_name, m.role,
                           m.context_window, m.priority, p.adapter, p.base_url
                    FROM ai_studio.ai_models m
                    JOIN ai_studio.ai_providers p ON p.id = m.provider_id
                    WHERE m.enabled AND p.enabled AND m.role = :role
                    ORDER BY m.priority
                    """
                ),
                {"role": role},
            )
        ).mappings().all()
        return [
            ModelEntry(
                provider_name=r["provider_name"], model_name=r["model_name"],
                role=r["role"], context_window=r["context_window"],
                priority=r["priority"], adapter=r["adapter"], base_url=r["base_url"],
            )
            for r in rows
        ]

    async def generate(
        self, prompt: str, *, role: str = "primary",
        max_tokens: int | None = None, temperature: float = 0.7,
        api_key: str | None = None, **kwargs: Any,
    ) -> tuple[Completion, ModelEntry]:
        """Try candidates in priority order; return first success."""
        candidates = await self._candidates(role)
        if not candidates:
            raise AllProvidersFailedError(f"no enabled models for role '{role}'")

        last_error: Exception | None = None
        for entry in candidates:
            provider = self._get_provider(entry)
            breaker = self._get_breaker(entry.provider_name)
            start = time.monotonic()
            try:
                completion = await breaker.call(
                    provider.generate, entry.model_name, prompt,
                    max_tokens=max_tokens, temperature=temperature,
                    api_key=api_key, **kwargs,
                )
                latency_ms = int((time.monotonic() - start) * 1000)
                await self._record_health(entry, "success", latency_ms, None)
                return completion, entry
            except pybreaker.CircuitBreakerError:
                logger.warning("provider circuit open", provider=entry.provider_name)
                last_error = AllProvidersFailedError(f"{entry.provider_name} circuit open")
            except Exception as exc:  # noqa: BLE001 — try next candidate
                latency_ms = int((time.monotonic() - start) * 1000)
                await self._record_health(entry, "failure", latency_ms, str(exc)[:500])
                logger.warning("provider call failed", provider=entry.provider_name,
                               model=entry.model_name, error=str(exc)[:200])
                last_error = exc

        raise AllProvidersFailedError(f"all providers failed for role '{role}': {last_error}")

    async def _record_health(self, entry: ModelEntry, event_type: str,
                             latency_ms: int | None, error: str | None) -> None:
        try:
            await self._session.execute(
                text(
                    """
                    INSERT INTO ai_studio.provider_health_events
                        (provider_id, model_name, event_type, latency_ms, error_message)
                    SELECT id, :model_name, :event_type, :latency_ms, :error
                    FROM ai_studio.ai_providers WHERE name = :provider_name
                    """
                ),
                {
                    "provider_name": entry.provider_name, "model_name": entry.model_name,
                    "event_type": event_type, "latency_ms": latency_ms, "error": error,
                },
            )
            await self._session.commit()
        except Exception:  # noqa: BLE001 — health recording must not break generation
            logger.warning("failed to record provider health event")
