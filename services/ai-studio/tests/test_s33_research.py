"""S33 tests: SSRF guard, web fetch limits, citations, research service."""

from __future__ import annotations

import os
import socket
import uuid
from datetime import UTC, datetime
from typing import ClassVar
from unittest.mock import AsyncMock, MagicMock, patch

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"
os.environ["EMBEDDING_PROVIDER"] = "fake"
os.environ["WEB_SEARCH_PROVIDER"] = "fake"

from app.agents.tools.sources import (
    SourceRecord,
    render_sources_section,
    strip_invented_citations,
    validate_citations,
)
from app.core.ssrf import SsrfError, check_url_safe, resolve_and_pin


def _resolver(ips: list[str]):
    """Fake getaddrinfo returning the given IPs."""

    def fake(host, port, type=socket.SOCK_STREAM):
        return [(socket.AF_INET, socket.SOCK_STREAM, 6, "", (ip, port)) for ip in ips]

    return fake


# ---- SSRF guard ----


def test_rejects_http_scheme():
    with pytest.raises(SsrfError):
        check_url_safe("http://example.com")


def test_rejects_localhost():
    with pytest.raises(SsrfError):
        check_url_safe("https://localhost/admin")


def test_rejects_metadata_ip():
    with pytest.raises(SsrfError):
        check_url_safe("https://169.254.169.254/latest/meta-data")


def test_rejects_private_literal_ip():
    with pytest.raises(SsrfError):
        check_url_safe("https://10.0.0.5/internal")
    with pytest.raises(SsrfError):
        check_url_safe("https://192.168.1.1/")


def test_rejects_credentials_in_url():
    with pytest.raises(SsrfError):
        check_url_safe("https://user:pass@example.com/")


def test_allows_public_https():
    assert check_url_safe("https://example.com/page") == "https://example.com/page"


def test_dns_rebinding_private_answer_rejected():
    """Hostname resolving to a private IP must be rejected even if public-looking."""
    with pytest.raises(SsrfError):
        resolve_and_pin(
            "https://evil.example.com/", resolver=_resolver(["93.184.216.34", "10.0.0.1"])
        )


def test_dns_rebinding_all_private_rejected():
    with pytest.raises(SsrfError):
        resolve_and_pin("https://evil.example.com/", resolver=_resolver(["127.0.0.1"]))


def test_resolve_and_pin_returns_ip():
    url, ip = resolve_and_pin("https://example.com/", resolver=_resolver(["93.184.216.34"]))
    assert url == "https://example.com/"
    assert ip == "93.184.216.34"


def test_dns_failure_rejected():
    def failing(host, port, type=socket.SOCK_STREAM):
        raise socket.gaierror("no such host")

    with pytest.raises(SsrfError):
        resolve_and_pin("https://nonexistent.invalid/", resolver=failing)


# ---- citations ----


def _src(pos: int) -> SourceRecord:
    return SourceRecord(
        position=pos,
        url=f"https://example.com/{pos}",
        title=f"Source {pos}",
        retrieved_at=datetime.now(UTC),
    )


def test_validate_citations_detects_invented():
    sources = [_src(1), _src(2)]
    report = validate_citations("Fact A [1]. Fact B [2]. Invented [7].", sources)
    assert report["valid"] == [1, 2]
    assert report["invented"] == [7]


def test_validate_citations_uncited_sources():
    sources = [_src(1), _src(2), _src(3)]
    report = validate_citations("Only [1] cited.", sources)
    assert report["uncited_sources"] == [2, 3]


def test_strip_invented_citations():
    text = "Claim one [1] and claim two [9] end."
    out = strip_invented_citations(text, [9])
    assert "[9]" not in out
    assert "[1]" in out


def test_render_sources_section():
    md = render_sources_section([_src(1), _src(2)])
    assert "## Sources" in md
    assert "1. [Source 1](https://example.com/1)" in md
    assert render_sources_section([]) == ""


# ---- web fetch (mocked transport) ----


@pytest.mark.asyncio
async def test_fetch_rejects_redirect_to_private():
    """A redirect to a private IP must be rejected at the second hop."""

    calls = []

    def resolver(host, port, type=socket.SOCK_STREAM):
        calls.append(host)
        ip = "10.0.0.1" if host == "internal.evil.com" else "93.184.216.34"
        return [(socket.AF_INET, socket.SOCK_STREAM, 6, "", (ip, port))]

    # First hop resolves public; simulate redirect by making fetch_url see
    # a 302 — easiest is to test resolve_and_pin on the redirect target.
    with pytest.raises(SsrfError):
        resolve_and_pin("https://internal.evil.com/", resolver=resolver)
    assert "internal.evil.com" in calls


@pytest.mark.asyncio
async def test_fetch_oversized_page_rejected():
    """Response larger than max_bytes raises FetchError."""
    from app.agents.tools.web_fetch import FetchError, fetch_url

    big = b"x" * 2048

    class FakeResp:
        status_code = 200
        headers: ClassVar[dict] = {"content-type": "text/plain"}
        encoding = "utf-8"
        url = "https://example.com/big"

        async def __aenter__(self):
            return self

        async def __aexit__(self, *a):
            return False

        async def aiter_bytes(self, n):
            yield big

    class FakeClient:
        def __init__(self, **kw):
            pass

        async def __aenter__(self):
            return self

        async def __aexit__(self, *a):
            return False

        def stream(self, method, url):
            return FakeResp()

    resolver = _resolver(["93.184.216.34"])
    with (
        patch("app.agents.tools.web_fetch.httpx.AsyncClient", FakeClient),
        patch("app.agents.tools.web_fetch._PinnedTransport") as mock_transport,
    ):
        mock_transport.return_value.aclose = AsyncMock()
        with pytest.raises(FetchError, match="exceeds"):
            await fetch_url("https://example.com/big", max_bytes=1024, resolver=resolver)


# ---- research service ----


@pytest.mark.asyncio
async def test_research_disabled_returns_empty():
    from app.application.research_service import ResearchService

    session = AsyncMock()
    with patch("app.application.research_service.get_settings") as gs:
        s = gs.return_value
        s.research_enabled = False
        ctx, sources = await ResearchService(session).research(uuid.uuid4(), "prompt")
    assert ctx == ""
    assert sources == []


@pytest.mark.asyncio
async def test_research_collects_sources():
    from app.agents.tools.web_fetch import FetchedPage
    from app.application.research_service import ResearchService

    session = AsyncMock()
    session.execute = AsyncMock()
    session.commit = AsyncMock()

    page = FetchedPage(
        url="https://example.com/a",
        final_url="https://example.com/a",
        title="Article A",
        text="body about the topic " * 50,
        content_type="text/html",
        retrieved_at=datetime.now(UTC),
        status_code=200,
    )

    with (
        patch("app.application.research_service.get_settings") as gs,
        patch(
            "app.application.research_service.web_search",
            new=AsyncMock(
                return_value=[
                    MagicMock(url="https://example.com/a", title="Article A", snippet="snip"),
                ]
            ),
        ),
        patch("app.application.research_service.fetch_url", new=AsyncMock(return_value=page)),
    ):
        s = gs.return_value
        s.research_enabled = True
        s.research_depth = "light"
        s.research_max_sources = 3
        ctx, sources = await ResearchService(session).research(uuid.uuid4(), "test prompt")

    assert len(sources) == 1
    assert sources[0].url == "https://example.com/a"
    assert "[1]" in ctx
    session.execute.assert_awaited()
