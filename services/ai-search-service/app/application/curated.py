"""Curated answers and ranking rules (feature 3.9).

Admin-defined pattern -> answer mappings checked before retrieval/LLM.
Match types: 'exact' (normalized equality), 'contains' (substring),
'regex' (PostgreSQL ~ operator, case-insensitive).
"""
from __future__ import annotations

import json
import re
from dataclasses import dataclass
from typing import Any

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.application.query import normalize


@dataclass(frozen=True)
class CuratedAnswer:
    answer: str
    sources: list[dict[str, Any]]
    pattern: str


async def match_curated(
    session: AsyncSession, *, tenant: str, query: str
) -> CuratedAnswer | None:
    """Return the highest-priority enabled curated answer matching the query."""
    normalized = normalize(query)
    rows = (
        await session.execute(
            text(
                "SELECT pattern, match_type, answer, sources, priority "
                "FROM ai_search.curated_answers "
                "WHERE tenant_id = :t AND enabled "
                "ORDER BY priority DESC, id"
            ),
            {"t": tenant},
        )
    ).all()
    for pattern, match_type, answer, sources, _prio in rows:
        pat = pattern.lower().strip()
        if match_type == "exact" and normalized == pat:
            return CuratedAnswer(answer, _parse_sources(sources), pattern)
        if match_type == "contains" and pat in normalized:
            return CuratedAnswer(answer, _parse_sources(sources), pattern)
        if match_type == "regex":
            try:
                if re.search(pat, normalized, re.IGNORECASE):
                    return CuratedAnswer(answer, _parse_sources(sources), pattern)
            except re.error:
                continue
    return None


def _parse_sources(raw: Any) -> list[dict[str, Any]]:
    if isinstance(raw, str):
        try:
            raw = json.loads(raw)
        except ValueError:
            return []
    return raw if isinstance(raw, list) else []
