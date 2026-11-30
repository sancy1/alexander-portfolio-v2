"""Capability registry — discovery, approval, versioning (features 7.x).

Capabilities describe business operations (usually wrapping one API endpoint).
Discovery proposes; only approved capabilities are executable. Deleting a
capability means deactivating it — history is preserved.
"""

from __future__ import annotations

import json
import uuid
from typing import Any

import httpx
import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

logger = structlog.get_logger("registry")

AGENT_FIELDS = ("x-agent-name", "x-agent-description", "x-agent-risk")


async def list_capabilities(
    session: AsyncSession, *, tenant: str, status: str | None = None
) -> list[dict[str, Any]]:
    sql = (
        "SELECT id, name, description, version, method, url_template, auth_type, "
        "input_schema, output_schema, status, requires_confirmation, timeout_ms, "
        "max_retries, scope, kind, when_not_to_use, health_status, shadow_mode, "
        "created_by, created_at, updated_at "
        "FROM ai_search.capabilities WHERE tenant_id = :t"
    )
    params: dict[str, Any] = {"t": tenant}
    if status:
        sql += " AND status = :s"
        params["s"] = status
    sql += " ORDER BY name, version DESC"
    rows = (await session.execute(text(sql), params)).mappings().all()
    return [dict(r) for r in rows]


async def get_capability(
    session: AsyncSession, *, tenant: str, capability_id: uuid.UUID
) -> dict[str, Any] | None:
    row = (
        (
            await session.execute(
                text("SELECT * FROM ai_search.capabilities WHERE id = :id AND tenant_id = :t"),
                {"id": capability_id, "t": tenant},
            )
        )
        .mappings()
        .first()
    )
    return dict(row) if row else None


async def create_capability(
    session: AsyncSession,
    *,
    tenant: str,
    name: str,
    description: str,
    method: str,
    url_template: str,
    auth_type: str = "none",
    input_schema: dict | None = None,
    output_schema: dict | None = None,
    requires_confirmation: bool = False,
    timeout_ms: int = 10000,
    max_retries: int = 1,
    scope: str | None = None,
    kind: str = "read",
    when_not_to_use: str | None = None,
    shadow_mode: bool = False,
    created_by: str | None = None,
) -> uuid.UUID:
    cap_id = uuid.uuid4()
    await session.execute(
        text(
            "INSERT INTO ai_search.capabilities "
            "(id, tenant_id, name, description, method, url_template, auth_type, "
            " input_schema, output_schema, requires_confirmation, timeout_ms, "
            " max_retries, scope, kind, when_not_to_use, shadow_mode, created_by) "
            "VALUES (:id, :t, :n, :d, :m, :u, :a, CAST(:is AS jsonb), "
            "        CAST(:os AS jsonb), :rc, :tm, :mr, :sc, :k, :wnu, :sm, :cb)"
        ),
        {
            "id": cap_id,
            "t": tenant,
            "n": name,
            "d": description,
            "m": method.upper(),
            "u": url_template,
            "a": auth_type,
            "is": json.dumps(input_schema or {}),
            "os": json.dumps(output_schema or {}),
            "rc": requires_confirmation,
            "tm": timeout_ms,
            "mr": max_retries,
            "sc": scope,
            "k": kind,
            "wnu": when_not_to_use,
            "sm": shadow_mode,
            "cb": created_by,
        },
    )
    await session.commit()
    return cap_id


async def update_capability(
    session: AsyncSession,
    *,
    tenant: str,
    capability_id: uuid.UUID,
    fields: dict[str, Any],
) -> bool:
    """Patch mutable fields; bumps version when the contract changes."""
    allowed = {
        "description",
        "method",
        "url_template",
        "auth_type",
        "input_schema",
        "output_schema",
        "status",
        "requires_confirmation",
        "timeout_ms",
        "max_retries",
        "scope",
        "kind",
        "when_not_to_use",
        "shadow_mode",
        "health_status",
    }
    sets, params = [], {"id": capability_id, "t": tenant}
    contract_changed = False
    for key, value in fields.items():
        if key not in allowed or value is None:
            continue
        if key in ("input_schema", "output_schema"):
            sets.append(f"{key} = CAST(:{key} AS jsonb)")
            params[key] = json.dumps(value)
            contract_changed = True
        else:
            sets.append(f"{key} = :{key}")
            params[key] = value
    if not sets:
        return False
    if contract_changed:
        sets.append("version = version + 1")
    sets.append("updated_at = now()")
    result = await session.execute(
        text(
            f"UPDATE ai_search.capabilities SET {', '.join(sets)} WHERE id = :id AND tenant_id = :t"
        ),
        params,
    )
    await session.commit()
    return (result.rowcount or 0) > 0


async def delete_capability(
    session: AsyncSession, *, tenant: str, capability_id: uuid.UUID
) -> bool:
    """Deactivate (never hard-delete) so audit history stays intact."""
    result = await session.execute(
        text(
            "UPDATE ai_search.capabilities SET status = 'disabled', "
            "updated_at = now() WHERE id = :id AND tenant_id = :t"
        ),
        {"id": capability_id, "t": tenant},
    )
    await session.commit()
    return (result.rowcount or 0) > 0


async def discover_capabilities(
    session: AsyncSession,
    *,
    tenant: str,
    service_url: str,
    created_by: str | None = None,
) -> dict[str, Any]:
    """Fetch a service's OpenAPI doc and propose capabilities (feature 7.1).

    Only operations carrying x-agent-* extensions become proposals; discovery
    never grants permission — proposals land as 'draft'.
    """
    url = service_url.rstrip("/") + "/openapi.json"
    try:
        async with httpx.AsyncClient(timeout=15.0) as client:
            r = await client.get(url)
            r.raise_for_status()
            spec = r.json()
    except Exception as exc:  # noqa: BLE001
        return {"error": f"could not fetch OpenAPI: {exc}", "proposed": []}

    proposed: list[dict[str, Any]] = []
    for path, methods in (spec.get("paths") or {}).items():
        for method, op in (methods or {}).items():
            if method.upper() not in ("GET", "POST", "PUT", "PATCH", "DELETE"):
                continue
            # Blueprint 5.2: opt-in via x-agent-enabled + operationId;
            # x-agent-name is the earlier extension, still honoured.
            enabled = op.get("x-agent-enabled", op.get("x-agent-name") is not None)
            if not enabled:
                continue  # discovery must never grant permission implicitly
            name = str(op.get("operationId") or op.get("x-agent-name") or f"{method}:{path}")
            existing = await session.execute(
                text(
                    "SELECT 1 FROM ai_search.capabilities "
                    "WHERE tenant_id = :t AND name = :n LIMIT 1"
                ),
                {"t": tenant, "n": name},
            )
            if existing.first():
                continue
            cap_id = await create_capability(
                session,
                tenant=tenant,
                name=name,
                description=str(op.get("x-agent-description") or op.get("summary") or ""),
                method=method.upper(),
                url_template=service_url.rstrip("/") + path,
                auth_type="api_key" if op.get("x-agent-auth") == "api_key" else "none",
                input_schema=op.get("x-agent-input") or {},
                output_schema=op.get("x-agent-output") or {},
                requires_confirmation=bool(op.get("x-agent-confirm", False)),
                scope=op.get("x-agent-scope") or None,
                kind="action" if method.upper() not in ("GET", "HEAD") else "read",
                when_not_to_use=op.get("x-agent-when-not-to-use") or None,
                created_by=created_by,
            )
            proposed.append({"id": str(cap_id), "name": name, "path": path})
    return {"proposed": proposed, "count": len(proposed)}


async def find_matching_capability(
    session: AsyncSession, *, tenant: str, query: str
) -> dict[str, Any] | None:
    """Best approved capability for an action-intent query (feature 6.1/6.8).

    Simple keyword overlap over name+description; embedding-based matching can
    replace this when the registry grows.
    """
    words = {w for w in query.lower().split() if len(w) > 3}
    if not words:
        return None
    rows = (
        (
            await session.execute(
                text(
                    "SELECT id, name, description, method, url_template, auth_type, "
                    "input_schema, requires_confirmation, timeout_ms, max_retries, "
                    "scope, kind, health_status "
                    "FROM ai_search.capabilities "
                    "WHERE tenant_id = :t AND status IN ('approved', 'active') "
                    "AND health_status != 'down'"
                ),
                {"t": tenant},
            )
        )
        .mappings()
        .all()
    )
    best, best_score = None, 0
    for r in rows:
        hay = f"{r['name']} {r['description']}".lower()
        score = sum(1 for w in words if w in hay)
        if score > best_score:
            best, best_score = dict(r), score
    return best if best_score > 0 else None
