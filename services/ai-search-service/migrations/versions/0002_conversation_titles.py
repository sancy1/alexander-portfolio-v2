"""Conversation titles for chat-history management.

Revision ID: 0002_conversation_titles
Revises: 0001_initial
Create Date: 2026-11-30
"""
from __future__ import annotations

from alembic import op

revision = "0002_conversation_titles"
down_revision = "0001_initial"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        "ALTER TABLE ai_search.conversations ADD COLUMN IF NOT EXISTS title varchar(200)"
    )
    # Backfill: title = first user message, truncated.
    op.execute(
        """
        UPDATE ai_search.conversations c
        SET title = LEFT(m.content, 80)
        FROM (
            SELECT DISTINCT ON (conversation_id) conversation_id, content
            FROM ai_search.messages
            WHERE role = 'user'
            ORDER BY conversation_id, id
        ) m
        WHERE m.conversation_id = c.id AND c.title IS NULL
        """
    )


def downgrade() -> None:
    op.execute("ALTER TABLE ai_search.conversations DROP COLUMN IF EXISTS title")
