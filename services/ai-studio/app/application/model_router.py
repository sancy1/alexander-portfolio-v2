"""Cooldown model rotation (provider-agnostic) — generalizes the Groq
fallback-queue pattern to any provider/model in the ai_models catalogue.

A model that returns a retryable error (HTTP 429/503/404 or a rate-limit
message) enters a cooldown; each request prefers the earliest-priority
model whose cooldown has expired, so the primary is reclaimed automatically
once its window resets. Cooldown state is in-memory per process.
"""

from __future__ import annotations

import os
import time
from dataclasses import dataclass, field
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

_RETRYABLE_STATUSES = {429, 503, 404}


def is_retryable_provider_error(exc: BaseException) -> bool:
    """429 rate-limit, 503 capacity, 404 model-removed → rotate. Else fail fast."""
    status = getattr(exc, "status_code", None)
    if status is None:
        status = getattr(getattr(exc, "response", None), "status_code", None)
    if status in _RETRYABLE_STATUSES:
        return True
    msg = str(exc).lower()
    return "429" in msg or "rate limit" in msg or "rate_limit" in msg


class AllModelsRateLimitedError(Exception):
    """Every candidate is cooling down — caller maps to 503."""


@dataclass
class ModelEntry:
    provider_name: str
    model_name: str
    role: str
    context_window: int
    priority: int
    adapter: str
    base_url: str | None
    model_kwargs: dict[str, Any] = field(default_factory=dict)
    custom: bool = False  # user-supplied provider (key resolved per-user)
    api_key: str | None = field(default=None, repr=False)  # BYOK plaintext, memory only

    @property
    def key(self) -> str:
        return f"{self.provider_name}:{self.model_name}"


class ModelRouter:
    """Routes generation across ai_models with cooldown rotation + circuit breakers."""

    def __init__(
        self,
        session: AsyncSession,
        api_keys: dict[str, str] | None = None,
        cooldown_seconds: float | None = None,
        user_id: Any = None,  # uuid.UUID | None — enables user model groups
        custom_service: Any = None,  # CustomProviderService | None
        include_admin_models: bool = False,  # admin JWT -> sees visibility='admin' models
    ) -> None:
        self._session = session
        self._api_keys = api_keys or {}
        self._user_id = user_id
        self._custom_service = custom_service
        self._include_admin_models = include_admin_models
        self._cooldown_secs = (
            cooldown_seconds
            if cooldown_seconds is not None
            else float(os.environ.get("MODEL_COOLDOWN_SECONDS", "60"))
        )
        self._breakers: dict[str, pybreaker.CircuitBreaker] = {}
        self._providers: dict[str, Provider] = {}
        self._cooldowns: dict[str, float] = {}  # model key -> cooldown expiry (epoch)

    # ---- internals ----

    def _get_breaker(self, provider_name: str) -> pybreaker.CircuitBreaker:
        if provider_name not in self._breakers:
            self._breakers[provider_name] = pybreaker.CircuitBreaker(
                fail_max=3, reset_timeout=60, name=f"provider:{provider_name}"
            )
        return self._breakers[provider_name]

    def _get_provider(self, entry: ModelEntry) -> Provider:
        if entry.key not in self._providers:
            api_key = entry.api_key or self._api_keys.get(entry.provider_name)
            if entry.adapter == "anthropic":
                self._providers[entry.key] = AnthropicProvider(api_key=api_key)
            elif entry.adapter == "fake":
                self._providers[entry.key] = FakeProvider()
            else:
                self._providers[entry.key] = OpenAICompatProvider(
                    base_url=entry.base_url or "https://api.openai.com/v1",
                    api_key=api_key,
                )
        return self._providers[entry.key]

    async def _user_candidates(self, role: str) -> list[ModelEntry]:
        """User-supplied model groups merged into the rotation queue."""
        if not self._user_id or not self._custom_service:
            return []
        from sqlalchemy import select as sa_select

        from app.domain.models import UserAIModel, UserAIProvider

        result = await self._session.execute(
            sa_select(UserAIModel, UserAIProvider)
            .join(UserAIProvider, UserAIProvider.id == UserAIModel.user_provider_id)
            .where(
                UserAIModel.user_id == self._user_id,
                UserAIModel.role == role,
                UserAIModel.enabled.is_(True),
                UserAIProvider.status == "active",
            )
            .order_by(UserAIModel.priority)
        )
        entries: list[ModelEntry] = []
        for model, provider in result.all():
            api_key = await self._custom_service.get_key_for_generation(
                self._user_id, provider.name
            )
            entries.append(
                ModelEntry(
                    provider_name=f"user:{provider.name}",
                    model_name=model.model_name,
                    role=model.role,
                    context_window=model.context_window,
                    priority=model.priority,
                    adapter=provider.adapter,
                    base_url=provider.base_url,
                    model_kwargs=model.model_kwargs or {},
                    custom=True,
                    api_key=api_key,
                )
            )
        return entries

    def _eligible(self, entry: ModelEntry, now: float) -> bool:
        """Cooldown expired AND provider circuit not open."""
        if self._cooldowns.get(entry.key, 0.0) > now:
            return False
        breaker = self._get_breaker(entry.provider_name)
        return breaker.current_state == "closed"

    def _prefer_best(self, candidates: list[ModelEntry]) -> ModelEntry | None:
        """Earliest-priority candidate whose cooldown has expired."""
        now = time.time()
        for entry in candidates:
            if self._eligible(entry, now):
                return entry
        return None

    def _cool_down(self, entry: ModelEntry) -> None:
        self._cooldowns[entry.key] = time.time() + self._cooldown_secs
        logger.warning(
            "model entered cooldown",
            model=entry.key,
            cooldown_seconds=self._cooldown_secs,
        )

    async def _candidates(self, role: str = "primary") -> list[ModelEntry]:
        platform = await self._platform_candidates(role)
        user = await self._user_candidates(role)
        # S35 BYOK rule: when the user has their own models, platform-funded
        # models are only eligible if they explicitly opted in.
        if user and self._user_id and not await self._platform_fallback_allowed():
            platform = []
        # Merge platform + user groups; lower priority number = tried first
        return sorted(platform + user, key=lambda e: e.priority)

    async def _platform_fallback_allowed(self) -> bool:
        """user_ai_settings.allow_platform_fallback — default false (BYOK safe)."""
        if not self._user_id:
            return True  # no user context (internal calls) — platform allowed
        try:
            row = (
                await self._session.execute(
                    text(
                        "SELECT allow_platform_fallback FROM ai_studio.user_ai_settings WHERE user_id = :u"
                    ),
                    {"u": self._user_id},
                )
            ).first()
            if row is None:
                return False  # BYOK user without explicit opt-in → no platform fallback
            return bool(row[0])
        except Exception:  # noqa: BLE001 — settings table may not exist pre-migration
            return True

    async def _platform_enabled(self) -> bool:
        """Admin kill-switch: platform_models_enabled=false forces BYOK-only."""
        try:
            row = (
                await self._session.execute(
                    text(
                        "SELECT value FROM ai_studio.ai_settings WHERE key = 'platform_models_enabled'"
                    )
                )
            ).first()
            if row is None:
                return True
            value = row[0]
            if isinstance(value, bool):
                return value
            if isinstance(value, str):
                return value.lower() in ("true", "1", "yes")
            return bool(value)
        except Exception:  # noqa: BLE001 — settings table may not exist pre-migration
            return True

    async def _platform_candidates(self, role: str) -> list[ModelEntry]:
        if not await self._platform_enabled():
            logger.info("platform models disabled by admin — BYOK only")
            return []
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                    SELECT p.name AS provider_name, m.model_name, m.role,
                           m.context_window, m.priority, p.adapter, p.base_url,
                           m.model_kwargs
                    FROM ai_studio.ai_models m
                    JOIN ai_studio.ai_providers p ON p.id = m.provider_id
                    WHERE m.enabled AND p.enabled AND m.role = :role
                      AND (m.visibility = 'platform' OR :include_admin)
                    ORDER BY m.priority
                    """
                    ),
                    {"role": role, "include_admin": self._include_admin_models},
                )
            )
            .mappings()
            .all()
        )
        return [
            ModelEntry(
                provider_name=r["provider_name"],
                model_name=r["model_name"],
                role=r["role"],
                context_window=r["context_window"],
                priority=r["priority"],
                adapter=r["adapter"],
                base_url=r["base_url"],
                model_kwargs=(r["model_kwargs"] or {}) if "model_kwargs" in r else {},
            )
            for r in rows
        ]

    # ---- public API ----

    async def generate(
        self,
        prompt: str,
        *,
        role: str = "primary",
        max_tokens: int | None = None,
        temperature: float = 0.7,
        api_key: str | None = None,
        **kwargs: Any,
    ) -> tuple[Completion, ModelEntry]:
        """Rotate across candidates until one succeeds or all are cooling."""
        candidates = await self._candidates(role)
        if not candidates:
            raise AllModelsRateLimitedError(f"no enabled models for role '{role}'")

        attempted: set[str] = set()
        while True:
            entry = self._prefer_best(candidates)
            if entry is None:
                raise AllModelsRateLimitedError(
                    "All AI models are rate-limited right now. Please try again in about a minute."
                )
            if entry.key in attempted:
                # Every eligible model already failed this call — nothing left to try
                raise AllModelsRateLimitedError(
                    "All AI models are rate-limited right now. Please try again in about a minute."
                )
            attempted.add(entry.key)

            provider = self._get_provider(entry)
            breaker = self._get_breaker(entry.provider_name)
            call_kwargs = {**entry.model_kwargs, **kwargs}
            start = time.monotonic()
            try:
                completion = await breaker.call(
                    provider.generate,
                    entry.model_name,
                    prompt,
                    max_tokens=max_tokens,
                    temperature=temperature,
                    api_key=api_key or entry.api_key,
                    **call_kwargs,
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
                raise  # non-retryable (400/auth/network) fails fast

            latency_ms = int((time.monotonic() - start) * 1000)
            await self._record_health(entry, "success", latency_ms, None)
            return completion, entry

    async def _record_health(
        self, entry: ModelEntry, event_type: str, latency_ms: int | None, error: str | None
    ) -> None:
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
                    "provider_name": entry.provider_name,
                    "model_name": entry.model_name,
                    "event_type": event_type,
                    "latency_ms": latency_ms,
                    "error": error,
                },
            )
            await self._session.commit()
        except Exception:  # noqa: BLE001 — health recording must not break generation
            logger.warning("failed to record provider health event")
