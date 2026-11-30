"""Health endpoints."""

from __future__ import annotations

from fastapi import APIRouter, Depends
from sqlalchemy import text

from app.api.v1.dependencies import db_session
from app.core.config import get_settings

router = APIRouter(tags=["health"])


@router.get("/health")
async def health() -> dict:
    return {"status": "ok", "service": get_settings().service_name}


@router.get("/ready")
async def ready(session=Depends(db_session)) -> dict:
    await session.execute(text("SELECT 1"))
    return {"status": "ready"}
