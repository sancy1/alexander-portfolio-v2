"""Connector contract + shared document shape."""

from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any, Protocol


@dataclass
class SourceDocument:
    external_id: str
    url: str
    title: str
    text: str
    content_type: str = "article"
    visibility: str = "public"
    updated_at: str | None = None
    language: str | None = None
    published_at: str | None = None
    metadata: dict[str, Any] = field(default_factory=dict)


class ContentConnector(Protocol):
    """Fetches every current document from a source (full reconcile)."""

    async def fetch_all(self, config: dict[str, Any]) -> list[SourceDocument]: ...
