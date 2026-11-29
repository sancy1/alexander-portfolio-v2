"""Blog index worker (S32) — consumes blog.post.* outbox events into the
content_embeddings index; periodic full re-index diff for missed events."""

from __future__ import annotations

import asyncio

from app.application.blog_index_service import BlogIndexService
from app.core.config import get_settings
from app.core.logging import get_logger
from app.infrastructure.database import _session_factory

logger = get_logger("workers.blog_index")


async def run(stop: asyncio.Event) -> None:
    settings = get_settings()
    poll = settings.blog_index_poll_seconds
    reconcile_every = max(1, settings.blog_index_reconcile_every)
    logger.info("blog index worker started", poll_seconds=poll)
    iterations = 0
    while not stop.is_set():
        try:
            async with _session_factory() as session:
                svc = BlogIndexService(session)
                n = await svc.poll_once()
                if n:
                    logger.info("indexed blog events", count=n)
                iterations += 1
                if iterations % reconcile_every == 0:
                    try:
                        stats = await svc.reconcile()
                        logger.info("index reconciliation", **stats)
                    except Exception:  # reconciliation is best-effort
                        logger.exception("index reconciliation failed")
        except asyncio.CancelledError:
            raise
        except Exception:  # worker must survive transient failures
            logger.exception("blog index worker iteration failed")
        await asyncio.sleep(poll)
    logger.info("blog index worker stopped")
