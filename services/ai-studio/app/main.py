"""AI Studio - FastAPI application entrypoint (S03)."""

from __future__ import annotations

import asyncio
import os
from contextlib import asynccontextmanager

from fastapi import Depends, FastAPI
from fastapi.middleware.cors import CORSMiddleware

from app.api.v1.dependencies.auth import AuthUser
from app.api.v1.routes import (
    admin,
    assist,
    automations,
    byok,
    custom_models,
    health,
    jobs,
    outbox,
    prompts,
    usage,
)
from app.api.v1.routes import automation_plans as plan_routes
from app.api.v1.routes import images as image_routes
from app.api.v1.routes import settings as user_settings_routes
from app.api.v1.routes import voice as voice_routes
from app.api.v1.routes.admin import _require_admin as _admin_user
from app.core.config import get_settings
from app.core.logging import configure_logging, get_logger
from app.core.metrics import metrics
from app.core.middleware import CorrelationMiddleware
from app.core.ratelimit import RateLimitMiddleware
from app.infrastructure.database import dispose_engine
from workers import (
    automation_worker,
    blog_index_worker,
    cleanup_worker,
    generation_worker,
    usage_reconciliation_worker,
)

settings = get_settings()
configure_logging(settings.log_level)
logger = get_logger("ai-studio")


@asynccontextmanager
async def lifespan(app: FastAPI):
    logger.info("ai-studio starting", port=settings.port)
    stop = asyncio.Event()
    tasks = []
    try:
        if settings.ai_run_workers:
            # Worker skeletons start as no-op loops; real work lands in S15+.
            for w in (
                generation_worker,
                automation_worker,
                usage_reconciliation_worker,
                cleanup_worker,
                blog_index_worker,
            ):
                tasks.append(asyncio.create_task(w.run(stop)))
        yield
    finally:
        stop.set()
        for t in tasks:
            t.cancel()
        await dispose_engine()
        logger.info("ai-studio stopped")


app = FastAPI(
    title="AI Studio API",
    version="0.1.0",
    docs_url=None,
    redoc_url=None,
    lifespan=lifespan,
)

app.add_middleware(CorrelationMiddleware)
app.add_middleware(RateLimitMiddleware)

# CORS origins from env (comma-separated), secure default: none.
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
app.include_router(outbox.router)
app.include_router(byok.router)
app.include_router(custom_models.router)
app.include_router(usage.router)
app.include_router(jobs.router)
app.include_router(automations.router)
app.include_router(admin.router)
app.include_router(assist.router)
app.include_router(prompts.router)
app.include_router(user_settings_routes.router)
app.include_router(image_routes.router)
app.include_router(plan_routes.router)
app.include_router(voice_routes.router)


@app.get("/api/v1/ai/metrics")
async def ai_metrics(_admin: AuthUser = Depends(_admin_user)):
    """Process-local metrics snapshot (S19 observability) — admin only."""
    return metrics.snapshot()


@app.get("/openapi/v1.json", include_in_schema=False)
async def openapi_v1(_admin: AuthUser = Depends(_admin_user)):
    return app.openapi()
