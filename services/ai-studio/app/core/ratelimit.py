"""Per-user sliding-window rate limit for AI endpoints (S19).

In-memory, per-process. Limit via AI_RATE_LIMIT_PER_MIN (default 120).
Only applies to authenticated /api/v1/ai/* mutating routes.

Keying: authenticated callers are bucketed by JWT subject (user_id), so
limits are per-user regardless of proxy topology. Unauthenticated or
invalid-token requests fall back to client IP (they will 401 downstream
anyway, but the bucket still absorbs abuse).
"""

from __future__ import annotations

import os
import time
from collections import defaultdict, deque

from starlette.middleware.base import BaseHTTPMiddleware
from starlette.responses import JSONResponse

from app.core.jwt import JwtValidationError, validate_token


class RateLimitMiddleware(BaseHTTPMiddleware):
    def __init__(self, app, limit_per_minute: int | None = None) -> None:
        super().__init__(app)
        self._limit = limit_per_minute or int(os.environ.get("AI_RATE_LIMIT_PER_MIN", "120"))
        self._hits: dict[str, deque[float]] = defaultdict(deque)

    async def dispatch(self, request, call_next):
        path = request.url.path
        if not (
            path.startswith("/api/v1/ai/") and request.method in ("POST", "PUT", "PATCH", "DELETE")
        ):
            return await call_next(request)

        # Identify caller: JWT sub when a valid token is present, else IP.
        # (Auth runs in route dependencies, so request.state.user is never
        # populated here — decode the token directly.)
        key = self._caller_key(request)

        now = time.monotonic()
        window = self._hits[key]
        while window and now - window[0] > 60:
            window.popleft()
        if len(window) >= self._limit:
            return JSONResponse(
                status_code=429,
                content={
                    "detail": {
                        "code": "RATE_LIMITED",
                        "message": f"rate limit {self._limit}/min exceeded",
                    }
                },
                headers={"Retry-After": "60"},
            )
        window.append(now)
        return await call_next(request)

    @staticmethod
    def _caller_key(request) -> str:
        """Return a stable per-caller key: JWT sub when valid, else client IP."""
        token: str | None = None
        headers = getattr(request, "headers", None)
        auth = headers.get("authorization", "") if headers is not None else ""
        if auth.lower().startswith("bearer "):
            token = auth[7:].strip()
        if not token:
            cookies = getattr(request, "cookies", None)
            if cookies is not None:
                token = cookies.get("access_token")
        if token:
            try:
                user = validate_token(token)
                return f"user:{user.user_id}"
            except JwtValidationError:
                pass
        client = getattr(request, "client", None)
        return f"ip:{client.host if client else 'anon'}"
