"""Connected applications & registry sync (blueprint 5.7, features 7.5/7.8-adjacent)."""

from __future__ import annotations

import json
import uuid
from typing import Any

import httpx
import structlog
from fastapi import APIRouter, Depends, HTTPException
from pydantic import BaseModel, Field
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies import TENANT, db_session, require_admin
from app.application import registry

router = APIRouter(prefix="/api/v1", tags=["integrations"])
logger = structlog.get_logger("integrations")


class ConnectIn(BaseModel):
    name: str = Field(min_length=1, max_length=120)
    kind: str = "api"  # api | mcp | webhook
    base_url: str | None = Field(default=None, max_length=500)
    config: dict = Field(default_factory=dict)


class IntegrationPatch(BaseModel):
    name: str | None = None
    status: str | None = None
    config: dict | None = None
    base_url: str | None = None


@router.post("/integrations/connect", status_code=201)
async def connect(
    body: ConnectIn,
    session: AsyncSession = Depends(db_session),
    admin=Depends(require_admin),
) -> dict:
    """Register a connected application (feature: integrations contract)."""
    if body.kind not in ("api", "mcp", "webhook"):
        raise HTTPException(status_code=422, detail="kind must be api|mcp|webhook")
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.integrations (tenant_id, name, kind, base_url, config, created_by) "
                "VALUES (:t, :n, :k, :u, CAST(:c AS jsonb), :cb) RETURNING id"
            ),
            {
                "t": TENANT,
                "n": body.name,
                "k": body.kind,
                "u": body.base_url,
                "c": json.dumps(body.config, default=str)[:8000],
                "cb": str(admin.user_id),
            },
        )
    ).first()
    await session.commit()
    return {"id": str(row[0]), "name": body.name, "status": "active"}


@router.get("/integrations")
async def list_integrations(
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT i.id, i.name, i.kind, i.base_url, i.status, i.created_at, "
                    "(SELECT count(*) FROM ai_search.integration_services s WHERE s.integration_id=i.id) AS services "
                    "FROM ai_search.integrations i WHERE i.tenant_id=:t ORDER BY i.created_at DESC"
                ),
                {"t": TENANT},
            )
        )
        .mappings()
        .all()
    )
    return {"integrations": [dict(r) for r in rows]}


@router.patch("/integrations/{integration_id}")
async def patch_integration(
    integration_id: uuid.UUID,
    body: IntegrationPatch,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    sets, params = [], {"id": integration_id, "t": TENANT}
    if body.name is not None:
        sets.append("name=:n")
        params["n"] = body.name
    if body.status is not None:
        if body.status not in ("active", "disabled", "error"):
            raise HTTPException(status_code=422, detail="invalid status")
        sets.append("status=:s")
        params["s"] = body.status
    if body.base_url is not None:
        sets.append("base_url=:u")
        params["u"] = body.base_url
    if body.config is not None:
        sets.append("config=CAST(:c AS jsonb)")
        params["c"] = json.dumps(body.config, default=str)[:8000]
    if not sets:
        raise HTTPException(status_code=422, detail="nothing to update")
    sets.append("updated_at=now()")
    result = await session.execute(
        text(f"UPDATE ai_search.integrations SET {', '.join(sets)} WHERE id=:id AND tenant_id=:t"),
        params,
    )
    await session.commit()
    if result.rowcount == 0:
        raise HTTPException(status_code=404, detail="not_found")
    return {"updated": True}


@router.delete("/integrations/{integration_id}", status_code=204)
async def delete_integration(
    integration_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    result = await session.execute(
        text("DELETE FROM ai_search.integrations WHERE id=:id AND tenant_id=:t"),
        {"id": integration_id, "t": TENANT},
    )
    await session.commit()
    if result.rowcount == 0:
        raise HTTPException(status_code=404, detail="not_found")


class SyncIn(BaseModel):
    service_url: str = Field(min_length=1, max_length=500)
    service_name: str | None = Field(default=None, max_length=120)


@router.post("/registry/sync")
async def registry_sync(
    body: SyncIn,
    session: AsyncSession = Depends(db_session),
    admin=Depends(require_admin),
) -> dict[str, Any]:
    """Re-fetch a service's OpenAPI spec, store it, and diff capabilities.

    New operations become 'proposed'; changed schemas on existing capabilities
    bump the version and archive the old definition into capability_versions.
    """
    url = body.service_url.rstrip("/") + "/openapi.json"
    try:
        async with httpx.AsyncClient(timeout=15.0) as client:
            r = await client.get(url)
            r.raise_for_status()
            spec = r.json()
    except Exception as exc:
        raise HTTPException(status_code=502, detail=f"could not fetch spec: {exc}") from exc

    # Upsert service + spec record (select-then-insert; no unique constraint).
    service_name = body.service_name or body.service_url
    service = (
        await session.execute(
            text("SELECT id FROM ai_search.integration_services WHERE tenant_id=:t AND name=:n"),
            {"t": TENANT, "n": service_name},
        )
    ).first()
    if service is None:
        service = (
            await session.execute(
                text(
                    "INSERT INTO ai_search.integration_services (tenant_id, name, base_url, health_status, last_health_check) "
                    "VALUES (:t, :n, :u, 'healthy', now()) RETURNING id"
                ),
                {"t": TENANT, "n": service_name, "u": body.service_url},
            )
        ).first()
    else:
        await session.execute(
            text(
                "UPDATE ai_search.integration_services SET base_url=:u, "
                "health_status='healthy', last_health_check=now() WHERE id=:id"
            ),
            {"u": body.service_url, "id": service[0]},
        )
    service_id = service[0]
    await session.execute(
        text(
            "INSERT INTO ai_search.api_specifications (service_id, tenant_id, spec, version) "
            "SELECT :s, :t, CAST(:sp AS jsonb), "
            "COALESCE((SELECT max(version) FROM ai_search.api_specifications "
            "          WHERE service_id=:s), 0) + 1"
        ),
        {"s": service_id, "t": TENANT, "sp": json.dumps(spec, default=str)[:2_000_000]},
    )

    # Diff operations against existing capabilities.
    proposed, changed, unchanged = [], [], 0
    METHODS = ("get", "post", "put", "patch", "delete")
    for path, item in (spec.get("paths") or {}).items():
        for method in METHODS:
            op = (item or {}).get(method)
            if not op:
                continue
            name = op.get("operationId") or op.get("x-agent-name")
            if not name:
                continue
            existing = (
                (
                    await session.execute(
                        text(
                            "SELECT id, version, input_schema, url_template FROM ai_search.capabilities "
                            "WHERE tenant_id=:t AND name=:n ORDER BY version DESC LIMIT 1"
                        ),
                        {"t": TENANT, "n": str(name)},
                    )
                )
                .mappings()
                .first()
            )
            new_schema = op.get("x-agent-input") or op.get("requestBody", {}).get("content", {})
            new_url = body.service_url.rstrip("/") + path
            if existing is None:
                cap_id = await registry.create_capability(
                    session,
                    tenant=TENANT,
                    name=str(name),
                    description=str(op.get("summary") or op.get("description") or ""),
                    method=method.upper(),
                    url_template=new_url,
                    auth_type="api_key" if op.get("x-agent-auth") == "api_key" else "none",
                    input_schema=new_schema if isinstance(new_schema, dict) else {},
                    requires_confirmation=bool(op.get("x-agent-confirm", False)),
                    created_by=str(admin.user_id),
                )
                await session.execute(
                    text("UPDATE ai_search.capabilities SET status='proposed' WHERE id=:id"),
                    {"id": cap_id},
                )
                proposed.append({"name": name, "path": path})
            else:
                schema_changed = json.dumps(existing["input_schema"], sort_keys=True) != json.dumps(
                    new_schema if isinstance(new_schema, dict) else {}, sort_keys=True
                )
                url_changed = existing["url_template"] != new_url
                if schema_changed or url_changed:
                    # Archive old version, bump contract (feature 7.4).
                    await session.execute(
                        text(
                            "INSERT INTO ai_search.capability_versions (capability_id, tenant_id, version, definition, status) "
                            "SELECT id, tenant_id, version, "
                            "jsonb_build_object('method', method, 'url_template', url_template, "
                            "'input_schema', input_schema, 'output_schema', output_schema), "
                            "'deprecated' FROM ai_search.capabilities WHERE id=:id"
                        ),
                        {"id": existing["id"]},
                    )
                    await registry.update_capability(
                        session,
                        tenant=TENANT,
                        capability_id=existing["id"],
                        fields={
                            "url_template": new_url,
                            "input_schema": new_schema if isinstance(new_schema, dict) else {},
                            "method": method.upper(),
                        },
                    )
                    changed.append({"name": name, "from_version": existing["version"]})
                else:
                    unchanged += 1

    await session.commit()
    return {
        "service": service_name,
        "spec_version": "stored",
        "proposed": proposed,
        "changed": changed,
        "unchanged": unchanged,
    }
