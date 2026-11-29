"""SSRF-guarded web fetch (S33) — v2.1 §10.3.

Every request — including each redirect hop — goes through
``app.core.ssrf.resolve_and_pin`` and connects to the validated IP via a
pinned transport (original hostname preserved for SNI/Host/cert checks).

Limits: https only, ≤3 redirects, size cap, per-request timeout,
text/html|plain content types only, no credential forwarding.
"""

from __future__ import annotations

import socket
from dataclasses import dataclass
from datetime import UTC, datetime
from html.parser import HTMLParser
from typing import ClassVar
from urllib.parse import urljoin

import httpx
import structlog

from app.core.config import get_settings
from app.core.ssrf import resolve_and_pin

logger = structlog.get_logger("web_fetch")

MAX_REDIRECTS = 3
_USER_AGENT = "AlexanderAI-Studio/1.0 (+https://alexander.portfolio)"
_ALLOWED_CONTENT_PREFIXES = ("text/html", "text/plain", "application/xhtml+xml")


class FetchError(Exception):
    """Fetch failed (network, SSRF, size, content-type)."""


@dataclass
class FetchedPage:
    url: str
    final_url: str
    title: str
    text: str
    content_type: str
    retrieved_at: datetime
    status_code: int


class _PinnedTransport(httpx.AsyncBaseTransport):
    """Connect to a pre-validated IP while preserving host for SNI/Host.

    httpcore honours the ``sni_hostname`` extension for TLS SNI *and*
    certificate hostname verification, so the cert is still checked against
    the original hostname — only the TCP destination is pinned.
    """

    def __init__(self, pinned_ip: str) -> None:
        self._inner = httpx.AsyncHTTPTransport()
        self._ip = pinned_ip

    async def handle_async_request(self, request: httpx.Request) -> httpx.Response:
        host = request.url.host or ""
        port = request.url.port or 443
        new_url = request.url.copy_with(host=self._ip, port=port)
        headers = request.headers.copy()
        headers["Host"] = host if port == 443 else f"{host}:{port}"
        extensions = dict(request.extensions)
        extensions["sni_hostname"] = host
        pinned_request = httpx.Request(
            request.method,
            new_url,
            headers=headers,
            content=request.content,
            extensions=extensions,
        )
        return await self._inner.handle_async_request(pinned_request)

    async def aclose(self) -> None:
        await self._inner.aclose()


class _TextExtractor(HTMLParser):
    """Minimal HTML→text: drops script/style, keeps visible text + <title>."""

    _SKIP: ClassVar[set[str]] = {"script", "style", "noscript", "template", "svg"}

    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self._skip_depth = 0
        self._in_title = False
        self.title_parts: list[str] = []
        self.text_parts: list[str] = []

    def handle_starttag(self, tag, attrs):
        if tag in self._SKIP:
            self._skip_depth += 1
        elif tag == "title":
            self._in_title = True
        elif tag in ("p", "div", "br", "li", "h1", "h2", "h3", "h4", "tr", "section", "article"):
            self.text_parts.append("\n")

    def handle_endtag(self, tag):
        if tag in self._SKIP and self._skip_depth:
            self._skip_depth -= 1
        elif tag == "title":
            self._in_title = False

    def handle_data(self, data):
        if self._skip_depth:
            return
        if self._in_title:
            self.title_parts.append(data)
        self.text_parts.append(data)

    def result(self) -> tuple[str, str]:
        title = " ".join("".join(self.title_parts).split())[:300]
        raw = "".join(self.text_parts)
        lines = [" ".join(line.split()) for line in raw.splitlines()]
        text = "\n".join(line for line in lines if line)[:20000]
        return title, text


def _extract(html: str) -> tuple[str, str]:
    parser = _TextExtractor()
    try:
        parser.feed(html)
    except Exception as exc:  # noqa: BLE001 — malformed HTML still yields partial text
        logger.debug("html parse truncated", error=str(exc))
    return parser.result()


async def fetch_url(
    url: str,
    *,
    max_bytes: int | None = None,
    timeout: float | None = None,
    max_redirects: int = MAX_REDIRECTS,
    resolver=socket.getaddrinfo,
) -> FetchedPage:
    """Fetch a URL through the SSRF guard. Raises FetchError/SsrfError."""
    settings = get_settings()
    max_bytes = max_bytes or settings.web_fetch_max_bytes
    timeout = timeout or settings.web_fetch_timeout_seconds

    current = url
    for _hop in range(max_redirects + 1):
        safe_url, pinned_ip = resolve_and_pin(current, resolver=resolver)
        transport = _PinnedTransport(pinned_ip)
        try:
            async with (
                httpx.AsyncClient(
                    transport=transport,
                    timeout=httpx.Timeout(timeout),
                    follow_redirects=False,
                    headers={
                        "User-Agent": _USER_AGENT,
                        "Accept": "text/html,application/xhtml+xml,text/plain;q=0.9,*/*;q=0.1",
                        "Accept-Encoding": "identity",
                    },
                ) as client,
                client.stream("GET", safe_url) as resp,
            ):
                if resp.status_code in (301, 302, 303, 307, 308):
                    location = resp.headers.get("location")
                    if not location:
                        raise FetchError("redirect without Location")
                    current = urljoin(str(resp.url), location)
                    continue
                if resp.status_code != 200:
                    raise FetchError(f"HTTP {resp.status_code}")

                content_type = (
                    (resp.headers.get("content-type") or "").split(";")[0].strip().lower()
                )
                if not content_type.startswith(_ALLOWED_CONTENT_PREFIXES):
                    raise FetchError(f"unsupported content-type: {content_type or 'unknown'}")

                chunks: list[bytes] = []
                total = 0
                async for chunk in resp.aiter_bytes(65536):
                    total += len(chunk)
                    if total > max_bytes:
                        raise FetchError(f"response exceeds {max_bytes} bytes")
                    chunks.append(chunk)
                body = b"".join(chunks)
        finally:
            await transport.aclose()

        text_body = body.decode(resp.encoding or "utf-8", errors="replace")
        if content_type.startswith("text/html") or content_type == "application/xhtml+xml":
            title, text = _extract(text_body)
        else:
            title, text = "", text_body[:20000]
        return FetchedPage(
            url=url,
            final_url=str(resp.url),
            title=title,
            text=text,
            content_type=content_type,
            retrieved_at=datetime.now(UTC),
            status_code=resp.status_code,
        )

    raise FetchError(f"too many redirects (>{max_redirects})")
