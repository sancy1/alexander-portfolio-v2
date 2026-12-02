"""Hybrid search: keyword + vector, merged with Reciprocal Rank Fusion.

Supports filters (source, content_type, date range), pagination, ts_headline
snippets, trigram typo fallback and zero-result recovery suggestions.
"""

from __future__ import annotations

from typing import Any

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

HYBRID_SQL = """
WITH visible AS NOT MATERIALIZED (
    SELECT c.id, c.content, c.embedding, c.tsv, d.title, d.url, d.external_id,
           d.content_type, d.metadata, d.source, d.updated_at, d.language
    FROM ai_search.chunks c
    JOIN ai_search.documents d ON d.id = c.document_id
    WHERE c.tenant_id = :tenant
      AND d.visibility = ANY(:visibility)
      AND (:source IS NULL OR d.source = :source)
      AND (:content_type IS NULL OR d.content_type = :content_type)
      AND (:since IS NULL OR d.updated_at >= :since)
      AND (:language IS NULL OR d.language = :language)
      AND NOT ('injection_suspect' = ANY(d.governance_flags))
),
semantic AS (
    SELECT id, row_number() OVER (ORDER BY distance) AS rnk
    FROM (SELECT id, embedding <=> CAST(:qvec AS vector) AS distance
          FROM visible ORDER BY distance LIMIT 40) s
    WHERE distance <= :max_distance
),
keyword AS (
    SELECT id, row_number() OVER (ORDER BY score DESC) AS rnk
    FROM (SELECT id, ts_rank_cd(tsv, q) AS score
          FROM visible, websearch_to_tsquery('english', :query) AS q
          WHERE tsv @@ q ORDER BY score DESC LIMIT 40) k
),
fused AS (
    SELECT id, sum(1.0 / (60 + rnk))::float AS score
    FROM (SELECT * FROM semantic UNION ALL SELECT * FROM keyword) r
    GROUP BY id
)
SELECT v.id, v.title, v.url, v.content, v.external_id, v.content_type,
       v.metadata, v.source, v.updated_at, v.language, f.score
FROM fused f JOIN visible v ON v.id = f.id
ORDER BY f.score DESC, v.id
LIMIT :top_k OFFSET :offset;
"""

KEYWORD_ONLY_SQL = """
SELECT c.id, c.content, d.title, d.url, d.external_id, d.content_type,
       d.metadata, d.source, d.updated_at, d.language,
       ts_rank_cd(c.tsv, q) AS score
FROM ai_search.chunks c
JOIN ai_search.documents d ON d.id = c.document_id
CROSS JOIN websearch_to_tsquery('english', :query) AS q
WHERE c.tenant_id = :tenant
  AND d.visibility = ANY(:visibility)
  AND (:source IS NULL OR d.source = :source)
  AND (:content_type IS NULL OR d.content_type = :content_type)
  AND (:since IS NULL OR d.updated_at >= :since)
  AND (:language IS NULL OR d.language = :language)
  AND NOT ('injection_suspect' = ANY(d.governance_flags))
  AND c.tsv @@ q
ORDER BY score DESC, c.id
LIMIT :top_k OFFSET :offset;
"""

# Typo-tolerant fallback: trigram similarity on titles when FTS/vector miss.
TRGM_SQL = """
SELECT DISTINCT d.title, d.url, d.content_type, d.source,
       similarity(d.title, :query) AS sim
FROM ai_search.documents d
WHERE d.tenant_id = :tenant
  AND d.visibility = ANY(:visibility)
  AND similarity(d.title, :query) > 0.25
ORDER BY sim DESC
LIMIT :top_k;
"""

HIGHLIGHT_SQL = """
SELECT ts_headline('english', :content, websearch_to_tsquery('english', :query),
                   'MaxWords=35, MinWords=15, ShortWord=3')
"""


def _params(
    *,
    tenant: str,
    query: str,
    visibility: tuple[str, ...],
    source: str | None,
    content_type: str | None,
    since: str | None,
    language: str | None,
    top_k: int,
    offset: int,
) -> dict[str, Any]:
    return {
        "tenant": tenant,
        "query": query,
        "visibility": list(visibility),
        "source": source,
        "content_type": content_type,
        "since": since,
        "language": language,
        "top_k": min(max(top_k, 1), 50),
        "offset": max(offset, 0),
    }


async def keyword_search(
    session: AsyncSession,
    *,
    tenant: str,
    query: str,
    visibility: tuple[str, ...] = ("public",),
    source: str | None = None,
    content_type: str | None = None,
    since: str | None = None,
    language: str | None = None,
    top_k: int = 5,
    offset: int = 0,
) -> list[dict[str, Any]]:
    """FTS-only fallback when the embedding provider is unavailable."""
    params = _params(
        tenant=tenant,
        query=query,
        visibility=visibility,
        source=source,
        content_type=content_type,
        since=since,
        language=language,
        top_k=top_k,
        offset=offset,
    )
    result = await session.execute(text(KEYWORD_ONLY_SQL), params)
    return [dict(r) for r in result.mappings().all()]


async def hybrid_search(
    session: AsyncSession,
    *,
    tenant: str,
    query: str,
    query_vector: list[float] | None,
    visibility: tuple[str, ...] = ("public",),
    source: str | None = None,
    content_type: str | None = None,
    since: str | None = None,
    language: str | None = None,
    sort: str = "relevance",
    top_k: int = 5,
    offset: int = 0,
    max_distance: float = 0.6,
) -> list[dict[str, Any]]:
    """tenant and visibility come from the authenticated request, never the LLM."""
    if not query_vector:
        return await keyword_search(
            session,
            tenant=tenant,
            query=query,
            visibility=visibility,
            source=source,
            content_type=content_type,
            since=since,
            language=language,
            top_k=top_k,
            offset=offset,
        )
    # Non-relevance sorts need a wider pool so the page slice is correct.
    pool = top_k if sort == "relevance" else min(top_k * 4, 50)
    params = _params(
        tenant=tenant,
        query=query,
        visibility=visibility,
        source=source,
        content_type=content_type,
        since=since,
        language=language,
        top_k=pool,
        offset=0,
    )
    params["qvec"] = "[" + ",".join(map(str, query_vector)) + "]"
    params["max_distance"] = max_distance
    async with session.begin():
        # Keeps filtered HNSW queries from returning too few rows (pgvector 0.8+).
        await session.execute(text("SET LOCAL hnsw.iterative_scan = 'relaxed_order'"))
        result = await session.execute(text(HYBRID_SQL), params)
        rows = [dict(r) for r in result.mappings().all()]
    if sort != "relevance":
        reverse = sort in ("date", "title")
        key = "updated_at" if sort == "date" else "title"
        rows.sort(key=lambda r: r.get(key) or "", reverse=reverse)

    # Apply ranking adjustments based on feedback and clicks
    from app.application import learning

    adjusted_rows = []
    for row in rows[offset : offset + top_k]:
        doc_id = row.get("id")
        if doc_id:
            adjustment = await learning.get_ranking_adjustment(session, tenant, doc_id, query)
            row["score"] = row.get("score", 0) + adjustment
            row["rule_adjustment"] = adjustment
        adjusted_rows.append(row)

    # Re-sort by adjusted score if not using non-relevance sort
    if sort == "relevance":
        adjusted_rows.sort(key=lambda x: x.get("score", 0), reverse=True)

    return adjusted_rows


async def trigram_suggestions(
    session: AsyncSession,
    *,
    tenant: str,
    query: str,
    visibility: tuple[str, ...] = ("public",),
    top_k: int = 5,
) -> list[dict[str, Any]]:
    """Typo-tolerant 'did you mean' via pg_trgm similarity on titles."""
    result = await session.execute(
        text(TRGM_SQL),
        {"tenant": tenant, "query": query, "visibility": list(visibility), "top_k": top_k},
    )
    return [dict(r) for r in result.mappings().all()]


async def highlight(session: AsyncSession, *, content: str, query: str) -> str:
    """ts_headline snippet with <b> markers around matched terms."""
    try:
        row = (
            await session.execute(text(HIGHLIGHT_SQL), {"content": content, "query": query})
        ).scalar_one()
        return row or content[:280]
    except Exception:  # noqa: BLE001 — highlighting is best-effort
        return content[:280]


async def facets(
    session: AsyncSession,
    *,
    tenant: str,
    visibility: tuple[str, ...] = ("public",),
) -> dict[str, Any]:
    """Counts by content_type and source for filter UI."""
    rows = (
        await session.execute(
            text(
                "SELECT content_type, source, count(*) AS n "
                "FROM ai_search.documents "
                "WHERE tenant_id = :t AND visibility = ANY(:v) "
                "GROUP BY content_type, source ORDER BY n DESC"
            ),
            {"t": tenant, "v": list(visibility)},
        )
    ).all()
    by_type: dict[str, int] = {}
    by_source: dict[str, int] = {}
    for ct, src, n in rows:
        by_type[ct] = by_type.get(ct, 0) + n
        by_source[src] = by_source.get(src, 0) + n
    return {"content_types": by_type, "sources": by_source}


# ---- recommendations (feature 3.10) ----

RELATED_SQL = """
SELECT d.title, d.url, d.content_type, d.source, d.external_id,
       left(d.metadata->>'description', 200) AS description
FROM ai_search.documents d
WHERE d.tenant_id = :tenant
  AND d.visibility = ANY(:visibility)
  AND d.external_id != :exclude
  AND (
        d.content_type = :content_type
        OR d.source = :source
        OR lower(d.title) LIKE :title_pattern
  )
ORDER BY d.updated_at DESC
LIMIT :top_k;
"""


async def related(
    session: AsyncSession,
    *,
    tenant: str,
    row: dict[str, Any],
    visibility: tuple[str, ...] = ("public",),
    top_k: int = 5,
) -> list[dict[str, Any]]:
    """Related/similar items ranked separately from the model (feature 3.10)."""
    title_words = [w for w in (row.get("title") or "").lower().split() if len(w) > 4]
    pattern = f"%{title_words[0]}%" if title_words else "%"
    result = await session.execute(
        text(RELATED_SQL),
        {
            "tenant": tenant,
            "visibility": list(visibility),
            "exclude": row.get("external_id") or "",
            "content_type": row.get("content_type") or "",
            "source": row.get("source") or "",
            "title_pattern": pattern,
            "top_k": top_k,
        },
    )
    return [dict(r) for r in result.mappings().all()]


# ---- result explanations (feature 3.12) ----


def explain(row: dict[str, Any], query: str) -> str:
    """Short human-readable reason a result was shown (feature 3.12)."""
    reasons: list[str] = []
    title = (row.get("title") or "").lower()
    content = (row.get("content") or "").lower()
    terms = [t for t in query.lower().split() if len(t) > 3]
    title_hits = sum(1 for t in terms if t in title)
    body_hits = sum(1 for t in terms if t in content)
    if title_hits:
        reasons.append("title match")
    if body_hits:
        reasons.append("content match")
    score = float(row.get("score") or 0.0)
    if score > 0.02:
        reasons.append("strong relevance")
    if row.get("rule_adjustment"):
        reasons.append(
            "boosted by ranking rule" if row["rule_adjustment"] > 0 else "demoted by ranking rule"
        )
    if not reasons:
        reasons.append("semantic similarity")
    return "Shown because: " + ", ".join(reasons)


# ---- search analytics depth (features 11.2) ----


async def record_impressions(
    session: AsyncSession,
    *,
    tenant: str,
    query: str,
    rows: list[dict[str, Any]],
) -> int | None:
    """Store the result list for click-through analytics. Returns query_id."""
    try:
        qid = (
            await session.execute(
                text(
                    "INSERT INTO ai_search.search_queries (tenant_id, query, result_count) "
                    "VALUES (:t, :q, :n) RETURNING id"
                ),
                {"t": tenant, "q": query[:500], "n": len(rows)},
            )
        ).scalar_one()
        for rank, r in enumerate(rows, 1):
            await session.execute(
                text(
                    "INSERT INTO ai_search.search_results "
                    "(tenant_id, query_id, query, document_id, rank, score) "
                    "VALUES (:t, :q, :query, :d, :r, :s)"
                ),
                {
                    "t": tenant,
                    "q": qid,
                    "query": query[:500],
                    "d": r.get("id"),
                    "r": rank,
                    "s": r.get("score"),
                },
            )
        await session.commit()
        return int(qid)
    except Exception:  # noqa: BLE001 — analytics must never break search
        return None


async def record_click(
    session: AsyncSession,
    *,
    tenant: str,
    query: str,
    url: str,
) -> bool:
    """Mark the matching impression as clicked (feature 11.2)."""
    result = await session.execute(
        text(
            "UPDATE ai_search.search_results SET clicked = true "
            "WHERE tenant_id = :t AND query = :q AND clicked = false "
            "AND id = (SELECT id FROM ai_search.search_results sr2 "
            "          JOIN ai_search.chunks c ON c.id = sr2.document_id "
            "          JOIN ai_search.documents d ON d.id = c.document_id "
            "          WHERE sr2.tenant_id = :t AND sr2.query = :q "
            "          AND d.url = :u ORDER BY sr2.id DESC LIMIT 1)"
        ),
        {"t": tenant, "q": query[:500], "u": url},
    )
    await session.commit()
    return (result.rowcount or 0) > 0
