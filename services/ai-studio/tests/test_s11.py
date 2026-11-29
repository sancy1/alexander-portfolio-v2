"""S11 tests: SSRF guard, secret redaction, risk client fail-closed."""

from __future__ import annotations

import os
import uuid

import pytest

os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"
os.environ["RISK_SERVICE_URL"] = "http://127.0.0.1:1"  # unreachable -> fail closed

from app.core.config import get_settings
from app.core.ssrf import SsrfError, check_url_safe
from app.core.redaction import redact_secrets
from app.infrastructure.risk_client import RiskClient, RiskServiceUnavailable

get_settings.cache_clear()


# ---- SSRF ----


@pytest.mark.parametrize(
    "url",
    [
        "http://example.com/x",  # http rejected
        "https://localhost/x",
        "https://127.0.0.1/x",
        "https://169.254.169.254/latest/meta-data",
        "https://10.0.0.5/internal",
        "https://192.168.1.1/admin",
        "https://[::1]/x",
    ],
)
def test_ssrf_rejects_unsafe(url):
    with pytest.raises(SsrfError):
        check_url_safe(url)


def test_ssrf_allows_public_https():
    assert check_url_safe("https://api.openai.com/v1/chat") == "https://api.openai.com/v1/chat"


# ---- Redaction ----


def test_redaction_scrubs_secrets():
    event = {
        "msg": "calling provider",
        "api_key": "sk-testkey12345",
        "jwt": "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.signature",
        "nested": "password=hunter2secret",
    }
    out = redact_secrets(None, None, dict(event))
    assert "sk-testkey12345" not in str(out)
    assert "eyJhbGciOiJIUzI1NiJ9" not in str(out)
    assert "hunter2secret" not in str(out)
    assert "[REDACTED]" in str(out)


def test_redaction_leaves_clean_events():
    event = {"msg": "hello", "user_id": str(uuid.uuid4())}
    out = redact_secrets(None, None, dict(event))
    assert out["msg"] == "hello"


# ---- Risk client fail-closed ----


@pytest.mark.asyncio
async def test_risk_client_fails_closed_when_down():
    client = RiskClient(base_url="http://127.0.0.1:1", api_key="k")
    with pytest.raises(RiskServiceUnavailable):
        await client.decide("ai-studio", "generation", actor_id=str(uuid.uuid4()))
    await client.aclose()
