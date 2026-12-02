"""AI Search Service — FastAPI application entrypoint."""

from __future__ import annotations

import asyncio
import os
from contextlib import asynccontextmanager
from pathlib import Path

from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import FileResponse
from starlette.middleware.base import BaseHTTPMiddleware
from starlette.requests import Request
from starlette.responses import Response

from app.api.v1.routes import (
    actions,
    admin,
    agent,
    analytics,
    events,
    health,
    integrations,
    knowledge,
    learning,
    mcp,
    registry,
    search,
)
from app.core.config import get_settings
from app.core.logging import configure_logging, get_logger
from app.core.ratelimit import RateLimitMiddleware
from app.infrastructure.database import dispose_engine
from workers import indexer

settings = get_settings()
configure_logging(settings.log_level)
logger = get_logger("ai-search-service")

STATIC_DIR = Path(__file__).parent / "static"


@asynccontextmanager
async def lifespan(app: FastAPI):
    logger.info("ai-search-service starting", port=settings.port)
    stop = asyncio.Event()
    tasks = []
    if settings.ai_run_workers:
        tasks.append(asyncio.create_task(indexer.run(stop)))
    else:
        logger.info("in-process indexer disabled (AI_RUN_WORKERS=false)")
    try:
        yield
    finally:
        stop.set()
        for t in tasks:
            t.cancel()
        await dispose_engine()
        logger.info("ai-search-service stopped")


app = FastAPI(
    title="AI Search Service API",
    version="0.1.0",
    docs_url=None,
    redoc_url=None,
    lifespan=lifespan,
)


class SecurityHeadersMiddleware(BaseHTTPMiddleware):
    async def dispatch(self, request: Request, call_next) -> Response:
        response = await call_next(request)
        response.headers.setdefault("X-Content-Type-Options", "nosniff")
        response.headers.setdefault("X-Frame-Options", "DENY")
        response.headers.setdefault("Referrer-Policy", "strict-origin-when-cross-origin")
        response.headers.setdefault(
            "Content-Security-Policy",
            "default-src 'self'; script-src 'self' 'unsafe-inline'; "
            "style-src 'self' 'unsafe-inline'; img-src 'self' data: https:; "
            "connect-src 'self'",
        )
        return response


class TracingMiddleware(BaseHTTPMiddleware):
    """Bind a request id to structlog context and echo it back (feature 11.1)."""

    async def dispatch(self, request: Request, call_next) -> Response:
        import uuid as _uuid

        import structlog

        request_id = request.headers.get("x-request-id") or str(_uuid.uuid4())
        structlog.contextvars.clear_contextvars()
        structlog.contextvars.bind_contextvars(
            request_id=request_id, path=request.url.path, method=request.method
        )
        response = await call_next(request)
        response.headers["X-Request-Id"] = request_id
        structlog.contextvars.clear_contextvars()
        return response


app.add_middleware(RateLimitMiddleware)
app.add_middleware(SecurityHeadersMiddleware)
app.add_middleware(TracingMiddleware)

_cors = os.environ.get("CORS_ALLOWED_ORIGINS", "")
if _cors:
    app.add_middleware(
        CORSMiddleware,
        allow_origins=[o.strip() for o in _cors.split(",") if o.strip()],
        allow_credentials=True,
        allow_methods=["GET", "POST", "PUT", "DELETE", "PATCH"],
        allow_headers=["Authorization", "Content-Type", "X-Correlation-Id", "X-Api-Key"],
    )

app.include_router(health.router)
app.include_router(search.router)
app.include_router(agent.router)
app.include_router(actions.router)
app.include_router(knowledge.router)
app.include_router(admin.router)
app.include_router(registry.router)
app.include_router(mcp.router)
app.include_router(events.router)
app.include_router(integrations.router)
app.include_router(analytics.router)
app.include_router(learning.router)


@app.get("/widget.js", include_in_schema=False)
async def widget_js():
    """Embeddable search widget (vanilla JS, no build step)."""
    return FileResponse(STATIC_DIR / "widget.js", media_type="application/javascript")


@app.get("/admin", include_in_schema=False)
async def admin_page():
    """Minimal admin console for provider/model/source management."""
    return FileResponse(STATIC_DIR / "admin.html", media_type="text/html")
