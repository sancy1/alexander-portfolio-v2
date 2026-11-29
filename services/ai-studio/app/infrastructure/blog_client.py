"""Typed Blog Service client (S11).

Mirrors Portfolio.Resilience behaviour: tenacity retry+jitter, pybreaker
circuit breaker, timeout budgets, X-Api-Key + X-Correlation-Id headers.
"""

from __future__ import annotations

import uuid
from datetime import UTC
from typing import Any

import httpx
import pybreaker
import structlog
from tenacity import retry, retry_if_exception_type, stop_after_attempt, wait_exponential_jitter

from app.core.config import get_settings

logger = structlog.get_logger("blog_client")


class BlogServiceError(Exception):
    """Blog service call failed."""


class BlogServiceUnavailable(BlogServiceError):
    """Circuit open or repeated failures â€” callers fail closed."""


class BlogClient:
    def __init__(self, base_url: str | None = None, api_key: str | None = None) -> None:
        settings = get_settings()
        self._base_url = (base_url or settings.blog_service_url).rstrip("/")
        self._api_key = api_key or settings.inter_service_api_key
        self._client = httpx.AsyncClient(
            base_url=self._base_url,
            timeout=httpx.Timeout(settings.request_timeout_seconds),
        )
        self._breaker = pybreaker.CircuitBreaker(
            fail_max=5,
            reset_timeout=60,
            exclude=[httpx.HTTPStatusError],
        )

    def _headers(self, correlation_id: str | None = None) -> dict[str, str]:
        return {
            "X-Api-Key": self._api_key,
            "X-Correlation-Id": correlation_id or str(uuid.uuid4()),
            "Content-Type": "application/json",
        }

    @retry(
        retry=retry_if_exception_type((httpx.TransportError, BlogServiceUnavailable)),
        stop=stop_after_attempt(3),
        wait=wait_exponential_jitter(multiplier=0.2, max=2.0),
        reraise=True,
    )
    async def _request(self, method: str, path: str, **kwargs) -> httpx.Response:
        try:
            response = await self._breaker.call(self._client.request, method, path, **kwargs)
        except pybreaker.CircuitBreakerError as exc:
            raise BlogServiceUnavailable("blog-service circuit open") from exc
        except httpx.TransportError as exc:
            raise BlogServiceUnavailable(f"blog-service unreachable: {exc}") from exc

        if response.status_code >= 500:
            raise BlogServiceUnavailable(f"blog-service {response.status_code}")
        response.raise_for_status()
        return response

    # ---- typed endpoints (S10 contract) ----

    async def get_content(self, post_id: str, user_id: str | None = None) -> dict[str, Any]:
        """GET /internal/v1/content/{postId}?user_id= â€” published or own drafts."""
        params = {"user_id": user_id} if user_id else None
        r = await self._request(
            "GET", f"/internal/v1/content/{post_id}", params=params, headers=self._headers()
        )
        return r.json()

    async def create_draft(self, payload: dict[str, Any]) -> dict[str, Any]:
        """POST /internal/v1/drafts â€” idempotent via job_id."""
        r = await self._request(
            "POST", "/internal/v1/drafts", json=payload, headers=self._headers()
        )
        return r.json()

    async def schedule_post(self, post_id: str, scheduled_at) -> dict[str, Any]:
        """POST /internal/v1/posts/{id}/schedule — schedule a draft (S39)."""
        if scheduled_at.tzinfo is None:
            scheduled_at = scheduled_at.replace(tzinfo=UTC)
        resp = await self._client.post(
            f"/internal/v1/posts/{post_id}/schedule",
            json={"scheduled_at": scheduled_at.isoformat()},
        )
        resp.raise_for_status()
        return resp.json()

    async def get_post_status(self, post_id: str) -> dict[str, Any]:
        """GET /internal/v1/posts/{id}/status â€” reconciliation."""
        r = await self._request(
            "GET", f"/internal/v1/posts/{post_id}/status", headers=self._headers()
        )
        return r.json()

    # ---- S32: outbox consumer + published index ----

    async def get_outbox_pending(self, consumer: str, limit: int = 50) -> list[dict[str, Any]]:
        """GET /api/v1/outbox/pending?consumer=X — unprocessed events for this consumer."""
        r = await self._request(
            "GET",
            "/api/v1/outbox/pending",
            params={"consumer": consumer, "limit": limit},
            headers=self._headers(),
        )
        return r.json().get("messages", [])

    async def ack_outbox(self, consumer: str, message_ids: list[str]) -> dict[str, Any]:
        """POST /api/v1/outbox/ack — mark events processed for this consumer."""
        r = await self._request(
            "POST",
            "/api/v1/outbox/ack",
            json={"consumer": consumer, "messageIds": message_ids},
            headers=self._headers(),
        )
        return r.json()

    async def list_published_posts(self, limit: int = 500, offset: int = 0) -> list[dict[str, Any]]:
        """GET /internal/v1/posts/published — paged id+updated_at listing."""
        r = await self._request(
            "GET",
            "/internal/v1/posts/published",
            params={"limit": limit, "offset": offset},
            headers=self._headers(),
        )
        return r.json().get("posts", [])

    async def list_media(
        self, user_id: str, q: str | None = None, limit: int = 50
    ) -> list[dict[str, Any]]:
        """GET /internal/v1/media?user_id=&q= — user's media library (S37)."""
        params: dict[str, Any] = {"user_id": user_id, "limit": limit}
        if q:
            params["q"] = q
        r = await self._request("GET", "/internal/v1/media", params=params, headers=self._headers())
        return r.json().get("items", [])

    async def import_media(
        self,
        user_id: str,
        content: bytes,
        filename: str,
        content_type: str,
        alt_text: str | None = None,
        post_id: str | None = None,
    ) -> dict[str, Any]:
        """POST /internal/v1/media/import — push image bytes to Blog media library (S37)."""
        headers = {k: v for k, v in self._headers().items() if k != "Content-Type"}
        data: dict[str, str] = {"user_id": user_id}
        if alt_text:
            data["alt_text"] = alt_text
        if post_id:
            data["post_id"] = post_id
        r = await self._request(
            "POST",
            "/internal/v1/media/import",
            data=data,
            files={"file": (filename, content, content_type)},
            headers=headers,
        )
        return r.json()

    async def aclose(self) -> None:
        await self._client.aclose()


_client: BlogClient | None = None


def get_blog_client() -> BlogClient:
    global _client
    if _client is None:
        _client = BlogClient()
    return _client
