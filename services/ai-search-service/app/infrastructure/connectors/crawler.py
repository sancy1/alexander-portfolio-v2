"""Crawl connector — breadth-first HTML crawl from seed URLs (feature 1.1).

For sites without a content API or sitemap. Respects same-origin by default,
max_depth and max_pages limits, and skips non-HTML assets.
Config: base_url, seed_paths (default ['/']), max_pages (200), max_depth (2),
include_patterns, exclude_patterns (regex lists).
"""
from __future__ import annotations

import re
from typing import Any
from urllib.parse import urljoin, urlparse

import httpx

from app.infrastructure.connectors.base import SourceDocument

_TAG_RE = re.compile(r"<[^>]+>")
_TITLE_RE = re.compile(r"<title[^>]*>(.*?)</title>", re.DOTALL | re.IGNORECASE)
_HREF_RE = re.compile(r'href=["\']([^"\'#]+)["\']', re.IGNORECASE)
_SKIP_EXT = re.compile(r"\.(pdf|zip|png|jpe?g|gif|svg|css|js|ico|xml|json|mp4|webp)(\?|$)", re.IGNORECASE)


def _html_to_text(html: str) -> str:
    html = re.sub(r"<(script|style|nav|footer|header)[^>]*>.*?</\1>", " ", html,
                  flags=re.DOTALL | re.IGNORECASE)
    text = _TAG_RE.sub(" ", html)
    return re.sub(r"\s+", " ", text).strip()


class CrawlConnector:
    async def fetch_all(self, config: dict[str, Any]) -> list[SourceDocument]:
        base = (config.get("base_url") or "").rstrip("/")
        if not base:
            return []
        base_host = urlparse(base).netloc
        seeds = config.get("seed_paths") or ["/"]
        max_pages = int(config.get("max_pages", 200))
        max_depth = int(config.get("max_depth", 2))
        include = [re.compile(p, re.IGNORECASE) for p in config.get("include_patterns", [])]
        exclude = [re.compile(p, re.IGNORECASE) for p in config.get("exclude_patterns", [])]
        timeout = float(config.get("timeout", 15.0))

        queue: list[tuple[str, int]] = [(urljoin(base + "/", s.lstrip("/")), 0) for s in seeds]
        seen: set[str] = set()
        docs: list[SourceDocument] = []

        async with httpx.AsyncClient(timeout=timeout, follow_redirects=True) as client:
            while queue and len(docs) < max_pages:
                url, depth = queue.pop(0)
                if url in seen or _SKIP_EXT.search(url):
                    continue
                seen.add(url)
                if urlparse(url).netloc != base_host:
                    continue
                if include and not any(p.search(url) for p in include):
                    continue
                if any(p.search(url) for p in exclude):
                    continue
                try:
                    r = await client.get(url)
                    if r.status_code != 200 or "text/html" not in r.headers.get("content-type", ""):
                        continue
                    html = r.text
                except httpx.HTTPError:
                    continue

                m = _TITLE_RE.search(html)
                title = re.sub(r"\s+", " ", m.group(1)).strip() if m else urlparse(url).path
                text = _html_to_text(html)
                if len(text) >= 100:
                    docs.append(
                        SourceDocument(
                            external_id=f"crawl:{url}",
                            url=url,
                            title=title[:300],
                            text=text,
                            content_type="page",
                            visibility="public",
                            metadata={"source_kind": "crawl", "depth": depth},
                        )
                    )
                if depth < max_depth:
                    for href in _HREF_RE.findall(html)[:200]:
                        nxt = urljoin(url, href)
                        if urlparse(nxt).netloc == base_host and nxt not in seen:
                            queue.append((nxt, depth + 1))
        return docs
