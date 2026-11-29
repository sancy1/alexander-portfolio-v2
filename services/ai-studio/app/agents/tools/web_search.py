"""Web search tool (S33).

Providers: ``fake`` (deterministic, tests/dev) and ``duckduckgo`` (HTML
e endpoint — no API key). Results are {title, url, snippet} dicts; callers
must still pass each URL through ``fetch_url`` before use.
"""

from __future__ import annotations

import re
from dataclasses import dataclass
from html import unescape

import structlog

from app.core.config import get_settings

logger = structlog.get_logger("web_search")

_DDG_URL = "https://html.duckduckgo.com/html/"
_RESULT_RE = re.compile(r'class="result__a"[^>]*href="([^"]+)"[^>]*>(.*?)</a>', re.DOTALL)
_SNIPPET_RE = re.compile(r'class="result__snippet"[^>]*>(.*?)</a>', re.DOTALL)
_TAG_RE = re.compile(r"<[^>]+>")


@dataclass
class SearchResult:
    title: str
    url: str
    snippet: str


def _strip_tags(html: str) -> str:
    return unescape(_TAG_RE.sub("", html)).strip()


def _ddg_redirect_url(href: str) -> str:
    """DDG wraps links in /l/?uddg=<encoded> — unwrap to the real URL."""
    from urllib.parse import parse_qs, urlparse

    parsed = urlparse(href)
    if parsed.path == "/l/":
        uddg = parse_qs(parsed.query).get("uddg")
        if uddg:
            return uddg[0]
    return href


async def web_search(query: str, *, limit: int = 5) -> list[SearchResult]:
    """Search the web. Provider chosen by WEB_SEARCH_PROVIDER setting."""
    settings = get_settings()
    provider = settings.web_search_provider
    if provider == "duckduckgo":
        return await _duckduckgo(query, limit=limit)
    return _fake_search(query, limit=limit)


async def _duckduckgo(query: str, *, limit: int) -> list[SearchResult]:
    from app.agents.tools.web_fetch import fetch_url

    try:
        page = await fetch_url(f"{_DDG_URL}?q={query}")
    except Exception as exc:  # noqa: BLE001 — search outage must not fail generation
        logger.warning("web search failed", provider="duckduckgo", error=str(exc))
        return []

    results: list[SearchResult] = []
    for match in _RESULT_RE.finditer(page.text):
        href, title_html = match.group(1), match.group(2)
        url = _ddg_redirect_url(href)
        if not url.startswith("https://"):
            continue
        snippet = ""
        tail = page.text[match.end() : match.end() + 2000]
        snip = _SNIPPET_RE.search(tail)
        if snip:
            snippet = _strip_tags(snip.group(1))[:300]
        results.append(SearchResult(title=_strip_tags(title_html)[:200], url=url, snippet=snippet))
        if len(results) >= limit:
            break
    return results


def _fake_search(query: str, *, limit: int) -> list[SearchResult]:
    """Deterministic canned results for tests/dev — clearly marked fake."""
    q = query.strip().lower().replace(" ", "-")[:40] or "topic"
    return [
        SearchResult(
            title=f"Fake result {i + 1} for {query[:40]}",
            url=f"https://example.com/articles/{q}-{i + 1}",
            snippet=f"Deterministic fake snippet {i + 1} about {query[:60]}",
        )
        for i in range(min(limit, 3))
    ]
