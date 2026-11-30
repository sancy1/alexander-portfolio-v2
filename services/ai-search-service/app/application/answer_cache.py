"""Permission-safe answer cache (feature 4.8).

Cache key includes tenant, visibility scope, normalized query, model name and
a content index version — so a permission change, model swap or reindex can
never serve a stale or wrongly-scoped answer.
"""
from __future__ import annotations

import hashlib
import json
from datetime import UTC, datetime, timedelta
from typing import Any

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

CACHE_TTL = timedelta(hours=24)


async def _index_version(session: AsyncSession, tenant: str) -> int:
    row = (
        await session.execute(
            text(
                "SELECT COALESCE(max(index_version), 1) FROM ai_search.documents "
                "WHERE tenant_id = :t"
            ),
            {"t": tenant},
        )
    ).scalar_one()
    return int(row or 1)


def cache_key(
    *,
    tenant: str,
    visibility: tuple[str, ...],
    query: str,
    model_name: str | None,
    index_version: int,
) -> str:
    raw = json.dumps(
        [tenant, sorted(visibility), query.strip().lower(), model_name or "", index_version],
        separators=(",", ":"),
    )
    return hashlib.sha256(raw.encode()).hexdigest()


async def get(
    session: AsyncSession,
    *,
    tenant: str,
    visibility: tuple[str, ...],
    query: str,
    model_name: str | None = None,
) -> dict[str, Any] | None:
    version = await _index_version(session, tenant)
    key = cache_key(
        tenant=tenant, visibility=visibility, query=query,
        model_name=model_name, index_version=version,
    )
    row = (
        await session.execute(
            text(
                "SELECT answer, sources, model_name FROM ai_search.answer_cache "
                "WHERE cache_key = :k AND expires_at > now()"
            ),
            {"k": key},
        )
    ).first()
    if not row:
        return None
    sources = row[1]
    if isinstance(sources, str):
        sources = json.loads(sources)
    return {"answer": row[0], "sources": sources, "model_name": row[2], "cached": True}


async def put(
    session: AsyncSession,
    *,
    tenant: str,
    visibility: tuple[str, ...],
    query: str,
    answer: str,
    sources: list[dict[str, Any]],
    model_name: str | None = None,
) -> None:
    version = await _index_version(session, tenant)
    key = cache_key(
        tenant=tenant, visibility=visibility, query=query,
        model_name=model_name, index_version=version,
    )
    await session.execute(
        text(
            "INSERT INTO ai_search.answer_cache "
            "(cache_key, tenant_id, visibility, answer, sources, model_name, expires_at) "
            "VALUES (:k, :t, :v, :a, CAST(:s AS jsonb), :m, :e) "
            "ON CONFLICT (cache_key) DO UPDATE SET answer=EXCLUDED.answer, "
            "sources=EXCLUDED.sources, expires_at=EXCLUDED.expires_at"
        ),
        {
            "k": key, "t": tenant, "v": ",".join(sorted(visibility)),
            "a": answer[:20_000], "s": json.dumps(sources, default=str)[:50_000],
            "m": model_name,
            "e": datetime.now(UTC) + CACHE_TTL,
        },
    )
    await session.commit()


async def invalidate_tenant(session: AsyncSession, tenant: str) -> None:
    """Permission/content changes flush the tenant's cached answers."""
    await session.execute(
        text("DELETE FROM ai_search.answer_cache WHERE tenant_id = :t"), {"t": tenant}
    )
    await session.commit()
