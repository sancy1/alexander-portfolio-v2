"""In-memory sliding-window rate limiter (per client IP + route class)."""

from __future__ import annotations

import ipaddress
import time
from collections import defaultdict, deque

from fastapi import Request
from starlette.middleware.base import BaseHTTPMiddleware
from starlette.responses import JSONResponse

from app.core.config import get_settings


def _is_private_ip(ip: str) -> bool:
    try:
        addr = ipaddress.ip_address(ip)
    except ValueError:
        return False
    return addr.is_private or addr.is_loopback or addr.is_link_local


class RateLimiter:
    MAX_KEYS = 50_000

    def __init__(self) -> None:
        self._hits: dict[str, deque[float]] = defaultdict(deque)

    def allow(self, key: str, limit: int, window_seconds: float = 60.0) -> bool:
        now = time.monotonic()
        q = self._hits[key]
        while q and now - q[0] > window_seconds:
            q.popleft()
        if len(q) >= limit:
            return False
        q.append(now)
        self._evict_if_needed()
        return True

    def _evict_if_needed(self) -> None:
        if len(self._hits) <= self.MAX_KEYS:
            return
        for k in [k for k, v in self._hits.items() if not v]:
            del self._hits[k]
        if len(self._hits) > self.MAX_KEYS:
            for k in list(self._hits)[: len(self._hits) - self.MAX_KEYS]:
                del self._hits[k]


_limiter = RateLimiter()


def client_ip(request: Request) -> str:
    """Resolve client IP, trusting X-Forwarded-For only from private peers.

    Render/Cloudflare proxies connect from private addresses; direct internet
    clients cannot spoof XFF because their peer IP is public.
    """
    peer = request.client.host if request.client else ""
    if peer and _is_private_ip(peer):
        fwd = request.headers.get("x-forwarded-for")
        if fwd:
            return fwd.split(",")[0].strip()
        real = request.headers.get("x-real-ip")
        if real:
            return real.strip()
    return peer or "unknown"


class RateLimitMiddleware(BaseHTTPMiddleware):
    async def dispatch(self, request: Request, call_next):
        settings = get_settings()
        path = request.url.path

        if path.startswith("/api/v1/agent/chat"):
            limit = settings.rate_limit_chat_per_min
            bucket = "chat"
        elif path.startswith("/api/v1/knowledge"):
            limit = settings.rate_limit_knowledge_per_min
            bucket = "knowledge"
        elif path.startswith("/api/v1/search"):
            limit = settings.rate_limit_search_per_min
            bucket = "search"
        elif path.startswith(("/api/v1/", "/admin")):
            limit = settings.rate_limit_general_per_min
            bucket = "general"
        else:
            return await call_next(request)

        key = f"{bucket}:{client_ip(request)}"
        if not _limiter.allow(key, limit):
            return JSONResponse(
                status_code=429,
                content={
                    "error": "rate_limited",
                    "message": "Too many requests. Try again shortly.",
                },
            )
        return await call_next(request)
