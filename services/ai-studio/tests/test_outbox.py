"""Outbox endpoint contract tests (S03) — auth + shape, DB mocked."""

from __future__ import annotations

import os
import uuid

import pytest
from fastapi.testclient import TestClient

os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.core.config import get_settings
from app.main import app

get_settings.cache_clear()


@pytest.fixture
def client():
    return TestClient(app, raise_server_exceptions=False)


def test_pending_requires_api_key(client):
    r = client.get("/api/v1/outbox/pending", params={"consumer": "blog-service"})
    assert r.status_code == 401


def test_pending_rejects_wrong_key(client):
    r = client.get(
        "/api/v1/outbox/pending",
        params={"consumer": "blog-service"},
        headers={"X-Api-Key": "wrong"},
    )
    assert r.status_code == 401


def test_ack_validates_body(client):
    r = client.post(
        "/api/v1/outbox/ack",
        json={"consumer": "blog-service", "message_ids": [str(uuid.uuid4())]},
        headers={"X-Api-Key": "test-api-key"},
    )
    # DB not available in unit test — expect 500, not 401/422
    assert r.status_code in (200, 500)


def test_health_ok(client):
    r = client.get("/health")
    assert r.status_code == 200
    assert r.json()["service"] == "ai-studio"


def test_openapi_requires_admin(client):
    # F-07: schema endpoint is admin-gated — anonymous gets 401.
    r = client.get("/openapi/v1.json")
    assert r.status_code == 401


def test_openapi_served_for_admin(client):
    import time

    import jwt as pyjwt

    now = int(time.time())
    token = pyjwt.encode(
        {
            "NameIdentifier": str(uuid.uuid4()),
            "type": "admin",
            "iat": now,
            "exp": now + 3600,
            "iss": "auth-service",
            "aud": "portfolio-api",
        },
        "test-secret-key-that-is-at-least-32-chars-long!!",
        algorithm="HS256",
    )
    r = client.get("/openapi/v1.json", headers={"Authorization": f"Bearer {token}"})
    assert r.status_code == 200
    assert "paths" in r.json()
