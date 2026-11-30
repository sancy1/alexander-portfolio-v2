"""Capability registry API — CRUD, discovery, health (admin only)."""

from __future__ import annotations

import uuid
from typing import Any

from fastapi import APIRouter, Depends, HTTPException
from pydantic import BaseModel, Field
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies import TENANT, db_session, require_admin
from app.application import registry

router = APIRouter(prefix="/api/v1/registry", tags=["registry"])


class CapabilityIn(BaseModel):
    name: str = Field(min_length=1, max_length=120)
    description: str = Field(default="", max_length=2000)
    method: str = "GET"
    url_template: str = Field(min_length=1, max_length=1000)
    auth_type: str = "none"  # none | api_key | bearer
    input_schema: dict = Field(default_factory=dict)
    output_schema: dict = Field(default_factory=dict)
    requires_confirmation: bool = False
    timeout_ms: int = Field(default=10000, ge=500, le=60000)
    max_retries: int = Field(default=1, ge=0, le=3)
    scope: str | None = Field(default=None, max_length=120)
    kind: str = "read"  # search | read | action | external
    when_not_to_use: str | None = Field(default=None, max_length=1000)
    shadow_mode: bool = False


class CapabilityPatch(BaseModel):
    description: str | None = None
    method: str | None = None
    url_template: str | None = None
    auth_type: str | None = None
    input_schema: dict | None = None
    output_schema: dict | None = None
    status: str | None = None
    requires_confirmation: bool | None = None
    timeout_ms: int | None = None
    max_retries: int | None = None
    scope: str | None = None
    kind: str | None = None
    when_not_to_use: str | None = None
    shadow_mode: bool | None = None


class DiscoverIn(BaseModel):
    service_url: str = Field(min_length=1, max_length=500)


@router.get("/capabilities")
async def list_capabilities(
    status: str | None = None,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict[str, Any]:
    caps = await registry.list_capabilities(session, tenant=TENANT, status=status)
    return {"capabilities": caps}


@router.post("/capabilities", status_code=201)
async def create_capability(
    body: CapabilityIn,
    session: AsyncSession = Depends(db_session),
    admin=Depends(require_admin),
) -> dict:
    if body.method.upper() not in ("GET", "POST", "PUT", "PATCH", "DELETE"):
        raise HTTPException(status_code=422, detail="unsupported method")
    if body.auth_type not in ("none", "api_key", "bearer"):
        raise HTTPException(status_code=422, detail="auth_type must be none|api_key|bearer")
    if body.kind not in ("search", "read", "action", "external"):
        raise HTTPException(status_code=422, detail="kind must be search|read|action|external")
    cap_id = await registry.create_capability(
        session, tenant=TENANT, created_by=str(admin.user_id), **body.model_dump()
    )
    return {"id": str(cap_id), "name": body.name, "status": "draft"}


@router.get("/capabilities/{capability_id}")
async def get_capability(
    capability_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    cap = await registry.get_capability(session, tenant=TENANT, capability_id=capability_id)
    if not cap:
        raise HTTPException(status_code=404, detail="not_found")
    return cap


@router.patch("/capabilities/{capability_id}")
async def patch_capability(
    capability_id: uuid.UUID,
    body: CapabilityPatch,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    valid = ("proposed", "pending_review", "approved", "active", "deprecated", "disabled", "draft")
    if body.status and body.status not in valid:
        raise HTTPException(status_code=422, detail=f"status must be one of {valid}")
    updated = await registry.update_capability(
        session,
        tenant=TENANT,
        capability_id=capability_id,
        fields=body.model_dump(exclude_unset=True),
    )
    if not updated:
        raise HTTPException(status_code=404, detail="not_found")
    return {"updated": True}


@router.delete("/capabilities/{capability_id}", status_code=204)
async def delete_capability(
    capability_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    ok = await registry.delete_capability(session, tenant=TENANT, capability_id=capability_id)
    if not ok:
        raise HTTPException(status_code=404, detail="not_found")


@router.post("/discover")
async def discover(
    body: DiscoverIn,
    session: AsyncSession = Depends(db_session),
    admin=Depends(require_admin),
) -> dict:
    """Pull a service's OpenAPI doc and propose draft capabilities."""
    return await registry.discover_capabilities(
        session,
        tenant=TENANT,
        service_url=body.service_url,
        created_by=str(admin.user_id),
    )


@router.get("/health")
async def health(
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict[str, Any]:
    """Registry + recent execution health summary."""
    counts = (
        await session.execute(
            text(
                "SELECT status, count(*) FROM ai_search.capabilities "
                "WHERE tenant_id = :t GROUP BY status"
            ),
            {"t": TENANT},
        )
    ).all()
    recent = (
        (
            await session.execute(
                text(
                    "SELECT action, count(*) AS n, max(created_at) AS last "
                    "FROM ai_search.audit_logs WHERE tenant_id = :t "
                    "AND action LIKE 'capability.%' "
                    "AND created_at > now() - interval '24 hours' "
                    "GROUP BY action"
                ),
                {"t": TENANT},
            )
        )
        .mappings()
        .all()
    )
    return {
        "capabilities_by_status": {r[0]: r[1] for r in counts},
        "executions_24h": [dict(r) for r in recent],
    }
