"""generation_sources table (S33)"""
from __future__ import annotations

from alembic import op

revision = "0016_generation_sources"
down_revision = "0015_content_embeddings"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.generation_sources (
            id             bigserial PRIMARY KEY,
            job_id         uuid NOT NULL REFERENCES ai_studio.generation_jobs(id) ON DELETE CASCADE,
            position       int NOT NULL,
            url            text NOT NULL,
            title          text NOT NULL DEFAULT '',
            snippet        text NOT NULL DEFAULT '',
            retrieved_at   timestamptz NOT NULL,
            claim_type     varchar(30) NOT NULL DEFAULT 'sourced',
            created_at     timestamptz NOT NULL DEFAULT now(),
            UNIQUE (job_id, position)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_generation_sources_job_id "
        "ON ai_studio.generation_sources (job_id)"
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.generation_sources")
