"""Outbox endpoints — same contract as landing/blog .NET services (S03).

GET  /api/v1/outbox/pending?consumer=X&limit=N
POST /api/v1/outbox/ack        {consumer, messageIds}
GET  /api/v1/outbox/status

Auth: X-Api-Key (shared INTER_SERVICE_API_KEY, constant-time compare).
"""

from __future__ import annotations

import hmac
import uuid
from datetime import UTC, datetime

from fastapi import APIRouter, Depends, Header, HTTPException, Query
from pydantic import BaseModel, Field
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.core.config import get_settings
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/outbox", tags=["outbox"])

MAX_LIMIT = 100


def _require_api_key(x_api_key: str | None = Header(default=None)) -> None:
    settings = get_settings()
    expected = settings.inter_service_api_key
    if not expected:
        raise HTTPException(status_code=503, detail="Inter-service auth not configured")
    if not x_api_key or not hmac.compare_digest(x_api_key, expected):
        raise HTTPException(status_code=401, detail="Invalid or missing API key")


class AckRequest(BaseModel):
    consumer: str = Field(min_length=1, max_length=100)
    message_ids: list[uuid.UUID] = Field(min_length=1, max_length=MAX_LIMIT)


@router.get("/pending")
async def pending(
    consumer: str = Query(min_length=1, max_length=100),
    limit: int = Query(default=20, ge=1, le=MAX_LIMIT),
    _auth: None = Depends(_require_api_key),
    session: AsyncSession = Depends(get_session),
):
    """Return unprocessed outbox messages for a consumer (per-consumer tracking)."""
    rows = (
        (
            await session.execute(
                text(
                    """
                SELECT m.id, m.event_id, m.event_type, m.routing_key, m.source_service,
                       m.correlation_id, m.causation_id, m.payload, m.created_at
                FROM ai_studio.ai_outbox_messages m
                WHERE m.is_processed = false
                  AND NOT EXISTS (
                      SELECT 1 FROM ai_studio.ai_outbox_consumers c
                      WHERE c.outbox_message_id = m.id AND c.consumer_id = :consumer
                  )
                ORDER BY m.created_at
                LIMIT :limit
                """
                ),
                {"consumer": consumer, "limit": limit},
            )
        )
        .mappings()
        .all()
    )

    return {
        "messages": [
            {
                "id": str(r["event_id"]),
                "eventId": str(r["event_id"]),
                "eventType": r["event_type"],
                "routingKey": r["routing_key"],
                "sourceService": r["source_service"],
                "correlationId": str(r["correlation_id"]) if r["correlation_id"] else None,
                "causationId": str(r["causation_id"]) if r["causation_id"] else None,
                "payload": r["payload"],
                "createdAt": r["created_at"].isoformat() if r["created_at"] else None,
            }
            for r in rows
        ]
    }


@router.post("/ack")
async def ack(
    body: AckRequest,
    _auth: None = Depends(_require_api_key),
    session: AsyncSession = Depends(get_session),
):
    """Mark messages processed for a consumer (idempotent upsert)."""
    now = datetime.now(UTC)
    acked = 0
    for mid in body.message_ids:
        result = await session.execute(
            text(
                """
                INSERT INTO ai_studio.ai_outbox_consumers
                    (outbox_message_id, consumer_id, processed_at, created_at)
                SELECT id, :consumer, :now, :now
                FROM ai_studio.ai_outbox_messages
                WHERE event_id = :event_id
                ON CONFLICT (outbox_message_id, consumer_id) DO NOTHING
                """
            ),
            {"consumer": body.consumer, "now": now, "event_id": mid},
        )
        acked += result.rowcount or 0

    # Mark message fully processed when all known consumers are done.
    await session.execute(
        text(
            """
            UPDATE ai_studio.ai_outbox_messages m
            SET is_processed = true, processed_at = :now, updated_at = :now
            WHERE m.event_id = ANY(:ids)
              AND NOT EXISTS (
                  SELECT 1 FROM ai_studio.ai_outbox_consumers c
                  WHERE c.outbox_message_id = m.id
                    AND c.processed_at IS NULL
              )
            """
        ),
        {"now": now, "ids": [str(i) for i in body.message_ids]},
    )
    await session.commit()
    return {"acked": acked}


@router.get("/status")
async def status(
    _auth: None = Depends(_require_api_key),
    session: AsyncSession = Depends(get_session),
):
    """Outbox health: pending/failed counts."""
    row = (
        (
            await session.execute(
                text(
                    """
                SELECT
                    COUNT(*) FILTER (WHERE is_processed = false) AS pending,
                    COUNT(*) FILTER (WHERE is_processed = false AND retry_count > max_retries) AS failed,
                    COUNT(*) AS total
                FROM ai_studio.ai_outbox_messages
                """
                )
            )
        )
        .mappings()
        .one()
    )
    return {"pending": row["pending"], "failed": row["failed"], "total": row["total"]}
