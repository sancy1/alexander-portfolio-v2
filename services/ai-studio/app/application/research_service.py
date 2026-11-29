"""Research orchestration (S33) — search → SSRF-guarded fetch → source records.

Runs inside the generation worker before the model call. Depth is config
driven: ``light`` = one query, ``deep`` = two queries (prompt + keyword
variant) with a larger source cap. Every fetched page becomes a
``generation_sources`` row so citations in the draft map to real fetches.
"""

from __future__ import annotations

import re
import uuid
from collections import Counter

import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.agents.tools.sources import SourceRecord, build_research_context
from app.agents.tools.web_fetch import fetch_url
from app.agents.tools.web_search import web_search
from app.core.config import get_settings

logger = structlog.get_logger("research")

_WORD_RE = re.compile(r"[a-zA-Z]{4,}")


def _keyword_query(prompt: str) -> str:
    words = [w.lower() for w in _WORD_RE.findall(prompt)]
    top = [w for w, _ in Counter(words).most_common(6)]
    return " ".join(top) if top else prompt[:80]


class ResearchService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session
        self._settings = get_settings()

    async def research(self, job_id: uuid.UUID, prompt: str) -> tuple[str, list[SourceRecord]]:
        """Return (prompt_context, source_records). Empty when disabled."""
        settings = self._settings
        if not settings.research_enabled:
            return "", []

        depth = settings.research_depth
        max_sources = settings.research_max_sources * (2 if depth == "deep" else 1)
        queries = [prompt[:200]]
        if depth == "deep":
            queries.append(_keyword_query(prompt))

        seen_urls: set[str] = set()
        candidates = []
        for q in queries:
            for r in await web_search(q, limit=max_sources):
                if r.url not in seen_urls:
                    seen_urls.add(r.url)
                    candidates.append(r)
            if len(candidates) >= max_sources:
                break

        sources: list[SourceRecord] = []
        for i, cand in enumerate(candidates[:max_sources], start=1):
            try:
                page = await fetch_url(cand.url)
            except Exception as exc:  # noqa: BLE001 — one bad source must not fail research
                logger.info("research fetch skipped", url=cand.url, error=str(exc))
                continue
            src = SourceRecord(
                position=i,
                url=page.final_url,
                title=page.title or cand.title,
                retrieved_at=page.retrieved_at,
                claim_type="sourced",
                snippet=(page.text[:1500] or cand.snippet),
            )
            sources.append(src)
            await self._session.execute(
                text(
                    """
                    INSERT INTO ai_studio.generation_sources
                        (job_id, position, url, title, snippet, retrieved_at, claim_type)
                    VALUES (:jid, :pos, :url, :title, :snippet, :retrieved, :ctype)
                    ON CONFLICT (job_id, position) DO NOTHING
                    """
                ),
                {
                    "jid": job_id,
                    "pos": src.position,
                    "url": src.url,
                    "title": src.title[:500],
                    "snippet": src.snippet[:2000],
                    "retrieved": src.retrieved_at,
                    "ctype": src.claim_type,
                },
            )
        await self._session.commit()

        if sources:
            logger.info("research completed", job_id=str(job_id), sources=len(sources))
        return build_research_context(sources), sources

    async def get_sources(self, job_id: uuid.UUID) -> list[SourceRecord]:
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                        SELECT position, url, title, snippet, retrieved_at, claim_type
                        FROM ai_studio.generation_sources
                        WHERE job_id = :jid ORDER BY position
                        """
                    ),
                    {"jid": job_id},
                )
            )
            .mappings()
            .all()
        )
        return [
            SourceRecord(
                position=r["position"],
                url=r["url"],
                title=r["title"],
                snippet=r["snippet"],
                retrieved_at=r["retrieved_at"],
                claim_type=r["claim_type"],
            )
            for r in rows
        ]
