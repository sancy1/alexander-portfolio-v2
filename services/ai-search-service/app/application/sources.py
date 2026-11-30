"""Content source sync — polls enabled sources, reconciles documents."""

from __future__ import annotations

import json
from typing import Any

import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.application.ingestion import delete_document, upsert_document
from app.application.model_router import ModelRouter
from app.infrastructure.connectors.base import ContentConnector
from app.infrastructure.connectors.blog import BlogConnector
from app.infrastructure.connectors.crawler import CrawlConnector
from app.infrastructure.connectors.feed import JsonFeedConnector
from app.infrastructure.connectors.file import FileConnector
from app.infrastructure.connectors.sitemap import SitemapConnector

logger = structlog.get_logger("sources")

CONNECTORS: dict[str, ContentConnector] = {
    "blog": BlogConnector(),
    "json_feed": JsonFeedConnector(),
    "sitemap": SitemapConnector(),
    "crawl": CrawlConnector(),
    "file": FileConnector(),
}

TENANT = "default"


async def list_enabled_sources(session: AsyncSession) -> list[dict[str, Any]]:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT id, name, type, base_url, config, poll_interval_seconds "
                    "FROM ai_search.content_sources WHERE enabled ORDER BY id"
                )
            )
        )
        .mappings()
        .all()
    )
    return [dict(r) for r in rows]


async def sync_source(
    session: AsyncSession,
    router: ModelRouter,
    source: dict[str, Any],
) -> dict[str, Any]:
    """Full reconcile for one source. Returns stats."""
    connector = CONNECTORS.get(source["type"])
    if connector is None:
        raise ValueError(f"unknown connector type: {source['type']}")

    config = source.get("config") or {}
    if isinstance(config, str):
        config = json.loads(config)
    config = {**config, "base_url": source.get("base_url") or config.get("base_url")}

    job_id = (
        await session.execute(
            text(
                "INSERT INTO ai_search.index_jobs (source_id, status) "
                "VALUES (:s, 'running') RETURNING id"
            ),
            {"s": source["id"]},
        )
    ).scalar_one()
    await session.commit()

    stats = {"indexed": 0, "unchanged": 0, "deleted": 0, "errors": 0}
    try:
        docs = await connector.fetch_all(config)
        seen: set[str] = set()
        for doc in docs:
            seen.add(doc.external_id)
            try:
                result = await upsert_document(
                    session,
                    router,
                    tenant=TENANT,
                    source=source["name"],
                    external_id=doc.external_id,
                    url=doc.url,
                    title=doc.title,
                    content_type=doc.content_type,
                    text_value=doc.text,
                    visibility=doc.visibility,
                    metadata=doc.metadata,
                    language=doc.language,
                    published_at=doc.published_at,
                )
                stats[result if result in stats else "indexed"] += 1
            except Exception as exc:  # noqa: BLE001 - best-effort boundary
                stats["errors"] += 1
                logger.warning(
                    "document upsert failed", external_id=doc.external_id, error=str(exc)
                )

        # Delete documents from this source that no longer appear in the feed.
        existing = (
            (
                await session.execute(
                    text(
                        "SELECT external_id FROM ai_search.documents "
                        "WHERE tenant_id = :t AND source = :s"
                    ),
                    {"t": TENANT, "s": source["name"]},
                )
            )
            .scalars()
            .all()
        )
        if existing and not seen:
            # Empty feed with existing docs is almost always an upstream
            # outage or schema change — never mass-delete on it.
            logger.error(
                "skipping deletion: feed returned 0 documents",
                source=source["name"],
                existing=len(existing),
            )
            stats["deletions_skipped"] = len(existing)
        else:
            for ext_id in existing:
                if ext_id not in seen:
                    await delete_document(session, tenant=TENANT, external_id=ext_id)
                    stats["deleted"] += 1

        await session.execute(
            text(
                "UPDATE ai_search.index_jobs SET status='succeeded', stats=CAST(:st AS jsonb), "
                "finished_at=now() WHERE id=:j"
            ),
            {"j": job_id, "st": json.dumps(stats)},
        )
        await session.execute(
            text(
                "UPDATE ai_search.content_sources SET last_synced_at=now(), "
                "last_status='ok', last_error=NULL WHERE id=:s"
            ),
            {"s": source["id"]},
        )
        await session.commit()
    except Exception as exc:
        await session.rollback()
        await session.execute(
            text(
                "UPDATE ai_search.index_jobs SET status='failed', error=:e, finished_at=now() "
                "WHERE id=:j"
            ),
            {"j": job_id, "e": str(exc)[:1000]},
        )
        await session.execute(
            text(
                "UPDATE ai_search.content_sources SET last_status='error', last_error=:e "
                "WHERE id=:s"
            ),
            {"s": source["id"], "e": str(exc)[:1000]},
        )
        await session.commit()
        raise

    return stats


async def sync_all(session: AsyncSession, router: ModelRouter) -> list[dict[str, Any]]:
    results = []
    for source in await list_enabled_sources(session):
        try:
            stats = await sync_source(session, router, source)
            results.append({"source": source["name"], **stats})
        except Exception as exc:  # noqa: BLE001 - best-effort boundary
            logger.error("source sync failed", source=source["name"], error=str(exc))
            results.append({"source": source["name"], "error": str(exc)})
    return results
