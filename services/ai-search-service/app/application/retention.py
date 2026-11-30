"""Data retention — purge old conversations and search queries.

Runs from the indexer loop once per day. Disabled per-table when the
retention setting is 0.
"""
from __future__ import annotations

import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.core.config import get_settings

logger = structlog.get_logger("retention")


async def purge_old_data(session: AsyncSession) -> dict[str, int]:
    """Delete expired rows. Returns per-table delete counts."""
    settings = get_settings()
    deleted: dict[str, int] = {}

    conv_days = settings.retention_conversations_days
    if conv_days > 0:
        # Messages first (FK safety), then the conversations themselves.
        msg_res = await session.execute(
            text(
                "DELETE FROM ai_search.messages WHERE conversation_id IN ("
                "  SELECT id FROM ai_search.conversations "
                "  WHERE updated_at < now() - make_interval(days => :d)"
                ")"
            ),
            {"d": conv_days},
        )
        conv_res = await session.execute(
            text(
                "DELETE FROM ai_search.conversations "
                "WHERE updated_at < now() - make_interval(days => :d)"
            ),
            {"d": conv_days},
        )
        deleted["messages"] = msg_res.rowcount or 0
        deleted["conversations"] = conv_res.rowcount or 0

    q_days = settings.retention_search_queries_days
    if q_days > 0:
        q_res = await session.execute(
            text(
                "DELETE FROM ai_search.search_queries "
                "WHERE created_at < now() - make_interval(days => :d)"
            ),
            {"d": q_days},
        )
        deleted["search_queries"] = q_res.rowcount or 0

    await session.commit()
    if any(deleted.values()):
        logger.info("retention purge complete", **deleted)
    return deleted
