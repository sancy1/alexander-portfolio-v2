"""Blog outbox consumer for the content index (S32).

Polls Blog's ``/api/v1/outbox/pending?consumer=ai-studio``, maintains
``ai_studio.content_embeddings`` from ``blog.post.*`` events, acks processed
batches, and runs a periodic full re-index diff for missed events.
"""

from __future__ import annotations

import json
import uuid
from datetime import UTC, datetime

import structlog
from sqlalchemy.ext.asyncio import AsyncSession

from app.application.content_index_service import ContentIndexService
from app.infrastructure.blog_client import get_blog_client

logger = structlog.get_logger("blog_index")

CONSUMER = "ai-studio"
_INDEXED_EVENTS = {"blog.post.published", "blog.post.updated"}


def _parse_payload(raw) -> dict:
    if isinstance(raw, dict):
        return raw
    if isinstance(raw, str):
        try:
            return json.loads(raw)
        except json.JSONDecodeError:
            return {}
    return {}


def _post_id(payload: dict) -> uuid.UUID | None:
    for key in ("postId", "post_id", "id"):
        val = payload.get(key)
        if val:
            try:
                return uuid.UUID(str(val))
            except (ValueError, AttributeError):
                continue
    return None


def _parse_dt(val) -> datetime | None:
    if not val:
        return None
    try:
        dt = datetime.fromisoformat(str(val))
        return dt if dt.tzinfo else dt.replace(tzinfo=UTC)
    except ValueError:
        return None


class BlogIndexService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session
        self._index = ContentIndexService(session)
        self._client = get_blog_client()

    async def poll_once(self, limit: int = 50) -> int:
        """Fetch + process one batch of pending events. Returns processed count."""
        messages = await self._client.get_outbox_pending(CONSUMER, limit=limit)
        if not messages:
            return 0

        ack_ids: list[str] = []
        for msg in messages:
            event_id = msg.get("id") or msg.get("eventId")
            event_type = msg.get("eventType") or msg.get("event_type") or ""
            payload = _parse_payload(msg.get("payload"))
            post_id = _post_id(payload)

            try:
                if event_type in _INDEXED_EVENTS and post_id:
                    await self._index_post(post_id, payload)
                elif event_type == "blog.post.deleted" and post_id:
                    await self._index.remove_post(post_id)
                # Other event types (comments, engagement) are not indexed.
                if event_id:
                    ack_ids.append(str(event_id))
            except Exception as exc:  # noqa: BLE001 — one bad event must not stall the batch
                logger.warning(
                    "index event failed",
                    event_id=str(event_id),
                    event_type=event_type,
                    error=str(exc),
                )
                # Do NOT ack — the event stays pending for retry next poll.

        if ack_ids:
            await self._client.ack_outbox(CONSUMER, ack_ids)
        return len(ack_ids)

    async def _index_post(self, post_id: uuid.UUID, event_payload: dict) -> None:
        """Fetch full content from Blog and upsert the embedding."""
        content = await self._client.get_content(str(post_id))
        if not content:
            return
        status = str(content.get("status", "")).lower()
        if status != "published":
            # Unpublished after the event — drop from index.
            await self._index.remove_post(post_id)
            return
        body = content.get("body_markdown") or content.get("body_html") or ""
        await self._index.index_post(
            post_id=post_id,
            title=content.get("title") or event_payload.get("title") or "",
            excerpt=content.get("excerpt") or "",
            body_text=body,
            source_updated_at=_parse_dt(content.get("updated_at")),
        )
        # S35: published post = user's final version → style learning sample.
        author_id = event_payload.get("authorId") or event_payload.get("author_id")
        if author_id:
            try:
                from app.application.scoring_service import StyleProfileService

                await StyleProfileService(self._session).update_from_published(
                    uuid.UUID(str(author_id)), body
                )
            except Exception as exc:  # noqa: BLE001 — style learning is best-effort
                logger.warning("style profile update failed", error=str(exc))

    async def reconcile(self, page_size: int = 500, max_pages: int = 20) -> dict:
        """Full re-index diff: published posts vs indexed rows.

        Re-indexes posts missing from the index or whose source_updated_at is
        newer than indexed; removes index rows for posts no longer published.
        """
        indexed = await self._index.indexed_ids()
        published: dict[uuid.UUID, datetime | None] = {}
        offset = 0
        for _ in range(max_pages):
            rows = await self._client.list_published_posts(limit=page_size, offset=offset)
            if not rows:
                break
            for r in rows:
                pid = r.get("post_id") or r.get("postId")
                if pid:
                    published[uuid.UUID(str(pid))] = _parse_dt(r.get("updated_at"))
            if len(rows) < page_size:
                break
            offset += page_size

        indexed_set = set(indexed)
        published_set = set(published)
        missing = published_set - indexed_set
        stale = {
            pid
            for pid in published_set & indexed_set
            if published[pid] and indexed[pid] and published[pid] > indexed[pid]
        }
        orphaned = indexed_set - published_set

        reindexed = 0
        for pid in missing | stale:
            try:
                content = await self._client.get_content(str(pid))
                body = content.get("body_markdown") or content.get("body_html") or ""
                await self._index.index_post(
                    post_id=pid,
                    title=content.get("title") or "",
                    excerpt=content.get("excerpt") or "",
                    body_text=body,
                    source_updated_at=published.get(pid),
                )
                reindexed += 1
            except Exception as exc:  # noqa: BLE001 — reconciliation is best-effort per post
                logger.warning("reconcile index failed", post_id=str(pid), error=str(exc))

        removed = 0
        for pid in orphaned:
            try:
                await self._index.remove_post(pid)
                removed += 1
            except Exception as exc:  # noqa: BLE001
                logger.warning("reconcile remove failed", post_id=str(pid), error=str(exc))

        stats = {
            "published": len(published_set),
            "indexed": len(indexed_set),
            "reindexed": reindexed,
            "removed": removed,
        }
        logger.info("index reconciliation complete", **stats)
        return stats
