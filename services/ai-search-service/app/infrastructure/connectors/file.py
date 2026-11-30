"""File connector — indexes local files (PDF, TXT, MD, HTML) from a directory.

For offline/enterprise ingestion. Config: path (directory), glob (default
'**/*'), max_files (500), content_type override.
"""
from __future__ import annotations

import re
from pathlib import Path
from typing import Any

from app.infrastructure.connectors.base import SourceDocument

_TAG_RE = re.compile(r"<[^>]+>")
_SUPPORTED = {".txt", ".md", ".markdown", ".html", ".htm"}


def _extract_text(path: Path) -> str:
    suffix = path.suffix.lower()
    raw = path.read_text(encoding="utf-8", errors="replace")
    if suffix in {".html", ".htm"}:
        raw = re.sub(r"<(script|style)[^>]*>.*?</\1>", " ", raw,
                     flags=re.DOTALL | re.IGNORECASE)
        raw = _TAG_RE.sub(" ", raw)
    return re.sub(r"\s+", " ", raw).strip()


class FileConnector:
    async def fetch_all(self, config: dict[str, Any]) -> list[SourceDocument]:
        root = Path(config.get("path") or ".")
        if not root.is_dir():
            return []
        pattern = config.get("glob", "**/*")
        max_files = int(config.get("max_files", 500))
        min_chars = int(config.get("min_chars", 50))

        docs: list[SourceDocument] = []
        for path in sorted(root.glob(pattern)):
            if len(docs) >= max_files or not path.is_file():
                continue
            if path.suffix.lower() not in _SUPPORTED:
                continue
            try:
                text = _extract_text(path)
            except OSError:
                continue
            if len(text) < min_chars:
                continue
            rel = path.relative_to(root).as_posix()
            docs.append(
                SourceDocument(
                    external_id=f"file:{rel}",
                    url=f"file://{path.resolve()}",
                    title=path.stem.replace("-", " ").replace("_", " ").title(),
                    text=text,
                    content_type=config.get("content_type", "document"),
                    visibility=config.get("visibility", "public"),
                    metadata={"source_kind": "file", "path": rel},
                )
            )
        return docs
