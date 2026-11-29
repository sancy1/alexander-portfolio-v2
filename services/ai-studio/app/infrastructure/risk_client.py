"""Typed Risk Service client (S11) â€” POST /api/v1/risk/decisions + /events."""
from __future__ import annotations

import uuid
from typing import Any

import httpx
import pybreaker
import structlog
from tenacity import retry, retry_if_exception_type, stop_after_attempt, wait_exponential_jitter

from app.core.config import get_settings

logger = structlog.get_logger("risk_client")


class RiskServiceError(Exception):
    pass


class RiskServiceUnavailable(RiskServiceError):
    """Risk service down â€” generation callers MUST fail closed (deny)."""


class RiskClient:
    def __init__(self, base_url: str | None = None, api_key: str | None = None) -> None:
        settings = get_settings()
        self._base_url = (base_url or settings.risk_service_url).rstrip("/")
        self._api_key = api_key or settings.inter_service_api_key
        self._client = httpx.AsyncClient(
            base_url=self._base_url,
            timeout=httpx.Timeout(5.0),  # decisions budget: p99 < 50ms target, 5s hard cap
        )
        self._breaker = pybreaker.CircuitBreaker(fail_max=5, reset_timeout=60)

    def _headers(self) -> dict[str, str]:
        return {
            "X-Api-Key": self._api_key,
            "X-Correlation-Id": str(uuid.uuid4()),
            "Content-Type": "application/json",
        }

    @retry(
        retry=retry_if_exception_type((httpx.TransportError, RiskServiceUnavailable)),
        stop=stop_after_attempt(2),
        wait=wait_exponential_jitter(multiplier=0.1, max=1.0),
        reraise=True,
    )
    async def _request(self, method: str, path: str, **kwargs) -> httpx.Response:
        try:
            response = await self._breaker.call(self._client.request, method, path, **kwargs)
        except pybreaker.CircuitBreakerError as exc:
            raise RiskServiceUnavailable("risk-service circuit open") from exc
        except httpx.TransportError as exc:
            raise RiskServiceUnavailable(f"risk-service unreachable: {exc}") from exc

        if response.status_code >= 500:
            raise RiskServiceUnavailable(f"risk-service {response.status_code}")
        response.raise_for_status()
        return response

    async def decide(self, service: str, action: str, actor_id: str | None = None,
                     resource_id: str | None = None, signals: dict[str, Any] | None = None
                     ) -> dict[str, Any]:
        """POST /api/v1/risk/decisions â€” returns allow/throttle/challenge/quarantine/deny."""
        payload = {
            "service": service,
            "actorId": actor_id,
            "action": action,
            "resourceId": resource_id,
            "signals": signals,
        }
        r = await self._request("POST", "/api/v1/risk/decisions", json=payload,
                                headers=self._headers())
        return r.json()

    async def ingest_event(self, service: str, action: str, actor_id: str | None = None,
                           resource_id: str | None = None, signals: dict[str, Any] | None = None
                           ) -> None:
        """POST /api/v1/risk/events â€” fire-and-forget signal ingestion."""
        payload = {
            "service": service,
            "actorId": actor_id,
            "action": action,
            "resourceId": resource_id,
            "signals": signals,
        }
        try:
            await self._request("POST", "/api/v1/risk/events", json=payload,
                                headers=self._headers())
        except RiskServiceError:
            logger.warning("risk event ingestion failed (non-fatal)", action=action)

    async def aclose(self) -> None:
        await self._client.aclose()


_client: RiskClient | None = None


def get_risk_client() -> RiskClient:
    global _client
    if _client is None:
        _client = RiskClient()
    return _client
