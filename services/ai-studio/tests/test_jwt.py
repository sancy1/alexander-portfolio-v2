"""JWT validation tests — mirrors jwt.go contract (S03)."""
from __future__ import annotations

import time
import uuid

import jwt as pyjwt
import pytest

from app.core.config import get_settings
from app.core.jwt import JwtValidationError, validate_token

SECRET = "test-secret-key-that-is-at-least-32-chars-long!!"


def _make_token(**overrides) -> str:
    now = int(time.time())
    payload = {
        "NameIdentifier": str(uuid.uuid4()),
        "type": "user",
        "email": "user@example.com",
        "name": "Test User",
        "iat": now,
        "exp": now + 3600,
        "iss": "auth-service",
        "aud": "portfolio-api",
    }
    payload.update(overrides)
    return pyjwt.encode(payload, SECRET, algorithm="HS256")


@pytest.fixture(autouse=True)
def _settings(monkeypatch):
    monkeypatch.setenv("JWT_SECRET", SECRET)
    monkeypatch.setenv("JWT_ISSUER", "auth-service")
    monkeypatch.setenv("JWT_AUDIENCE", "portfolio-api")
    monkeypatch.setenv("DATABASE_URL", "postgresql+asyncpg://u:p@localhost/db")
    get_settings.cache_clear()
    yield
    get_settings.cache_clear()


def test_valid_token_returns_user():
    uid = uuid.uuid4()
    token = _make_token(NameIdentifier=str(uid))
    user = validate_token(token)
    assert user.user_id == uid
    assert user.user_type == "user"
    assert user.email == "user@example.com"


def test_expired_token_rejected():
    token = _make_token(exp=int(time.time()) - 10)
    with pytest.raises(JwtValidationError):
        validate_token(token)


def test_missing_exp_rejected():
    now = int(time.time())
    payload = {
        "NameIdentifier": str(uuid.uuid4()),
        "iat": now,
        "iss": "auth-service",
        "aud": "portfolio-api",
    }
    token = pyjwt.encode(payload, SECRET, algorithm="HS256")
    with pytest.raises(JwtValidationError):
        validate_token(token)


def test_wrong_signature_rejected():
    token = _make_token()
    bad = token[:-5] + "xxxxx"
    with pytest.raises(JwtValidationError):
        validate_token(bad)


def test_wrong_issuer_rejected():
    token = _make_token(iss="evil-service")
    with pytest.raises(JwtValidationError):
        validate_token(token)


def test_wrong_audience_rejected():
    token = _make_token(aud="other-api")
    with pytest.raises(JwtValidationError):
        validate_token(token)


def test_missing_user_id_rejected():
    now = int(time.time())
    payload = {"iat": now, "exp": now + 3600, "iss": "auth-service", "aud": "portfolio-api"}
    token = pyjwt.encode(payload, SECRET, algorithm="HS256")
    with pytest.raises(JwtValidationError):
        validate_token(token)


def test_admin_type_mapped():
    token = _make_token(type="admin")
    user = validate_token(token)
    assert user.user_type == "admin"
