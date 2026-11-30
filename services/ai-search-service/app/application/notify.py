"""Notification hook — emits events to notification-service (best-effort)."""
from __future__ import annotations

import uuid
from datetime import UTC, datetime
from typing import Any

import httpx
import structlog

from app.core.config import get_settings

logger = structlog.get_logger("notify")


async def emit_event(
    event_type: str,
    payload: dict[str, Any],
    *,
    user_id: str | None = None,
) -> None:
    """POST a CloudEvents-style envelope to notification-service /events/ingest."""
    settings = get_settings()
    if not settings.notification_service_url or not settings.inter_service_api_key:
        return
    envelope = {
        "eventId": str(uuid.uuid4()),
        "eventType": event_type,
        "sourceService": "ai-search-service",
        "timestamp": datetime.now(UTC).isoformat(),
        "version": "1.0",
        "userId": user_id,
        "payload": payload,
    }
    try:
        async with httpx.AsyncClient(timeout=10.0) as client:
            r = await client.post(
                f"{settings.notification_service_url.rstrip('/')}/api/v1/events/ingest",
                json=envelope,
                headers={"X-Api-Key": settings.inter_service_api_key},
            )
            if r.status_code >= 400:
                logger.warning("notification ingest rejected", status=r.status_code)
    except Exception as exc:  # noqa: BLE001 - best-effort boundary
        logger.warning("notification emit failed", error=str(exc))
