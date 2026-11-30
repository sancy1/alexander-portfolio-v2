"""Signed business-event receiver (blueprint 5.5, feature 7.5).

Businesses POST CloudEvents-style payloads signed with HMAC-SHA256 over
"timestamp.body". Verification uses the raw body; event_id dedup makes retries
safe; handlers run inline (fast) and mark events processed.
"""

from __future__ import annotations

import hashlib
import hmac
import json
import time
from typing import Any

import structlog
from fastapi import APIRouter, Depends, Header, HTTPException, Request
from sqlalchemy import text
from sqlalchemy.exc import IntegrityError
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies import TENANT, db_session
from app.core.config import get_settings

router = APIRouter(prefix="/api/v1/events", tags=["events"])
logger = structlog.get_logger("events")

MAX_SKEW_SECONDS = 300


def _verify_signature(secret: str, timestamp: str, body: bytes, signature: str) -> bool:
    expected = hmac.new(
        secret.encode(), f"{timestamp}.".encode() + body, hashlib.sha256
    ).hexdigest()
    return hmac.compare_digest(f"sha256={expected}", signature)


async def _handle_content_deleted(session: AsyncSession, tenant: str, data: dict) -> None:
    external_id = data.get("external_id")
    if not external_id:
        return
    await session.execute(
        text("DELETE FROM ai_search.documents WHERE tenant_id=:t AND external_id=:e"),
        {"t": tenant, "e": str(external_id)},
    )


async def _handle_content_changed(session: AsyncSession, tenant: str, data: dict) -> None:
    """Mark the document stale so the next sync re-fetches it (feature 4.5)."""
    external_id = data.get("external_id")
    if not external_id:
        return
    await session.execute(
        text(
            "UPDATE ai_search.documents SET governance_flags = "
            "array_append(governance_flags, 'stale') "
            "WHERE tenant_id=:t AND external_id=:e AND NOT ('stale' = ANY(governance_flags))"
        ),
        {"t": tenant, "e": str(external_id)},
    )


async def _handle_schema_updated(session: AsyncSession, tenant: str, data: dict) -> None:
    """Invalidate cached API specs so the next registry sync re-fetches."""
    service = data.get("service") or data.get("source")
    if service:
        await session.execute(
            text(
                "UPDATE ai_search.integration_services SET health_status='unknown' "
                "WHERE tenant_id=:t AND name=:s"
            ),
            {"t": tenant, "s": str(service)},
        )


async def _handle_permission_changed(session: AsyncSession, tenant: str, _data: dict) -> None:
    """Permission changes invalidate the permission-keyed answer cache."""
    await session.execute(
        text("DELETE FROM ai_search.answer_cache WHERE tenant_id=:t"), {"t": tenant}
    )


async def _handle_service_status(session: AsyncSession, tenant: str, data: dict) -> None:
    service = data.get("service") or data.get("source")
    status = str(data.get("status", "unknown")).lower()
    health = "healthy" if status in ("up", "healthy", "ok") else (
        "down" if status in ("down", "unhealthy", "error") else "degraded"
    )
    if service:
        await session.execute(
            text(
                "UPDATE ai_search.integration_services SET health_status=:h, "
                "last_health_check=now() WHERE tenant_id=:t AND name=:s"
            ),
            {"t": tenant, "h": health, "s": str(service)},
        )
        await session.execute(
            text(
                "UPDATE ai_search.capabilities SET health_status=:h, "
                "last_health_check=now() WHERE tenant_id=:t AND name=:s"
            ),
            {"t": tenant, "h": health, "s": str(service)},
        )


_HANDLERS = {
    "content.created": _handle_content_changed,
    "content.updated": _handle_content_changed,
    "content.deleted": _handle_content_deleted,
    "schema.updated": _handle_schema_updated,
    "permission.changed": _handle_permission_changed,
    "service.status": _handle_service_status,
}


@router.post("/business", status_code=202)
async def receive_business_event(
    request: Request,
    session: AsyncSession = Depends(db_session),
    x_timestamp: str | None = Header(default=None),
    x_signature: str | None = Header(default=None),
) -> dict[str, Any]:
    """One signed receiver for all business event types (blueprint 5.5)."""
    settings = get_settings()
    secret = settings.integration_webhook_secret
    if not secret:
        raise HTTPException(status_code=503, detail="event receiver not configured")
    if not x_timestamp or not x_signature:
        raise HTTPException(status_code=401, detail="missing signature headers")
    try:
        ts = int(x_timestamp)
    except ValueError as exc:
        raise HTTPException(status_code=401, detail="bad timestamp") from exc
    if abs(time.time() - ts) > MAX_SKEW_SECONDS:
        raise HTTPException(status_code=401, detail="stale timestamp")

    body = await request.body()
    if not _verify_signature(secret, x_timestamp, body, x_signature):
        raise HTTPException(status_code=401, detail="bad signature")

    try:
        event = json.loads(body)
    except ValueError as exc:
        raise HTTPException(status_code=400, detail="invalid json") from exc

    event_id = event.get("event_id")
    event_type = str(event.get("event_type", ""))
    data = event.get("data") or {}
    if not isinstance(data, dict):
        data = {}

    # Dedup: event_id is unique per tenant; repeats are acknowledged, not re-run.
    try:
        await session.execute(
            text(
                "INSERT INTO ai_search.integration_events "
                "(tenant_id, event_id, event_type, payload, signature, processed) "
                "VALUES (:t, :e, :et, CAST(:p AS jsonb), :sig, false)"
            ),
            {
                "t": TENANT, "e": event_id, "et": event_type[:60],
                "p": json.dumps(data, default=str)[:8000],
                "sig": x_signature[:200],
            },
        )
        await session.commit()
    except IntegrityError:
        await session.rollback()
        return {"accepted": True, "duplicate": True}

    handler = _HANDLERS.get(event_type)
    if handler:
        try:
            await handler(session, TENANT, data)
            await session.execute(
                text(
                    "UPDATE ai_search.integration_events SET processed=true, "
                    "processed_at=now() WHERE tenant_id=:t AND event_id=:e"
                ),
                {"t": TENANT, "e": event_id},
            )
            await session.commit()
        except Exception:
            await session.rollback()
            logger.exception("event handler failed", event_type=event_type)
            return {"accepted": True, "processed": False}
    else:
        await session.execute(
            text(
                "UPDATE ai_search.integration_events SET processed=true, "
                "processed_at=now() WHERE tenant_id=:t AND event_id=:e"
            ),
            {"t": TENANT, "e": event_id},
        )
        await session.commit()

    return {"accepted": True, "processed": handler is not None}
