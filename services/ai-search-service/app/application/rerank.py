"""Reranking (feature 3.7) and ranking rules (feature 3.9).

Two-stage approach:
1. Deterministic rules from ai_search.ranking_rules (boost/bury by field match).
2. Optional model rerank: a cheap chat-role model scores each candidate
   against the question; falls back to fused order on any failure.
"""

from __future__ import annotations

import json
from typing import Any

import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

logger = structlog.get_logger("rerank")


async def load_ranking_rules(session: AsyncSession, tenant: str) -> list[dict[str, Any]]:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT kind, match_field, match_pattern, weight FROM ai_search.ranking_rules "
                    "WHERE tenant_id = :t AND enabled"
                ),
                {"t": tenant},
            )
        )
        .mappings()
        .all()
    )
    return [dict(r) for r in rows]


def apply_ranking_rules(
    rows: list[dict[str, Any]], rules: list[dict[str, Any]]
) -> list[dict[str, Any]]:
    """Adjust scores by boost/bury rules, then re-sort."""
    if not rules:
        return rows
    for row in rows:
        delta = 0.0
        hay_title = (row.get("title") or "").lower()
        hay_source = (row.get("source") or "").lower()
        hay_type = (row.get("content_type") or "").lower()
        for rule in rules:
            pattern = (rule["match_pattern"] or "").lower()
            field = rule["match_field"]
            target = {"title": hay_title, "source": hay_source, "content_type": hay_type}.get(
                field, ""
            )
            if pattern and pattern in target:
                weight = float(rule["weight"])
                delta += weight if rule["kind"] == "boost" else -weight
        row["score"] = float(row.get("score") or 0.0) + delta
        row["rule_adjustment"] = delta
    rows.sort(key=lambda r: r["score"], reverse=True)
    return rows


async def model_rerank(
    session: AsyncSession,
    *,
    query: str,
    rows: list[dict[str, Any]],
    top_n: int = 10,
) -> list[dict[str, Any]]:
    """Reorder top candidates with a cheap model (feature 3.7).

    Returns rows unchanged on any failure — reranking is an enhancement,
    never a dependency (blueprint 4.6: 'Reranker slow -> skip it').
    """
    if len(rows) < 2:
        return rows
    candidates = rows[:top_n]
    listing = "\n".join(
        f"[{i}] {r.get('title', '')}: {(r.get('content') or '')[:200]}"
        for i, r in enumerate(candidates)
    )
    prompt = (
        "Rate how well each candidate answers the question, 0-10. "
        "Reply with ONLY a JSON array of integers.\n\n"
        f"Question: {query}\n\nCandidates:\n{listing}"
    )
    try:
        from app.application.model_router import ModelRouter

        router = ModelRouter(session)
        completion, _entry = await router.generate(
            prompt, role="chat", max_tokens=120, temperature=0.0
        )
        scores = json.loads(completion.text.strip().strip("`"))
        if not isinstance(scores, list) or len(scores) != len(candidates):
            return rows
        scored = list(zip(candidates, scores, strict=False))
        scored.sort(key=lambda pair: pair[1], reverse=True)
        reordered = [r for r, _ in scored] + rows[top_n:]
        for i, r in enumerate(reordered):
            r["rerank_rank"] = i + 1
        return reordered
    except Exception:  # noqa: BLE001 — rerank must never break search
        logger.debug("model rerank failed, keeping fused order")
        return rows


async def rerank(
    session: AsyncSession,
    *,
    tenant: str,
    query: str,
    rows: list[dict[str, Any]],
    use_model: bool = True,
) -> list[dict[str, Any]]:
    """Full rerank pipeline: rules first, then optional model pass."""
    rules = await load_ranking_rules(session, tenant)
    rows = apply_ranking_rules(rows, rules)
    if use_model:
        rows = await model_rerank(session, query=query, rows=rows)
    return rows
