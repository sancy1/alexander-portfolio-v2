"""JWT validation — PyJWT HS256, mirrors notification-service jwt.go exactly (S03).

Rules (must match the .NET JwtGenerator and Go jwt.go):
- Algorithm allowlist: HS256 only.
- iss/aud validated when configured.
- exp REQUIRED — tokens without expiry are rejected.
- Claims: NameIdentifier (user Guid) -> user_id, type/role -> user_type.
"""

from __future__ import annotations

import uuid
from dataclasses import dataclass

import jwt
from jwt import PyJWKClient, PyJWTError

from app.core.config import get_settings

ALLOWED_ALGORITHMS = ["HS256"]
ASYMMETRIC_ALGORITHMS = ["RS256", "ES256", "EdDSA"]

_jwks_clients: dict[str, PyJWKClient] = {}


def _jwks_client(url: str) -> PyJWKClient:
    client = _jwks_clients.get(url)
    if client is None:
        client = PyJWKClient(url, cache_keys=True, lifespan=3600)
        _jwks_clients[url] = client
    return client


class JwtValidationError(Exception):
    """Raised when a token fails validation."""


@dataclass(frozen=True)
class AuthUser:
    user_id: uuid.UUID
    user_type: str  # "admin" | "user"
    email: str | None
    name: str | None


def validate_token(token: str) -> AuthUser:
    """Validate an HS256 JWT and return the authenticated user.

    Raises JwtValidationError on any failure (bad signature, expired,
    missing exp, wrong iss/aud, malformed claims).
    """
    settings = get_settings()

    try:
        header_alg = jwt.get_unverified_header(token).get("alg", "")
        if settings.jwks_url and header_alg in ASYMMETRIC_ALGORITHMS:
            # S42/M-07: asymmetric tokens verified via JWKS.
            kid = jwt.get_unverified_header(token).get("kid")
            signing_key = _jwks_client(settings.jwks_url).get_signing_key(kid)
            payload = jwt.decode(
                token,
                signing_key.key,
                algorithms=ASYMMETRIC_ALGORITHMS,
                issuer=settings.jwt_issuer,
                audience=settings.jwt_audience,
                options={"require": ["exp", "iat"]},
            )
        else:
            # HS256 shared-secret path (legacy + transition fallback).
            # JWT_ALLOW_HS256=false sunsets this path once all tokens are RS256.
            if not settings.jwt_allow_hs256:
                raise JwtValidationError("HS256 tokens are no longer accepted")
            payload = jwt.decode(
                token,
                settings.jwt_secret,
                algorithms=ALLOWED_ALGORITHMS,
                issuer=settings.jwt_issuer,
                audience=settings.jwt_audience,
                options={"require": ["exp", "iat"]},
            )
    except PyJWTError as exc:
        raise JwtValidationError(str(exc)) from exc

    # exp is enforced by PyJWT via require + validate_exp; double-check presence
    # because some PyJWT versions only warn.
    if "exp" not in payload:
        raise JwtValidationError("token missing exp claim")

    sub = payload.get("NameIdentifier") or payload.get("sub")
    if not sub:
        raise JwtValidationError("token missing NameIdentifier/sub claim")
    try:
        user_id = uuid.UUID(str(sub))
    except (ValueError, AttributeError) as exc:
        raise JwtValidationError("NameIdentifier is not a valid Guid") from exc

    user_type = payload.get("type") or payload.get("role") or payload.get("Role") or ""
    user_type = str(user_type).lower()

    return AuthUser(
        user_id=user_id,
        user_type=user_type,
        email=payload.get("email") or payload.get("Email"),
        name=payload.get("name") or payload.get("Name"),
    )
