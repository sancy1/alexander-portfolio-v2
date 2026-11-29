"""Custom provider service unit tests — URL guard, key encryption, views."""
from __future__ import annotations

import os
import uuid
from unittest.mock import AsyncMock, MagicMock

import pytest

os.environ["BYOK_MASTER_KEY"] = "a" * 64
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.application.byok_service import ByokError  # noqa: E402
from app.application.custom_provider_service import CustomProviderService  # noqa: E402
from app.domain.models import UserAIProvider  # noqa: E402


def _svc():
    session = AsyncMock()
    return CustomProviderService(session), session


@pytest.mark.parametrize("url", [
    "http://api.groq.com/openai/v1",       # http rejected
    "https://localhost:8080/v1",           # localhost blocked
    "https://169.254.169.254/latest",      # cloud metadata
    "https://10.0.0.5/v1",                 # private literal IP
])
def test_unsafe_urls_rejected(url):
    svc, _ = _svc()
    with pytest.raises(ByokError) as ei:
        svc._check_url(url)  # noqa: SLF001
    assert ei.value.code == "UNSAFE_URL"


@pytest.mark.parametrize("url", [
    "https://api.groq.com/openai/v1",
    "https://openrouter.ai/api/v1",
    "https://api.openai.com/v1",
])
def test_safe_urls_accepted(url):
    svc, _ = _svc()
    svc._check_url(url)  # noqa: SLF001 — must not raise


def test_encrypt_key_into_and_decrypt():
    svc, _ = _svc()
    row = UserAIProvider(user_id=uuid.uuid4(), name="groq",
                         base_url="https://api.groq.com/openai/v1")
    svc._encrypt_key_into(row, "gsk_test_key_12345")  # noqa: SLF001
    assert row.ciphertext and row.masked_hint == "gsk_...2345"
    assert "gsk_test_key_12345" not in (row.ciphertext or "")
    # Decrypt round-trip via static helper
    assert CustomProviderService._decrypt_key(row) == "gsk_test_key_12345"  # noqa: SLF001


def test_decrypt_key_none_safe():
    assert CustomProviderService._decrypt_key(None) is None  # noqa: SLF001
    empty = UserAIProvider(user_id=uuid.uuid4(), name="x", base_url="https://x.com")
    assert CustomProviderService._decrypt_key(empty) is None  # noqa: SLF001
