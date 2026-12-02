"""Execution gateway — the only path from agent intent to business APIs.

Enforces: approved/active status, kill switch, per-capability health, scope
checks against caller permissions, input validation, output filtering,
timeouts/retries, per-capability rate limits, idempotency, dry-run previews,
and a full audit/tool_executions trail. The model proposes; this code disposes.
Delegated identity: when the caller presents a user token it is forwarded to
the business API (feature 8.2) — the business still enforces its own rules.
"""

from __future__ import annotations

import json
import os
import re
import time
import uuid
from typing import Any

import httpx
import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

logger = structlog.get_logger("gateway")

MAX_OUTPUT_BYTES = 50_000
PER_CAPABILITY_RATE_PER_MIN = 30
_SENSITIVE_KEY = re.compile(
    r"(?i)(password|passwd|secret|api[_-]?key|access[_-]?token|refresh[_-]?token|ssn|credit[_-]?card|cvv)"
)


class GatewayError(Exception):
    """Safe, user-presentable gateway failure."""

    def __init__(self, message: str, *, status_code: int = 502):
        super().__init__(message)
        self.status_code = status_code


def _validate_params(schema: dict[str, Any], params: dict[str, Any]) -> dict[str, Any]:
    """Minimal JSON-schema validation: required, types, no extra surprises."""
    properties = schema.get("properties", {})
    required = schema.get("required", [])
    cleaned: dict[str, Any] = {}
    for key in required:
        if key not in params:
            raise GatewayError(f"missing required parameter: {key}", status_code=422)
    for key, value in params.items():
        spec = properties.get(key)
        if spec is None:
            continue  # unknown params are dropped, not forwarded
        expected = spec.get("type")
        ok = (
            (expected == "string" and isinstance(value, str))
            or (expected == "integer" and isinstance(value, int) and not isinstance(value, bool))
            or (
                expected == "number"
                and isinstance(value, (int, float))
                and not isinstance(value, bool)
            )
            or (expected == "boolean" and isinstance(value, bool))
            or (expected in ("array", "object"))
            or expected is None
        )
        if not ok:
            raise GatewayError(f"parameter '{key}' has wrong type", status_code=422)
        if isinstance(value, str) and len(value) > 2000:
            raise GatewayError(f"parameter '{key}' too long", status_code=422)
        cleaned[key] = value
    return cleaned


def _render_url(template: str, params: dict[str, Any]) -> str:
    """Substitute {param} path segments; reject unsafe path values."""
    url = template
    for key, value in params.items():
        token = "{" + key + "}"
        if token in url:
            sval = str(value)
            if sval in ("", ".", "..") or any(ch in sval for ch in "/\\?#%"):
                raise GatewayError(f"unsafe path value for '{key}'", status_code=422)
            url = url.replace(token, sval)
    leftover = re.findall(r"\{(\w+)\}", url)
    if leftover:
        raise GatewayError(f"unresolved path parameters: {', '.join(leftover)}", status_code=422)
    return url


def _filter_output(data: Any, depth: int = 0) -> Any:
    """Output validation: redact sensitive keys, cap size (feature 8.3)."""
    if depth > 8:
        return "…"
    if isinstance(data, dict):
        out = {}
        for k, v in data.items():
            if _SENSITIVE_KEY.search(str(k)):
                out[k] = "[redacted]"
            else:
                out[k] = _filter_output(v, depth + 1)
        return out
    if isinstance(data, list):
        return [_filter_output(v, depth + 1) for v in data[:200]]
    if isinstance(data, str) and len(data) > 10_000:
        return data[:10_000] + "…"
    return data


async def _audit(
    session: AsyncSession,
    *,
    tenant: str,
    actor: str,
    action: str,
    capability_id: uuid.UUID | None,
    detail: dict[str, Any],
) -> None:
    try:
        await session.execute(
            text(
                "INSERT INTO ai_search.audit_logs (tenant_id, actor, action, capability_id, detail) "
                "VALUES (:t, :a, :act, :c, CAST(:d AS jsonb))"
            ),
            {
                "t": tenant,
                "a": actor,
                "act": action,
                "c": capability_id,
                "d": json.dumps(detail, default=str)[:4000],
            },
        )
        await session.commit()
    except Exception:  # noqa: BLE001 — audit is best-effort but logged
        logger.warning("audit write failed", action=action)


async def _record_execution(
    session: AsyncSession,
    *,
    tenant: str,
    capability: dict[str, Any],
    actor: str,
    params: dict[str, Any],
    status: str,
    latency_ms: int | None = None,
    http_status: int | None = None,
    error: str | None = None,
    dry_run: bool = False,
    idempotency_key: str | None = None,
) -> None:
    try:
        await session.execute(
            text(
                "INSERT INTO ai_search.tool_executions "
                "(tenant_id, capability_id, capability_name, actor, params_summary, "
                " status, latency_ms, http_status, idempotency_key, error, dry_run) "
                "VALUES (:t, :c, :n, :a, CAST(:p AS jsonb), :s, :l, :h, :k, :e, :d)"
            ),
            {
                "t": tenant,
                "c": capability.get("id"),
                "n": capability.get("name"),
                "a": actor,
                "p": json.dumps(params, default=str)[:2000],
                "s": status,
                "l": latency_ms,
                "h": http_status,
                "k": idempotency_key,
                "e": (error or "")[:500] or None,
                "d": dry_run,
            },
        )
        await session.commit()
    except Exception:  # noqa: BLE001
        logger.warning("tool_executions write failed")


async def _check_rate_limit(session: AsyncSession, capability_id: uuid.UUID) -> None:
    recent = (
        await session.execute(
            text(
                "SELECT count(*) FROM ai_search.tool_executions "
                "WHERE capability_id = :c AND status != 'dry_run' "
                "AND created_at > now() - interval '1 minute'"
            ),
            {"c": capability_id},
        )
    ).scalar_one()
    if recent >= PER_CAPABILITY_RATE_PER_MIN:
        raise GatewayError("capability rate limit exceeded", status_code=429)


async def _check_permissions(
    session: AsyncSession, capability: dict[str, Any], scopes: set[str]
) -> None:
    """Scope + explicit permission rules (features 8.1/8.2)."""
    required = capability.get("scope")
    if required and required not in scopes:
        raise GatewayError("missing required scope", status_code=403)
    rows = (
        await session.execute(
            text(
                "SELECT scope, effect FROM ai_search.capability_permissions "
                "WHERE capability_id = :c AND tenant_id = :t"
            ),
            {"c": capability["id"], "t": capability.get("tenant_id", "default")},
        )
    ).all()
    perms = {r[0]: r[1] for r in rows}
    for scope, effect in perms.items():
        if effect == "deny" and scope in scopes:
            raise GatewayError("capability denied by permission rule", status_code=403)


async def execute_capability(
    session: AsyncSession,
    *,
    tenant: str,
    capability: dict[str, Any],
    params: dict[str, Any],
    actor: str,
    idempotency_key: str | None = None,
    user_token: str | None = None,
    scopes: set[str] | None = None,
    dry_run: bool = False,
) -> dict[str, Any]:
    """Run an approved capability through the gateway. Returns result dict."""
    from app.core.config import get_settings

    if get_settings().actions_disabled:
        raise GatewayError("actions are temporarily disabled", status_code=503)
    status = capability.get("status")
    if status not in ("approved", "active"):
        raise GatewayError(f"capability is not executable (status={status})", status_code=403)
    if capability.get("health_status") == "down":
        raise GatewayError("capability is currently unavailable", status_code=503)
    if capability.get("shadow_mode") and not dry_run:
        # Shadow mode: validate and record, but never call upstream (feature 7.9).
        cleaned = _validate_params(capability.get("input_schema") or {}, params or {})
        url = _render_url(capability["url_template"], cleaned)
        await _record_execution(
            session,
            tenant=tenant,
            capability=capability,
            actor=actor,
            params=cleaned,
            status="shadow",
            dry_run=True,
        )
        return {"shadow": True, "would_call": {"method": capability["method"], "url": url}}

    await _check_permissions(session, capability, scopes or set())
    await _check_rate_limit(session, capability["id"])

    # Idempotency: replay returns the stored response.
    if idempotency_key:
        existing = (
            await session.execute(
                text(
                    "SELECT response FROM ai_search.idempotency_keys "
                    "WHERE key = :k AND tenant_id = :t"
                ),
                {"k": idempotency_key, "t": tenant},
            )
        ).first()
        if existing:
            resp = existing[0]
            if isinstance(resp, str):
                resp = json.loads(resp)
            return {"idempotent_replay": True, **resp}

    cleaned = _validate_params(capability.get("input_schema") or {}, params or {})
    url = _render_url(capability["url_template"], cleaned)

    if dry_run:
        await _record_execution(
            session,
            tenant=tenant,
            capability=capability,
            actor=actor,
            params=cleaned,
            status="dry_run",
            dry_run=True,
        )
        return {
            "dry_run": True,
            "method": capability["method"],
            "url": url,
            "params": cleaned,
        }

    headers = {"Accept": "application/json"}
    # Delegated identity first (feature 8.2): the user's own token, scoped by
    # the business API. Static gateway credentials are the fallback for
    # service-level capabilities.
    if user_token:
        headers["Authorization"] = (
            user_token if user_token.lower().startswith("bearer ") else f"Bearer {user_token}"
        )
    elif capability.get("auth_type") == "api_key":
        key = os.environ.get("GATEWAY_API_KEY")
        if key:
            headers["X-Api-Key"] = key
    elif capability.get("auth_type") == "bearer":
        token = os.environ.get("GATEWAY_BEARER_TOKEN")
        if token:
            headers["Authorization"] = f"Bearer {token}"

    timeout_s = max(1.0, (capability.get("timeout_ms") or 10000) / 1000)
    max_retries = max(0, min(int(capability.get("max_retries") or 1), 3))
    is_write = capability["method"] not in ("GET", "HEAD")
    if is_write and idempotency_key:
        headers["Idempotency-Key"] = idempotency_key

    await _audit(
        session,
        tenant=tenant,
        actor=actor,
        action="capability.execute",
        capability_id=capability["id"],
        detail={"method": capability["method"], "url": url.split("?")[0]},
    )

    last_exc: Exception | None = None
    for attempt in range(max_retries + 1):
        start = time.monotonic()
        try:
            async with httpx.AsyncClient(timeout=timeout_s) as client:
                req = client.build_request(
                    capability["method"],
                    url,
                    headers=headers,
                    params=cleaned if capability["method"] == "GET" else None,
                    json=cleaned if capability["method"] != "GET" else None,
                )
                resp = await client.send(req)
            latency_ms = int((time.monotonic() - start) * 1000)
            if resp.status_code < 400:
                try:
                    body = resp.json()
                except ValueError:
                    body = {"text": resp.text[:4000]}
                body = _filter_output(body)
                raw = json.dumps(body, default=str)
                if len(raw) > MAX_OUTPUT_BYTES:
                    body = {"truncated": True, "preview": raw[:MAX_OUTPUT_BYTES]}
                result = {
                    "status": resp.status_code,
                    "latency_ms": latency_ms,
                    "body": body,
                }
                if idempotency_key:
                    await session.execute(
                        text(
                            "INSERT INTO ai_search.idempotency_keys (key, tenant_id, response) "
                            "VALUES (:k, :t, CAST(:r AS jsonb)) ON CONFLICT (key) DO NOTHING"
                        ),
                        {
                            "k": idempotency_key,
                            "t": tenant,
                            "r": json.dumps(result, default=str),
                        },
                    )
                    await session.commit()
                await _record_execution(
                    session,
                    tenant=tenant,
                    capability=capability,
                    actor=actor,
                    params=cleaned,
                    status="success",
                    latency_ms=latency_ms,
                    http_status=resp.status_code,
                    idempotency_key=idempotency_key,
                )
                await _audit(
                    session,
                    tenant=tenant,
                    actor=actor,
                    action="capability.success",
                    capability_id=capability["id"],
                    detail={"status": resp.status_code, "latency_ms": latency_ms},
                )
                await session.execute(
                    text(
                        "UPDATE ai_search.capabilities SET health_status='healthy', "
                        "last_health_check=now() WHERE id=:id"
                    ),
                    {"id": capability["id"]},
                )
                await session.commit()

                # Record capability usage for learning
                from app.application import learning

                await learning.record_capability_usage(
                    session,
                    tenant=tenant,
                    capability_id=str(capability["id"]),
                    capability_name=capability.get("name", ""),
                    success=True,
                    latency_ms=latency_ms,
                )

                return result
            last_exc = GatewayError(f"upstream returned {resp.status_code}", status_code=502)
            await _record_execution(
                session,
                tenant=tenant,
                capability=capability,
                actor=actor,
                params=cleaned,
                status="http_error",
                latency_ms=latency_ms,
                http_status=resp.status_code,
                error=str(last_exc),
                idempotency_key=idempotency_key,
            )
            if resp.status_code < 500 and resp.status_code != 429:
                break  # client errors are not retryable
        except httpx.TimeoutException:
            last_exc = GatewayError("upstream timed out", status_code=504)
        except httpx.HTTPError as exc:
            last_exc = GatewayError(f"upstream unreachable: {exc}", status_code=502)
        if attempt < max_retries:
            await _backoff(attempt)

    await session.execute(
        text(
            "UPDATE ai_search.capabilities SET health_status='degraded', "
            "last_health_check=now() WHERE id=:id"
        ),
        {"id": capability["id"]},
    )
    await session.commit()
    await _audit(
        session,
        tenant=tenant,
        actor=actor,
        action="capability.failed",
        capability_id=capability["id"],
        detail={"error": str(last_exc)},
    )
    raise last_exc or GatewayError("execution failed")


async def _backoff(attempt: int) -> None:
    import asyncio

    await asyncio.sleep(min(2**attempt, 4))
