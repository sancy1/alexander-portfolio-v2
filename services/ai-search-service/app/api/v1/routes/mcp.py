"""MCP interface — expose approved read-only capabilities to external agents.

Minimal MCP-style JSON-RPC surface: tools/list + tools/call. Only approved,
non-mutating (GET) capabilities are exposed; everything else stays internal.
"""

from __future__ import annotations

import json
from typing import Any

from fastapi import APIRouter, Depends
from pydantic import BaseModel, Field
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies import TENANT, db_session
from app.application import gateway

router = APIRouter(prefix="/api/v1/mcp", tags=["mcp"])

PROTOCOL_VERSION = "2024-11-05"


class McpRequest(BaseModel):
    jsonrpc: str = "2.0"
    id: Any = None
    method: str
    params: dict = Field(default_factory=dict)


def _result(req_id: Any, result: dict) -> dict:
    return {"jsonrpc": "2.0", "id": req_id, "result": result}


def _error(req_id: Any, code: int, message: str) -> dict:
    return {"jsonrpc": "2.0", "id": req_id, "error": {"code": code, "message": message}}


async def _approved_tools(session: AsyncSession) -> list[dict[str, Any]]:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT id, name, description, method, url_template, input_schema "
                    "FROM ai_search.capabilities "
                    "WHERE tenant_id = :t AND status = 'approved' AND method = 'GET'"
                ),
                {"t": TENANT},
            )
        )
        .mappings()
        .all()
    )
    return [dict(r) for r in rows]


@router.post("")
async def mcp_endpoint(
    body: McpRequest,
    session: AsyncSession = Depends(db_session),
) -> dict[str, Any]:
    """JSON-RPC endpoint: initialize, tools/list, tools/call."""
    if body.method == "initialize":
        return _result(
            body.id,
            {
                "protocolVersion": PROTOCOL_VERSION,
                "capabilities": {"tools": {}},
                "serverInfo": {"name": "ai-search-service", "version": "0.2.0"},
            },
        )
    if body.method == "tools/list":
        tools = await _approved_tools(session)
        return _result(
            body.id,
            {
                "tools": [
                    {
                        "name": t["name"],
                        "description": t["description"],
                        "inputSchema": t["input_schema"] or {"type": "object", "properties": {}},
                    }
                    for t in tools
                ]
            },
        )
    if body.method == "tools/call":
        name = body.params.get("name")
        arguments = body.params.get("arguments") or {}
        tools = await _approved_tools(session)
        tool = next((t for t in tools if t["name"] == name), None)
        if not tool:
            return _error(body.id, -32602, f"unknown or non-public tool: {name}")
        try:
            result = await gateway.execute_capability(
                session,
                tenant=TENANT,
                capability={
                    **tool,
                    "status": "approved",
                    "auth_type": "none",
                    "timeout_ms": 10000,
                    "max_retries": 1,
                },
                params=arguments,
                actor="mcp:external",
                idempotency_key=None,
            )
        except gateway.GatewayError as exc:
            return _error(body.id, -32000, str(exc))
        return _result(
            body.id,
            {
                "content": [
                    {
                        "type": "text",
                        "text": json.dumps(result.get("body"), default=str)[:8000],
                    }
                ],
                "isError": False,
            },
        )
    if body.method in ("notifications/initialized", "ping"):
        return _result(body.id, {})
    return _error(body.id, -32601, f"method not found: {body.method}")
