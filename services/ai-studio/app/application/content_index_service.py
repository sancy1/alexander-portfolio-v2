"""Content index + semantic duplicate detection (S32).

Index: published blog posts → ``ai_studio.content_embeddings`` (pgvector).
Populated by the blog outbox consumer; reconciled periodically.

Duplicate check: cosine similarity (pgvector) + n-gram Jaccard + topic
keyword overlap, run before generation and before Blog hand-off. A hit is a
*review signal* — it never blocks, it annotates the job.
"""

from __future__ import annotations

import json
import re
import uuid
from dataclasses import dataclass, field
from datetime import datetime

import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.core.config import get_settings
from app.domain.providers.embeddings import EmbeddingProvider, get_embedding_provider

logger = structlog.get_logger("content_index")

_WORD_RE = re.compile(r"[a-z0-9]+")
_NGRAM_N = 3


def _ngrams(text_value: str) -> set[str]:
    tokens = _WORD_RE.findall(text_value.lower())
    if len(tokens) < _NGRAM_N:
        return {" ".join(tokens)} if tokens else set()
    return {" ".join(tokens[i : i + _NGRAM_N]) for i in range(len(tokens) - _NGRAM_N + 1)}


def _keywords(text_value: str, limit: int = 20) -> set[str]:
    """Crude topic signal: most frequent non-trivial tokens."""
    from collections import Counter

    counts = Counter(t for t in _WORD_RE.findall(text_value.lower()) if len(t) > 3)
    return {w for w, _ in counts.most_common(limit)}


def _vec_literal(vec: list[float]) -> str:
    return "[" + ",".join(f"{v:.6f}" for v in vec) + "]"


@dataclass
class DuplicateMatch:
    post_id: str
    title: str
    cosine: float
    ngram: float
    keyword_overlap: float
    score: float


@dataclass
class DuplicateReport:
    checked: bool
    matches: list[DuplicateMatch] = field(default_factory=list)
    reason: str | None = None

    @property
    def is_duplicate(self) -> bool:
        return bool(self.matches)

    def to_dict(self) -> dict:
        return {
            "checked": self.checked,
            "isDuplicate": self.is_duplicate,
            "reason": self.reason,
            "matches": [
                {
                    "postId": m.post_id,
                    "title": m.title,
                    "cosine": round(m.cosine, 4),
                    "ngram": round(m.ngram, 4),
                    "keywordOverlap": round(m.keyword_overlap, 4),
                    "score": round(m.score, 4),
                }
                for m in self.matches
            ],
        }


class ContentIndexService:
    def __init__(self, session: AsyncSession, provider: EmbeddingProvider | None = None) -> None:
        self._session = session
        self._provider = provider or get_embedding_provider()
        self._settings = get_settings()

    # ---- indexing ----

    async def index_post(
        self,
        post_id: uuid.UUID,
        title: str,
        excerpt: str,
        body_text: str,
        source_updated_at: datetime | None,
    ) -> None:
        """Embed title+body and upsert the index row."""
        text_for_embedding = f"{title}\n\n{body_text[:8000]}"
        vecs = await self._provider.embed([text_for_embedding])
        if not vecs:
            raise RuntimeError("embedding provider returned no vectors")
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.content_embeddings
                    (post_id, title, excerpt, body_text, embedding,
                     embedding_model, source_updated_at, indexed_at, updated_at)
                VALUES (:pid, :title, :excerpt, :body, CAST(:vec AS vector),
                        :model, :src_updated, now(), now())
                ON CONFLICT (post_id) DO UPDATE SET
                    title = EXCLUDED.title,
                    excerpt = EXCLUDED.excerpt,
                    body_text = EXCLUDED.body_text,
                    embedding = EXCLUDED.embedding,
                    embedding_model = EXCLUDED.embedding_model,
                    source_updated_at = EXCLUDED.source_updated_at,
                    indexed_at = now(),
                    updated_at = now()
                """
            ),
            {
                "pid": post_id,
                "title": title[:500],
                "excerpt": (excerpt or "")[:1000],
                "body": body_text[:20000],
                "vec": _vec_literal(vecs[0]),
                "model": self._provider.model,
                "src_updated": source_updated_at,
            },
        )
        await self._session.commit()

    async def remove_post(self, post_id: uuid.UUID) -> None:
        await self._session.execute(
            text("DELETE FROM ai_studio.content_embeddings WHERE post_id = :pid"),
            {"pid": post_id},
        )
        await self._session.commit()

    async def indexed_ids(self) -> dict[uuid.UUID, datetime | None]:
        rows = (
            (
                await self._session.execute(
                    text("SELECT post_id, source_updated_at FROM ai_studio.content_embeddings")
                )
            )
            .mappings()
            .all()
        )
        return {r["post_id"]: r["source_updated_at"] for r in rows}

    # ---- duplicate detection ----

    async def check_duplicates(
        self, title: str, body_text: str, exclude_post_id: uuid.UUID | None = None
    ) -> DuplicateReport:
        """Score candidate text against the published-post index."""
        settings = self._settings
        candidate = f"{title}\n\n{body_text}".strip()
        if not candidate:
            return DuplicateReport(checked=False, reason="empty_input")

        try:
            vecs = await self._provider.embed([candidate[:8000]])
        except Exception as exc:  # noqa: BLE001 — embedding outage must not break generation
            logger.warning("duplicate check embedding failed", error=str(exc))
            return DuplicateReport(checked=False, reason="embedding_unavailable")
        if not vecs:
            return DuplicateReport(checked=False, reason="embedding_unavailable")

        vec = _vec_literal(vecs[0])
        params: dict = {"vec": vec, "k": settings.duplicate_top_k}
        exclude_clause = ""
        if exclude_post_id is not None:
            exclude_clause = "AND post_id <> :exclude"
            params["exclude"] = exclude_post_id

        rows = (
            (
                await self._session.execute(
                    text(
                        f"""
                        SELECT post_id, title, excerpt, body_text,
                               1 - (embedding <=> CAST(:vec AS vector)) AS cosine
                        FROM ai_studio.content_embeddings
                        WHERE embedding IS NOT NULL {exclude_clause}
                        ORDER BY embedding <=> CAST(:vec AS vector)
                        LIMIT :k
                        """
                    ),
                    params,
                )
            )
            .mappings()
            .all()
        )

        cand_ngrams = _ngrams(candidate)
        cand_keywords = _keywords(candidate)
        matches: list[DuplicateMatch] = []
        for r in rows:
            cosine = float(r["cosine"] or 0.0)
            if cosine < settings.duplicate_cosine_threshold:
                continue
            indexed_text = f"{r['title']}\n{r['excerpt']}\n{r['body_text'][:4000]}"
            idx_ngrams = _ngrams(indexed_text)
            union = cand_ngrams | idx_ngrams
            ngram = len(cand_ngrams & idx_ngrams) / len(union) if union else 0.0
            idx_keywords = _keywords(indexed_text)
            kw_union = cand_keywords | idx_keywords
            kw_overlap = len(cand_keywords & idx_keywords) / len(kw_union) if kw_union else 0.0
            # Combined score: cosine dominates; n-gram/keywords corroborate.
            score = 0.6 * cosine + 0.25 * ngram + 0.15 * kw_overlap
            if ngram < settings.duplicate_ngram_threshold and kw_overlap < 0.3:
                # High cosine but disjoint surface text → likely different angle.
                score *= 0.7
            matches.append(
                DuplicateMatch(
                    post_id=str(r["post_id"]),
                    title=r["title"] or "",
                    cosine=cosine,
                    ngram=ngram,
                    keyword_overlap=kw_overlap,
                    score=score,
                )
            )

        matches.sort(key=lambda m: m.score, reverse=True)
        return DuplicateReport(checked=True, matches=matches[: settings.duplicate_top_k])

    async def record_job_check(
        self, job_id: uuid.UUID, stage: str, report: DuplicateReport
    ) -> None:
        """Persist the review signal on the job + emit an SSE event."""
        payload = report.to_dict()
        payload["stage"] = stage
        await self._session.execute(
            text(
                """
                UPDATE ai_studio.generation_jobs
                SET duplicate_warning = CAST(:warn AS jsonb), updated_at = now()
                WHERE id = :id
                """
            ),
            {"warn": json.dumps(payload), "id": job_id},
        )
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.ai_job_events (job_id, seq, event_type, data)
                SELECT :jid, COALESCE(MAX(seq), 0) + 1, 'duplicate_check', CAST(:data AS jsonb)
                FROM ai_studio.ai_job_events WHERE job_id = :jid
                """
            ),
            {"jid": job_id, "data": json.dumps(payload)},
        )
        await self._session.commit()
