"""Public search endpoints — no authentication required."""

from __future__ import annotations

from typing import Any

import structlog
from fastapi import APIRouter, Depends, Query
from pydantic import BaseModel, Field
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies import TENANT, db_session, get_visitor
from app.application.model_router import AllModelsRateLimitedError, ModelRouter
from app.application.query import detect_language
from app.application.rerank import rerank
from app.application.search import (
    explain,
    facets,
    highlight,
    hybrid_search,
    keyword_search,
    record_click,
    record_impressions,
    related,
    trigram_suggestions,
)
from app.core.config import get_settings
from app.core.session import Visitor

router = APIRouter(prefix="/api/v1/search", tags=["search"])
logger = structlog.get_logger("search")


class SearchRequest(BaseModel):
    query: str = Field(min_length=1, max_length=500)
    top_k: int = Field(default=5, ge=1, le=10)
    page: int = Field(default=1, ge=1, le=100)
    source: str | None = None
    content_type: str | None = None
    since: str | None = None  # ISO date; only documents updated on/after it
    language: str | None = Field(default=None, max_length=10)
    sort: str = Field(default="relevance", pattern="^(relevance|date|title)$")
    rerank: bool = True


class SearchResult(BaseModel):
    title: str
    url: str
    snippet: str
    score: float
    content_type: str
    source: str
    explanation: str | None = None
    language: str | None = None


class SearchResponse(BaseModel):
    query: str
    results: list[SearchResult]
    suggestions: list[dict[str, Any]] = []
    page: int
    has_more: bool
    took_ms: int


@router.post("/query", response_model=SearchResponse)
async def search_query(
    body: SearchRequest,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> SearchResponse:
    """Hybrid keyword+vector search over public content. No account needed."""
    import time

    settings = get_settings()
    start = time.monotonic()
    fetch_k = body.top_k + 1  # one extra row detects has_more
    offset = (body.page - 1) * body.top_k

    # Multilingual: explicit language wins; otherwise detect from the query.
    language = body.language or (detect_language(body.query) if body.query else None)
    if language == "en":
        language = None  # 'en' is the default corpus language; no filter needed

    router_ml = ModelRouter(session)
    try:
        vectors = await router_ml.embed([body.query])
        rows = await hybrid_search(
            session,
            tenant=TENANT,
            query=body.query,
            query_vector=vectors[0],
            visibility=("public",),
            source=body.source,
            content_type=body.content_type,
            since=body.since,
            language=language,
            sort=body.sort,
            top_k=fetch_k,
            offset=offset,
            max_distance=settings.search_max_distance,
        )
        if not rows and language:
            # Language filter too strict — fall back to all languages.
            rows = await hybrid_search(
                session,
                tenant=TENANT,
                query=body.query,
                query_vector=vectors[0],
                visibility=("public",),
                source=body.source,
                content_type=body.content_type,
                since=body.since,
                sort=body.sort,
                top_k=fetch_k,
                offset=offset,
                max_distance=settings.search_max_distance,
            )
    except AllModelsRateLimitedError:
        # Embedding provider down — keyword search still works without the model.
        rows = await keyword_search(
            session,
            tenant=TENANT,
            query=body.query,
            visibility=("public",),
            source=body.source,
            content_type=body.content_type,
            since=body.since,
            language=language,
            top_k=fetch_k,
            offset=offset,
        )

    # Rerank + ranking rules on the fetched page (feature 3.7/3.9).
    if body.rerank and body.sort == "relevance" and rows:
        rows = await rerank(session, tenant=TENANT, query=body.query, rows=rows)

    has_more = len(rows) > body.top_k
    rows = rows[: body.top_k]

    # Zero-result recovery: trigram "did you mean" suggestions.
    suggestions: list[dict[str, Any]] = []
    if not rows:
        suggestions = await trigram_suggestions(session, tenant=TENANT, query=body.query, top_k=5)

    results = [
        SearchResult(
            title=r["title"],
            url=r["url"],
            snippet=await highlight(session, content=r["content"] or "", query=body.query),
            score=round(float(r["score"]), 4),
            content_type=r["content_type"],
            source=r["source"],
            explanation=explain(r, body.query),
            language=r.get("language"),
        )
        for r in rows
    ]
    took_ms = int((time.monotonic() - start) * 1000)

    # analytics: impressions for click-through + zero-result tracking (11.2)
    await record_impressions(session, tenant=TENANT, query=body.query, rows=rows)

    return SearchResponse(
        query=body.query,
        results=results,
        suggestions=suggestions,
        page=body.page,
        has_more=has_more,
        took_ms=took_ms,
    )


@router.get("/suggestions")
async def suggestions(
    q: str = Query(default="", max_length=100),
    session: AsyncSession = Depends(db_session),
) -> dict[str, Any]:
    """Autocomplete from document titles (prefix match)."""
    if len(q.strip()) < 2:
        return {"suggestions": []}
    # Escape ILIKE wildcards so user input can't act as a pattern.
    prefix = q.strip().replace("\\", "\\\\").replace("%", "\\%").replace("_", "\\_")
    rows = (
        (
            await session.execute(
                text(
                    "SELECT DISTINCT title FROM ai_search.documents "
                    "WHERE tenant_id = :t AND visibility = 'public' "
                    "AND title ILIKE :p ESCAPE '\\' ORDER BY title LIMIT 8"
                ),
                {"t": TENANT, "p": f"{prefix}%"},
            )
        )
        .scalars()
        .all()
    )
    return {"suggestions": list(rows)}


@router.get("/trending")
async def trending(
    session: AsyncSession = Depends(db_session),
    limit: int = Query(default=8, ge=1, le=20),
) -> dict[str, Any]:
    """Most-searched queries (aggregated, no personal data)."""
    rows = (
        await session.execute(
            text(
                "SELECT query, count(*) AS n FROM ai_search.search_queries "
                "WHERE tenant_id = :t AND created_at > now() - interval '7 days' "
                "AND query NOT LIKE '%@%' "  # don't surface email-like queries publicly
                "GROUP BY query HAVING count(*) >= 2 ORDER BY n DESC LIMIT :l"
            ),
            {"t": TENANT, "l": limit},
        )
    ).all()
    return {"trending": [{"query": r[0], "count": r[1]} for r in rows]}


@router.get("/facets")
async def search_facets(
    session: AsyncSession = Depends(db_session),
) -> dict[str, Any]:
    """Filter facets: document counts by content_type and source."""
    return await facets(session, tenant=TENANT)


class ClickRequest(BaseModel):
    query: str = Field(min_length=1, max_length=500)
    url: str = Field(min_length=1, max_length=2000)


@router.post("/click")
async def search_click(
    body: ClickRequest,
    session: AsyncSession = Depends(db_session),
) -> dict[str, bool]:
    """Record a result click for analytics (feature 11.2)."""
    ok = await record_click(session, tenant=TENANT, query=body.query, url=body.url)
    return {"recorded": ok}


@router.get("/related")
async def search_related(
    url: str = Query(min_length=1, max_length=2000),
    session: AsyncSession = Depends(db_session),
) -> dict[str, Any]:
    """Related/similar items for a result URL (feature 3.10)."""
    doc = (
        (
            await session.execute(
                text(
                    "SELECT title, url, content_type, source, external_id "
                    "FROM ai_search.documents WHERE tenant_id=:t AND url=:u LIMIT 1"
                ),
                {"t": TENANT, "u": url},
            )
        )
        .mappings()
        .first()
    )
    if not doc:
        return {"related": []}
    items = await related(session, tenant=TENANT, row=dict(doc))
    return {"related": items}
