"""Indexer worker — polls enabled content sources on an interval."""

from __future__ import annotations

import asyncio

import structlog

from app.application import learning
from app.application.model_router import ModelRouter
from app.application.notify import emit_event
from app.application.retention import purge_old_data
from app.application.sources import list_enabled_sources, sync_source
from app.core.config import get_settings
from app.infrastructure.database import _session_factory

logger = structlog.get_logger("indexer")


async def discover_synonyms_periodically(session, tenant: str = "default") -> None:
    """Periodically discover synonyms from term co-occurrence."""
    try:
        synonyms = await learning.discover_synonyms(session, tenant, min_cooccurrence=10)
        if synonyms:
            logger.info("discovered synonyms", count=len(synonyms))
            # Could auto-populate query_synonyms table here
    except Exception as exc:  # noqa: BLE001
        logger.error("synonym discovery failed", error=str(exc))


async def run(stop: asyncio.Event) -> None:
    settings = get_settings()
    logger.info("indexer worker started", poll_seconds=settings.index_poll_seconds)
    # Initial sync shortly after boot, then on interval.
    await asyncio.sleep(10)
    last_purge = 0.0
    last_synonym_discovery = 0.0
    while not stop.is_set():
        try:
            async with _session_factory() as session:
                # Retention purge at most once per day.
                now = asyncio.get_running_loop().time()
                if now - last_purge > 86400:
                    try:
                        await purge_old_data(session)
                    except Exception as exc:  # noqa: BLE001
                        logger.error("retention purge failed", error=str(exc))
                    last_purge = now

                # Auto-synonym discovery at most once per hour.
                if now - last_synonym_discovery > 3600:
                    await discover_synonyms_periodically(session)
                    last_synonym_discovery = now

                router = ModelRouter(session)
                for source in await list_enabled_sources(session):
                    if stop.is_set():
                        break
                    try:
                        stats = await sync_source(session, router, source)
                        logger.info("source synced", source=source["name"], **stats)
                    except Exception as exc:  # noqa: BLE001 — one source must not kill the loop
                        logger.error("source sync failed", source=source["name"], error=str(exc))
                        await emit_event(
                            "ai_search.index_failed",
                            {"source": source["name"], "error": str(exc)[:500]},
                        )
        except Exception as exc:  # noqa: BLE001 — worker must survive iteration errors
            logger.error("indexer iteration failed", error=str(exc))
        try:
            await asyncio.wait_for(stop.wait(), timeout=settings.index_poll_seconds)
        except TimeoutError:
            pass


def main() -> None:
    asyncio.run(run(asyncio.Event()))


if __name__ == "__main__":
    main()
