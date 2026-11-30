"""Sitemap connector — indexes URLs from sitemap.xml (feature 1.1).

Fetches the sitemap, then each URL's page for title/text extraction.
Config: base_url (site root), sitemap_path (default /sitemap.xml),
max_urls (default 500), include_patterns (optional regex list).
"""
from __future__ import annotations

import re
from typing import Any
from urllib.parse import urljoin, urlparse

import httpx

from app.infrastructure.connectors.base import SourceDocument

_TAG_RE = re.compile(r"<[^>]+>")
_TITLE_RE = re.compile(r"<title[^>]*>(.*?)</title>", re.DOTALL | re.IGNORECASE)


def _html_to_text(html: str) -> str:
    # Drop script/style blocks before stripping tags.
    html = re.sub(r"<(script|style)[^>]*>.*?</\1>", " ", html, flags=re.DOTALL | re.IGNORECASE)
    text = _TAG_RE.sub(" ", html)
    return re.sub(r"\s+", " ", text).strip()


class SitemapConnector:
    async def fetch_all(self, config: dict[str, Any]) -> list[SourceDocument]:
        base = (config.get("base_url") or "").rstrip("/")
        if not base:
            return []
        sitemap_path = config.get("sitemap_path", "/sitemap.xml")
        max_urls = int(config.get("max_urls", 500))
        include = [re.compile(p, re.IGNORECASE) for p in config.get("include_patterns", [])]
        timeout = float(config.get("timeout", 20.0))

        async with httpx.AsyncClient(timeout=timeout, follow_redirects=True) as client:
            sm_url = urljoin(base + "/", sitemap_path.lstrip("/"))
            r = await client.get(sm_url)
            r.raise_for_status()
            xml = r.text

            # Nested sitemap index: fetch child sitemaps.
            locs = re.findall(r"<loc>(.*?)</loc>", xml, re.DOTALL)
            urls: list[str] = []
            for loc in locs:
                loc = loc.strip()
                if "<sitemap>" in xml and loc.endswith(".xml"):
                    try:
                        child = await client.get(loc)
                        child.raise_for_status()
                        urls.extend(
                            u.strip() for u in re.findall(r"<loc>(.*?)</loc>", child.text, re.DOTALL)
                        )
                    except httpx.HTTPError:
                        continue
                else:
                    urls.append(loc)

            docs: list[SourceDocument] = []
            for url in urls[:max_urls]:
                if include and not any(p.search(url) for p in include):
                    continue
                try:
                    page = await client.get(url)
                    if page.status_code != 200:
                        continue
                    html = page.text
                    m = _TITLE_RE.search(html)
                    title = re.sub(r"\s+", " ", m.group(1)).strip() if m else urlparse(url).path
                    text = _html_to_text(html)
                    if len(text) < 100:
                        continue  # skip near-empty pages (JS shells, redirects)
                    docs.append(
                        SourceDocument(
                            external_id=f"sitemap:{url}",
                            url=url,
                            title=title[:300],
                            text=text,
                            content_type="page",
                            visibility="public",
                            metadata={"source_kind": "sitemap"},
                        )
                    )
                except httpx.HTTPError:
                    continue
            return docs
