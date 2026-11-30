"""Shared dependencies: DB session, visitor identity, admin guard, risk gate."""

from __future__ import annotations

import uuid

import httpx
import structlog
from fastapi import Depends, HTTPException, Request, status
from fastapi.security import HTTPAuthorizationCredentials, HTTPBearer
from sqlalchemy.ext.asyncio import AsyncSession

from app.core import session as anon_session
from app.core.config import get_settings
from app.core.jwt import AuthUser, JwtValidationError, validate_token
from app.core.session import Visitor
from app.infrastructure.database import get_session

logger = structlog.get_logger("deps")
_bearer = HTTPBearer(auto_error=False)

TENANT = "default"


async def db_session() -> AsyncSession:
    async for s in get_session():
        yield s


def _visitor_from_request(
    request: Request, credentials: HTTPAuthorizationCredentials | None
) -> Visitor:
    """Resolve visitor identity: real JWT wins, else signed anon cookie, else new anon."""
    settings = get_settings()

    if credentials is not None:
        try:
            user: AuthUser = validate_token(credentials.credentials)
            return Visitor(
                subject=f"user:{user.user_id}",
                is_admin=user.user_type == "admin",
                user_id=str(user.user_id),
                anonymous=False,
            )
        except JwtValidationError:
            pass  # fall through to anonymous — search must work without an account

    cookie_token = request.cookies.get(settings.session_cookie_name)
    if cookie_token:
        subject = anon_session.read_anon_token(cookie_token)
        if subject:
            return Visitor(subject=subject, is_admin=False, user_id=None, anonymous=True)

    # No usable identity — issue a fresh anonymous session.
    new_token = anon_session.issue_anon_token()
    subject = anon_session.read_anon_token(new_token) or f"anon:{uuid.uuid4()}"
    request.state.new_session_token = new_token
    return Visitor(subject=subject, is_admin=False, user_id=None, anonymous=True)


async def get_visitor(
    request: Request,
    credentials: HTTPAuthorizationCredentials | None = Depends(_bearer),
) -> Visitor:
    return _visitor_from_request(request, credentials)


async def require_admin(
    request: Request,
    credentials: HTTPAuthorizationCredentials | None = Depends(_bearer),
) -> AuthUser:
    """Admin-only dependency — requires a valid user JWT with admin type."""
    if credentials is None:
        raise HTTPException(status_code=status.HTTP_401_UNAUTHORIZED, detail="Missing bearer token")
    try:
        user = validate_token(credentials.credentials)
    except JwtValidationError as exc:
        raise HTTPException(status_code=status.HTTP_401_UNAUTHORIZED, detail=str(exc)) from exc
    if user.user_type != "admin":
        raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="admin only")
    return user


async def check_risk_gate(request: Request, visitor: Visitor, action: str) -> None:
    """Optional risk-service decision check. Fail-open unless RISK_FAIL_CLOSED."""
    settings = get_settings()
    if not settings.risk_service_url:
        return
    try:
        async with httpx.AsyncClient(timeout=5.0) as client:
            r = await client.post(
                f"{settings.risk_service_url.rstrip('/')}/api/v1/risk/decisions",
                json={
                    "service": "ai-search-service",
                    "actorId": visitor.subject,
                    "action": action,
                    "ipAddress": request.client.host if request.client else None,
                    "requestId": request.headers.get("x-correlation-id") or str(uuid.uuid4()),
                    "signals": {"anonymous": visitor.anonymous},
                },
                headers={"X-Api-Key": settings.inter_service_api_key}
                if settings.inter_service_api_key
                else {},
            )
        if r.status_code == 200:
            decision = r.json().get("decision", "allow")
            if decision == "deny":
                raise HTTPException(status_code=403, detail="Request denied by risk policy")
            if decision == "throttle":
                raise HTTPException(status_code=429, detail="Request throttled by risk policy")
    except HTTPException:
        raise
    except Exception as exc:
        logger.warning("risk gate unavailable", error=str(exc))
        if settings.risk_fail_closed:
            raise HTTPException(status_code=503, detail="Risk service unavailable") from exc
