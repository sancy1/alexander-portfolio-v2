"""Anonymous visitor sessions — signed cookie token, no account required.

Visitors get a server-signed session id (PyJWT, typ="ais_anon") stored in an
HttpOnly cookie. It binds conversation history and rate-limit identity. A real
user JWT, when present, takes precedence for subject binding.
"""
from __future__ import annotations

import time
import uuid
from dataclasses import dataclass

import jwt

from app.core.config import get_settings

ANON_TYP = "ais_anon"


@dataclass(frozen=True)
class Visitor:
    subject: str          # stable id: "anon:<uuid>" or "user:<uuid>"
    is_admin: bool
    user_id: str | None   # real user id when authenticated
    anonymous: bool


def issue_anon_token() -> str:
    settings = get_settings()
    now = int(time.time())
    payload = {
        "sub": str(uuid.uuid4()),
        "typ": ANON_TYP,
        "iat": now,
        "exp": now + settings.session_ttl_days * 86400,
    }
    return jwt.encode(payload, settings.jwt_secret, algorithm="HS256")


def read_anon_token(token: str) -> str | None:
    """Return the anonymous subject id, or None if invalid/expired."""
    settings = get_settings()
    try:
        payload = jwt.decode(
            token,
            settings.jwt_secret,
            algorithms=["HS256"],
            options={"require": ["exp"]},
        )
    except jwt.PyJWTError:
        return None
    if payload.get("typ") != ANON_TYP:
        return None
    sub = payload.get("sub")
    return f"anon:{sub}" if sub else None
