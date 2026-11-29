"""content_embeddings index + generation_jobs.duplicate_warning (S32)"""
from __future__ import annotations

from alembic import op

revision = "0015_content_embeddings"
down_revision = "0014_automation_kinds"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute("CREATE EXTENSION IF NOT EXISTS vector")
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.content_embeddings (
            post_id            uuid PRIMARY KEY,
            title              text NOT NULL DEFAULT '',
            excerpt            text NOT NULL DEFAULT '',
            body_text          text NOT NULL DEFAULT '',
            embedding          vector(1536),
            embedding_model    varchar(100),
            source_updated_at  timestamptz,
            indexed_at         timestamptz NOT NULL DEFAULT now(),
            created_at         timestamptz NOT NULL DEFAULT now(),
            updated_at         timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_content_embeddings_updated_at "
        "ON ai_studio.content_embeddings (source_updated_at)"
    )
    op.execute(
        "ALTER TABLE ai_studio.generation_jobs "
        "ADD COLUMN IF NOT EXISTS duplicate_warning jsonb"
    )


def downgrade() -> None:
    op.execute("ALTER TABLE ai_studio.generation_jobs DROP COLUMN IF EXISTS duplicate_warning")
    op.execute("DROP TABLE IF EXISTS ai_studio.content_embeddings")
