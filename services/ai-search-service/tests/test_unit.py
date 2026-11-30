"""Unit tests that don't need a database."""

from __future__ import annotations

import os

import pytest

os.environ.setdefault("JWT_SECRET", "x" * 40)
os.environ.setdefault("DATABASE_URL", "postgresql+asyncpg://u:p@localhost/db")

from app.application.ingestion import chunk
from app.core.session import issue_anon_token, read_anon_token


def test_chunk_packs_paragraphs():
    text = "\n\n".join(f"Paragraph {i} " + "word " * 50 for i in range(10))
    parts = chunk(text, max_chars=500)
    assert len(parts) > 1
    assert all(len(p) <= 500 for p in parts)
    assert " ".join(parts).count("Paragraph") == 10


def test_chunk_splits_oversized_paragraph():
    parts = chunk("x" * 3000, max_chars=1000)
    assert all(len(p) <= 1000 for p in parts)


def test_anon_token_roundtrip(monkeypatch):
    monkeypatch.setenv("JWT_SECRET", "x" * 40)
    monkeypatch.setenv("DATABASE_URL", "postgresql+asyncpg://u:p@localhost/db")
    from app.core.config import get_settings

    get_settings.cache_clear()
    token = issue_anon_token()
    subject = read_anon_token(token)
    assert subject is not None
    assert subject.startswith("anon:")
    assert read_anon_token("garbage") is None
    get_settings.cache_clear()


def test_mask_hint():
    from app.core.crypto import mask_hint

    assert mask_hint("sk-1234567890abcdef") == "****cdef"
    assert mask_hint("short") == "****"


def test_rate_limiter_bounds_keys():
    from app.core.ratelimit import RateLimiter

    limiter = RateLimiter()
    limiter.MAX_KEYS = 10
    for i in range(50):
        assert limiter.allow(f"k{i}", limit=100)
    assert len(limiter._hits) <= 10


def test_client_ip_trusts_xff_only_from_private_peer():
    from starlette.requests import Request

    from app.core.ratelimit import client_ip

    def req(peer: str, xff: str | None = None) -> Request:
        headers = [(b"x-forwarded-for", xff.encode())] if xff else []
        scope = {
            "type": "http",
            "method": "GET",
            "path": "/",
            "headers": headers,
            "client": (peer, 1234),
            "server": ("test", 80),
            "scheme": "http",
            "query_string": b"",
        }
        return Request(scope)

    # Public peer: XFF ignored (cannot be spoofed).
    assert client_ip(req("8.8.8.8", "1.2.3.4")) == "8.8.8.8"
    # Private proxy peer: XFF honored.
    assert client_ip(req("10.0.0.5", "198.51.100.7, 10.0.0.1")) == "198.51.100.7"


def test_push_document_rejects_non_public_visibility():
    from pydantic import ValidationError

    from app.api.v1.routes.knowledge import PushDocument

    with pytest.raises(ValidationError):
        PushDocument(
            external_id="x",
            url="https://x",
            title="t",
            text="c",
            visibility="authenticated",
        )
    doc = PushDocument(external_id="x", url="https://x", title="t", text="c")
    assert doc.visibility == "public"


def test_push_document_caps_metadata():
    from pydantic import ValidationError

    from app.api.v1.routes.knowledge import PushDocument

    with pytest.raises(ValidationError):
        PushDocument(
            external_id="x",
            url="https://x",
            title="t",
            text="c",
            metadata={"blob": "x" * 20_000},
        )


def test_query_normalize_and_intent():
    from app.application.query import detect_intent, normalize

    assert normalize("  Hello,   WORLD! ") == "hello world"
    assert detect_intent("hello world", "hello") == "clarify"
    assert detect_intent("pricing plans", "pricing plans") == "chat"
    assert detect_intent("book a table for tonight", "book a table") == "action"
    long_q = "what is the detailed refund policy for annual enterprise plans with monthly billing"
    assert detect_intent(long_q, long_q) == "search"


def test_query_context_resolution():
    from app.application.query import resolve_context

    history = [
        {"role": "user", "content": "tell me about pricing"},
        {"role": "assistant", "content": "..."},
    ]
    assert "pricing" in resolve_context("what about annual?", history)
    assert (
        resolve_context("detailed refund policy for enterprise annual plans", history)
        == "detailed refund policy for enterprise annual plans"
    )


def test_gateway_param_validation():
    from app.application.gateway import GatewayError, _validate_params

    schema = {
        "type": "object",
        "properties": {"city": {"type": "string"}, "days": {"type": "integer"}},
        "required": ["city"],
    }
    assert _validate_params(schema, {"city": "Paris", "days": 3, "evil": "x"}) == {
        "city": "Paris",
        "days": 3,
    }
    try:
        _validate_params(schema, {"days": 3})
        raise AssertionError("should have raised")
    except GatewayError:
        pass
    try:
        _validate_params(schema, {"city": "x" * 3000})
        raise AssertionError("should have raised")
    except GatewayError:
        pass


def test_curated_match_contains():
    import asyncio

    from app.application.curated import match_curated

    class FakeResult:
        def __init__(self, rows):
            self._rows = rows

        def all(self):
            return self._rows

    class FakeSession:
        async def execute(self, *a, **k):
            return FakeResult([("refund", "contains", "Refunds within 30 days.", [], 5)])

    match = asyncio.run(
        match_curated(FakeSession(), tenant="default", query="What is the refund policy?")
    )
    assert match is not None
    assert "30 days" in match.answer


def test_validate_token_rejects_anon_typ(monkeypatch):
    import time

    import jwt as pyjwt

    from app.core import jwt as jwt_mod

    monkeypatch.setenv("JWT_SECRET", "x" * 40)
    monkeypatch.setenv("DATABASE_URL", "postgresql+asyncpg://u:p@localhost/db")
    from app.core.config import get_settings

    get_settings.cache_clear()
    now = int(time.time())
    token = pyjwt.encode(
        {
            "sub": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
            "typ": "ais_anon",
            "iat": now,
            "exp": now + 3600,
            "iss": "auth-service",
            "aud": "portfolio-api",
        },
        "x" * 40,
        algorithm="HS256",
    )
    with pytest.raises(jwt_mod.JwtValidationError):
        jwt_mod.validate_token(token)
    get_settings.cache_clear()
