"""initial ai_studio schema + outbox tables

Revision ID: 0001_initial
Revises:
Create Date: 2026-11-29
"""
from __future__ import annotations

from alembic import op

revision = "0001_initial"
down_revision = None
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute("CREATE SCHEMA IF NOT EXISTS ai_studio")

    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.ai_outbox_messages (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            event_id uuid NOT NULL UNIQUE,
            event_type varchar(200) NOT NULL,
            routing_key varchar(200) NOT NULL,
            source_service varchar(50) NOT NULL DEFAULT 'ai-studio',
            correlation_id uuid,
            causation_id uuid,
            payload jsonb NOT NULL,
            is_processed boolean NOT NULL DEFAULT false,
            retry_count integer NOT NULL DEFAULT 0,
            max_retries integer NOT NULL DEFAULT 5,
            processed_at timestamptz,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_ai_outbox_pending ON ai_studio.ai_outbox_messages (is_processed, created_at)"
    )

    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.ai_outbox_consumers (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            outbox_message_id uuid NOT NULL REFERENCES ai_studio.ai_outbox_messages(id) ON DELETE CASCADE,
            consumer_id varchar(100) NOT NULL,
            processed_at timestamptz,
            created_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (outbox_message_id, consumer_id)
        )
        """
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.ai_outbox_consumers")
    op.execute("DROP TABLE IF EXISTS ai_studio.ai_outbox_messages")
    op.execute("DROP SCHEMA IF EXISTS ai_studio")
