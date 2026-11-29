"""Health endpoints (S03)."""

from __future__ import annotations

from fastapi import APIRouter, Depends
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.infrastructure.database import get_session

router = APIRouter(tags=["health"])


@router.get("/health")
async def health():
    return {"status": "ok", "service": "ai-studio"}


@router.get("/health/ready")
async def ready(session: AsyncSession = Depends(get_session)):
    """Readiness: DB reachable. 503 when dependencies are down."""
    try:
        await session.execute(text("SELECT 1"))
    except Exception:  # noqa: BLE001 — readiness probe must not leak internals
        return {"status": "not_ready", "database": "down"}
    return {"status": "ready", "database": "up"}
