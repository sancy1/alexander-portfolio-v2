"""Blog connector — pulls published posts from blog-service public API.

Flow: page through GET /api/v1/blog/posts (list) then GET /{slug} per post for
the full body. Public endpoints, no auth required.
"""

from __future__ import annotations

import re
from typing import Any

import httpx

from app.core.config import get_settings
from app.infrastructure.connectors.base import SourceDocument

_TAG_RE = re.compile(r"<[^>]+>")
_JSONLD_RE = re.compile(
    r'<script[^>]+type=["\']application/ld\+json["\'][^>]*>(.*?)</script>',
    re.DOTALL | re.IGNORECASE,
)


def _html_to_text(html: str) -> str:
    text = _TAG_RE.sub(" ", html)
    return re.sub(r"\s+", " ", text).strip()


def extract_jsonld(html: str) -> dict[str, Any]:
    """Pull schema.org JSON-LD blocks (feature 1.2). Returns merged fields."""
    import json as _json

    out: dict[str, Any] = {}
    for m in _JSONLD_RE.finditer(html or ""):
        try:
            data = _json.loads(m.group(1).strip())
        except ValueError:
            continue
        items = data if isinstance(data, list) else [data]
        for item in items:
            if not isinstance(item, dict):
                continue
            graph = item.get("@graph")
            if isinstance(graph, list):
                items.extend(graph)
                continue
            for key in (
                "headline",
                "description",
                "datePublished",
                "dateModified",
                "author",
                "publisher",
                "image",
                "articleSection",
            ):
                if key in item and key not in out:
                    out[key] = item[key]
    return out


class BlogConnector:
    async def fetch_all(self, config: dict[str, Any]) -> list[SourceDocument]:
        settings = get_settings()
        base = (config.get("base_url") or settings.blog_service_url).rstrip("/")
        public_base = (config.get("public_base_url") or settings.site_base_url).rstrip("/")
        url_template = config.get("url_template", "/blog/{slug}")
        page_size = int(config.get("page_size", 50))
        max_pages = int(config.get("max_pages", 100))

        docs: list[SourceDocument] = []
        async with httpx.AsyncClient(timeout=30.0) as client:
            page = 1
            while page <= max_pages:
                r = await client.get(
                    f"{base}/api/v1/blog/posts",
                    params={"page": page, "pageSize": page_size, "sort": "newest"},
                )
                r.raise_for_status()
                data = r.json()
                items = data.get("items", [])
                if not items:
                    break

                for item in items:
                    slug = item.get("slug")
                    if not slug:
                        continue
                    detail = await self._fetch_detail(client, base, slug)
                    body_md = (detail or {}).get("bodyMarkdown") or ""
                    body_html = (detail or {}).get("bodyHtml") or ""
                    text = body_md.strip() or _html_to_text(body_html)
                    if not text:
                        continue
                    title = (detail or {}).get("metaTitle") or item.get("title") or slug
                    # Structured data extraction (feature 1.2): JSON-LD from the
                    # rendered page when the API doesn't expose it.
                    jsonld = extract_jsonld(body_html) if body_html else {}
                    published = (detail or {}).get("publishedAt") or jsonld.get("datePublished")
                    docs.append(
                        SourceDocument(
                            external_id=f"blog:{item.get('id') or slug}",
                            url=f"{public_base}{url_template.format(slug=slug)}",
                            title=title,
                            text=text,
                            content_type="article",
                            visibility="public",
                            updated_at=(detail or {}).get("publishedAt"),
                            published_at=str(published) if published else None,
                            metadata={
                                "slug": slug,
                                "category": item.get("categoryName")
                                or jsonld.get("articleSection"),
                                "excerpt": item.get("excerpt") or jsonld.get("description"),
                                "author": jsonld.get("author"),
                            },
                        )
                    )

                total = data.get("total", 0)
                if page * page_size >= total:
                    break
                page += 1
        return docs

    @staticmethod
    async def _fetch_detail(client: httpx.AsyncClient, base: str, slug: str) -> dict | None:
        try:
            r = await client.get(f"{base}/api/v1/blog/posts/{slug}")
            if r.status_code == 404:
                return None
            r.raise_for_status()
            return r.json()
        except httpx.HTTPError:
            return None
