"""Knowledge ingestion API — push documents, reindex, status.

Auth: X-Api-Key (inter-service) for pushes; admin JWT for reindex/status.
"""

from __future__ import annotations

import hmac
import json
from typing import Literal

from fastapi import APIRouter, Depends, Header, HTTPException
from pydantic import BaseModel, Field, field_validator
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies import TENANT, db_session, require_admin
from app.application.ingestion import upsert_document
from app.application.model_router import ModelRouter
from app.application.sources import sync_all
from app.core.config import get_settings

router = APIRouter(prefix="/api/v1/knowledge", tags=["knowledge"])


def _check_api_key(x_api_key: str | None) -> None:
    settings = get_settings()
    if not settings.inter_service_api_key:
        raise HTTPException(status_code=503, detail="inter-service auth not configured")
    if not x_api_key or not hmac.compare_digest(x_api_key, settings.inter_service_api_key):
        raise HTTPException(status_code=401, detail="invalid api key")


class PushDocument(BaseModel):
    external_id: str = Field(min_length=1, max_length=300)
    url: str = Field(min_length=1, max_length=1000)
    title: str = Field(min_length=1, max_length=500)
    text: str = Field(min_length=1, max_length=50_000)
    content_type: str = Field(default="article", max_length=50)
    # Only 'public' is retrievable — other visibility tiers have no auth'd path.
    visibility: Literal["public"] = "public"
    source: str = Field(default="push", max_length=100)
    metadata: dict = Field(default_factory=dict)

    @field_validator("metadata")
    @classmethod
    def _cap_metadata(cls, v: dict) -> dict:
        if len(json.dumps(v, default=str)) > 10_000:
            raise ValueError("metadata too large (max 10KB serialized)")
        return v


class PushResponse(BaseModel):
    external_id: str
    result: str


@router.post("/documents", response_model=PushResponse)
async def push_document(
    body: PushDocument,
    session: AsyncSession = Depends(db_session),
    x_api_key: str | None = Header(default=None),
) -> PushResponse:
    """Push a single document into the index (inter-service)."""
    _check_api_key(x_api_key)
    router_ml = ModelRouter(session)
    result = await upsert_document(
        session,
        router_ml,
        tenant=TENANT,
        source=body.source,
        external_id=body.external_id,
        url=body.url,
        title=body.title,
        content_type=body.content_type,
        text_value=body.text,
        visibility=body.visibility,
        metadata=body.metadata,
    )
    return PushResponse(external_id=body.external_id, result=result)


@router.delete("/documents/{external_id}", status_code=204)
async def delete_document_route(
    external_id: str,
    session: AsyncSession = Depends(db_session),
    x_api_key: str | None = Header(default=None),
) -> None:
    _check_api_key(x_api_key)
    from app.application.ingestion import delete_document

    await delete_document(session, tenant=TENANT, external_id=external_id)


@router.post("/reindex")
async def reindex(
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    """Trigger a full sync of all enabled sources (admin only)."""
    router_ml = ModelRouter(session)
    results = await sync_all(session, router_ml)
    return {"results": results}


@router.get("/index-status")
async def index_status(
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    sources = (
        (
            await session.execute(
                text(
                    "SELECT id, name, type, enabled, last_synced_at, last_status, last_error "
                    "FROM ai_search.content_sources ORDER BY id"
                )
            )
        )
        .mappings()
        .all()
    )
    counts = (
        (
            await session.execute(
                text(
                    "SELECT d.source, count(DISTINCT d.id) AS docs, count(c.id) AS chunks "
                    "FROM ai_search.documents d "
                    "LEFT JOIN ai_search.chunks c ON c.document_id = d.id "
                    "GROUP BY d.source"
                )
            )
        )
        .mappings()
        .all()
    )
    jobs = (
        (
            await session.execute(
                text(
                    "SELECT id, source_id, status, stats, error, started_at, finished_at "
                    "FROM ai_search.index_jobs ORDER BY id DESC LIMIT 20"
                )
            )
        )
        .mappings()
        .all()
    )
    return {
        "sources": [dict(s) for s in sources],
        "counts": [dict(c) for c in counts],
        "recent_jobs": [dict(j) for j in jobs],
    }
