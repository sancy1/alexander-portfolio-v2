"""Generic JSON feed connector — for any service exposing a document list.

Expected payload (configurable):
  GET {base_url} -> {"items": [{"id": "...", "title": "...", "url": "...",
                                "content": "...", "updated_at": "..."}]}
or a bare list of the same objects.

Field names can be remapped via config.field_map.
"""

from __future__ import annotations

from typing import Any

import httpx

from app.core.crypto import decrypt_secret
from app.infrastructure.connectors.base import SourceDocument


def _resolve_api_key(config: dict[str, Any]) -> str | None:
    """Return the feed API key, decrypting 'enc:'-prefixed values."""
    key = config.get("api_key")
    if not key:
        return None
    if isinstance(key, str) and key.startswith("enc:"):
        try:
            return decrypt_secret(key[4:])
        except Exception:  # noqa: BLE001 — bad key config must not crash sync
            return None
    return str(key)


class JsonFeedConnector:
    async def fetch_all(self, config: dict[str, Any]) -> list[SourceDocument]:
        base_url = config.get("base_url")
        if not base_url:
            raise ValueError("json_feed source requires base_url")
        fm = config.get("field_map", {})
        items_key = config.get("items_key", "items")
        headers = {}
        api_key = _resolve_api_key(config)
        if api_key:
            headers["X-Api-Key"] = api_key

        async with httpx.AsyncClient(timeout=30.0, headers=headers) as client:
            r = await client.get(base_url)
            r.raise_for_status()
            data = r.json()

        items = data.get(items_key, data) if isinstance(data, dict) else data
        if not isinstance(items, list):
            raise TypeError("feed response is not a list of items")

        docs: list[SourceDocument] = []
        for item in items:
            if not isinstance(item, dict):
                continue
            ext_id = item.get(fm.get("id", "id"))
            title = item.get(fm.get("title", "title"))
            url = item.get(fm.get("url", "url"))
            text = item.get(fm.get("content", "content")) or item.get(fm.get("text", "text"))
            if not ext_id or not title or not text:
                continue
            docs.append(
                SourceDocument(
                    external_id=str(ext_id),
                    url=str(url or ""),
                    title=str(title),
                    text=str(text),
                    content_type=str(item.get(fm.get("type", "type"), "article")),
                    visibility=str(item.get(fm.get("visibility", "visibility"), "public")),
                    updated_at=item.get(fm.get("updated_at", "updated_at")),
                    metadata={"source_feed": base_url},
                )
            )
        return docs
