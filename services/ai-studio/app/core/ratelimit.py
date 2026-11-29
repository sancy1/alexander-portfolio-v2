"""Per-user sliding-window rate limit for AI endpoints (S19).

In-memory, per-process. Limit via AI_RATE_LIMIT_PER_MIN (default 120).
Only applies to authenticated /api/v1/ai/* mutating routes.
"""
from __future__ import annotations

import os
import time
from collections import defaultdict, deque

from starlette.middleware.base import BaseHTTPMiddleware
from starlette.responses import JSONResponse


class RateLimitMiddleware(BaseHTTPMiddleware):
    def __init__(self, app, limit_per_minute: int | None = None) -> None:
        super().__init__(app)
        self._limit = limit_per_minute or int(os.environ.get("AI_RATE_LIMIT_PER_MIN", "120"))
        self._hits: dict[str, deque[float]] = defaultdict(deque)

    async def dispatch(self, request, call_next):
        path = request.url.path
        if not (path.startswith("/api/v1/ai/") and request.method in ("POST", "PUT", "PATCH", "DELETE")):
            return await call_next(request)

        # Identify caller: JWT sub if present, else IP
        user = getattr(request.state, "user", None)
        key = str(getattr(user, "user_id", None) or request.client.host if request.client else "anon")

        now = time.monotonic()
        window = self._hits[key]
        while window and now - window[0] > 60:
            window.popleft()
        if len(window) >= self._limit:
            return JSONResponse(
                status_code=429,
                content={"detail": {"code": "RATE_LIMITED",
                                    "message": f"rate limit {self._limit}/min exceeded"}},
                headers={"Retry-After": "60"},
            )
        window.append(now)
        return await call_next(request)
