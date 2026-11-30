"""Pending actions — human approval and execution (features 6.5, 8.7).

Flow: agent detects action intent -> creates pending_actions row -> widget
shows confirmation -> POST /agent/actions/{id}/confirm executes via gateway.
"""

from __future__ import annotations

import json
import uuid
from datetime import UTC, datetime, timedelta
from typing import Any

from fastapi import APIRouter, Depends, HTTPException, Request
from pydantic import BaseModel, Field
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies import TENANT, db_session, get_visitor
from app.application import gateway
from app.core.session import Visitor

router = APIRouter(prefix="/api/v1/agent/actions", tags=["actions"])

CONFIRM_TTL_MINUTES = 10


class ConfirmRequest(BaseModel):
    idempotency_key: str | None = Field(default=None, max_length=200)


async def create_pending_action(
    session: AsyncSession,
    *,
    tenant: str,
    capability: dict[str, Any],
    subject: str,
    conversation_id: uuid.UUID | None,
    params: dict[str, Any],
    preview: dict[str, Any] | None = None,
) -> uuid.UUID:
    """Create a pending action for user confirmation."""
    action_id = uuid.uuid4()
    await session.execute(
        text(
            "INSERT INTO ai_search.pending_actions "
            "(id, tenant_id, capability_id, subject, conversation_id, params, preview, expires_at) "
            "VALUES (:id, :t, :c, :s, :conv, CAST(:p AS jsonb), CAST(:pv AS jsonb), :exp)"
        ),
        {
            "id": action_id,
            "t": tenant,
            "c": capability["id"],
            "s": subject,
            "conv": conversation_id,
            "p": json.dumps(params, default=str),
            "pv": json.dumps(preview, default=str) if preview else None,
            "exp": datetime.now(UTC) + timedelta(minutes=CONFIRM_TTL_MINUTES),
        },
    )
    await session.commit()
    return action_id


def _caller_token(request: Request) -> str | None:
    """Delegated identity: forward the caller's bearer token to the business API."""
    auth = request.headers.get("authorization", "")
    return auth if auth.lower().startswith("bearer ") else None


def _caller_scopes(request: Request) -> set[str]:
    """Extract OAuth scopes from the caller's JWT (unverified read; the token
    was already validated by get_visitor — this only reads claims)."""
    import jwt as pyjwt

    token = _caller_token(request)
    if not token:
        return set()
    try:
        payload = pyjwt.decode(token.split(" ", 1)[1], options={"verify_signature": False})
    except Exception:  # noqa: BLE001
        return set()
    scope = payload.get("scope") or payload.get("scp") or ""
    if isinstance(scope, str):
        return set(scope.split())
    if isinstance(scope, list):
        return {str(s) for s in scope}
    return set()


@router.get("")
async def list_pending(
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict[str, Any]:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT pa.id, pa.params, pa.expires_at, pa.created_at, "
                    "c.name, c.description, c.method, c.url_template "
                    "FROM ai_search.pending_actions pa "
                    "JOIN ai_search.capabilities c ON c.id = pa.capability_id "
                    "WHERE pa.tenant_id = :t AND pa.subject = :s AND pa.status = 'pending' "
                    "AND pa.expires_at > now() ORDER BY pa.created_at DESC LIMIT 20"
                ),
                {"t": TENANT, "s": visitor.subject},
            )
        )
        .mappings()
        .all()
    )
    return {
        "pending": [
            {
                "id": str(r["id"]),
                "capability": r["name"],
                "description": r["description"],
                "method": r["method"],
                "params": r["params"],
                "expires_at": r["expires_at"].isoformat(),
            }
            for r in rows
        ]
    }


@router.post("/{action_id}/confirm")
async def confirm_action(
    action_id: uuid.UUID,
    body: ConfirmRequest,
    request: Request,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict[str, Any]:
    """Confirm and execute a pending action (feature 6.5/8.5)."""
    row = (
        (
            await session.execute(
                text(
                    "SELECT pa.id, pa.capability_id, pa.params, pa.status, pa.expires_at, "
                    "c.* FROM ai_search.pending_actions pa "
                    "JOIN ai_search.capabilities c ON c.id = pa.capability_id "
                    "WHERE pa.id = :id AND pa.tenant_id = :t AND pa.subject = :s"
                ),
                {"id": action_id, "t": TENANT, "s": visitor.subject},
            )
        )
        .mappings()
        .first()
    )
    if not row:
        raise HTTPException(status_code=404, detail="not_found")
    if row["status"] != "pending":
        raise HTTPException(status_code=409, detail=f"action already {row['status']}")
    if row["expires_at"] < datetime.now(UTC):
        await session.execute(
            text("UPDATE ai_search.pending_actions SET status='expired' WHERE id=:id"),
            {"id": action_id},
        )
        await session.commit()
        raise HTTPException(status_code=410, detail="action expired")

    capability = dict(row)
    params = row["params"]
    if isinstance(params, str):
        params = json.loads(params)

    try:
        result = await gateway.execute_capability(
            session,
            tenant=TENANT,
            capability=capability,
            params=params or {},
            actor=visitor.subject,
            idempotency_key=body.idempotency_key or str(action_id),
            user_token=_caller_token(request),
            scopes=_caller_scopes(request),
        )
    except gateway.GatewayError as exc:
        await session.execute(
            text(
                "UPDATE ai_search.pending_actions SET status='failed', error=:e, "
                "resolved_at=now() WHERE id=:id"
            ),
            {"e": str(exc), "id": action_id},
        )
        await session.commit()
        raise HTTPException(status_code=exc.status_code, detail=str(exc)) from exc

    await session.execute(
        text(
            "UPDATE ai_search.pending_actions SET status='executed', result=CAST(:r AS jsonb), "
            "resolved_at=now() WHERE id=:id"
        ),
        {"r": json.dumps(result, default=str), "id": action_id},
    )
    await session.commit()
    return {"status": "executed", "result": result}


@router.post("/{action_id}/preview")
async def preview_action(
    action_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict[str, Any]:
    """Dry-run a pending action: validate + render, never call upstream (8.7)."""
    row = (
        (
            await session.execute(
                text(
                    "SELECT pa.params, c.* FROM ai_search.pending_actions pa "
                    "JOIN ai_search.capabilities c ON c.id = pa.capability_id "
                    "WHERE pa.id = :id AND pa.tenant_id = :t AND pa.subject = :s "
                    "AND pa.status = 'pending'"
                ),
                {"id": action_id, "t": TENANT, "s": visitor.subject},
            )
        )
        .mappings()
        .first()
    )
    if not row:
        raise HTTPException(status_code=404, detail="not_found")
    params = row["params"]
    if isinstance(params, str):
        params = json.loads(params)
    try:
        result = await gateway.execute_capability(
            session,
            tenant=TENANT,
            capability=dict(row),
            params=params or {},
            actor=visitor.subject,
            dry_run=True,
        )
    except gateway.GatewayError as exc:
        raise HTTPException(status_code=exc.status_code, detail=str(exc)) from exc
    await session.execute(
        text("UPDATE ai_search.pending_actions SET preview=CAST(:p AS jsonb) WHERE id=:id"),
        {"p": json.dumps(result, default=str), "id": action_id},
    )
    await session.commit()
    return result


@router.post("/{action_id}/reject")
async def reject_action(
    action_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    result = await session.execute(
        text(
            "UPDATE ai_search.pending_actions SET status='rejected', resolved_at=now() "
            "WHERE id = :id AND tenant_id = :t AND subject = :s AND status = 'pending'"
        ),
        {"id": action_id, "t": TENANT, "s": visitor.subject},
    )
    await session.commit()
    if result.rowcount == 0:
        raise HTTPException(status_code=404, detail="not_found")
    return {"status": "rejected"}
